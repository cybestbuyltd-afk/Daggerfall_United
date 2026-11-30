// NPC Minds - OT-B2: NPCs learn city places from observation/notices/talk; answers use registry facts only.
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcCityKnow
    {
        /// <summary>True when this person already knows the place (by project id).</summary>
        public static bool Knows(NpcProfile p, int projectId)
        {
            if (p == null || projectId == 0)
                return false;
            LifeState life = NpcSimStore.Life(p);
            if (life == null || life.Places == null)
                return false;
            return life.Places.Contains(projectId);
        }

        /// <summary>Record that they learned of this place (idempotent).</summary>
        public static void Learn(NpcProfile p, int projectId)
        {
            if (p == null || projectId == 0)
                return;
            LifeState life = NpcSimStore.Life(p);
            if (life.Places == null)
                life.Places = new List<int>();
            if (!life.Places.Contains(projectId))
                life.Places.Add(projectId);
        }

        /// <summary>Residents know familiar public places + own home/work; not every private owner.</summary>
        public static void SeedResident(NpcProfile p, TownSim ts)
        {
            if (p == null || ts == null || p.Status == "dead")
                return;
            foreach (RegistryPlace e in NpcCityRegistry.Places(ts))
            {
                if (e == null || e.Status != "done")
                    continue;
                if (IsPublic(e.Kind))
                    Learn(p, e.ProjectId);
                else if (IsHome(e.Kind) && (e.OwnerKey == p.Key || (p.HomeKey != 0 && e.TemplateKey == p.HomeKey)))
                    Learn(p, e.ProjectId);
                else if (!string.IsNullOrEmpty(p.WorkName) && e.Name == p.WorkName)
                    Learn(p, e.ProjectId);
            }
        }

        /// <summary>When a place finishes: everyone learns public works; private homes only owner + kin.</summary>
        public static void NoticeFinished(TownState t, TownSim ts, Project pr, List<NpcProfile> folk)
        {
            if (ts == null || pr == null || folk == null)
                return;
            NpcCityRegistry.Refresh(ts, folk, NpcWorldStore.Today());
            bool pub = IsPublic(pr.Kind);
            foreach (NpcProfile p in folk)
            {
                if (p == null || p.Status == "dead")
                    continue;
                if (pub)
                {
                    // Reason: town news already records the finish - learning is enough (no memory spam).
                    Learn(p, pr.Id);
                    continue;
                }
                if (!IsHome(pr.Kind))
                {
                    Learn(p, pr.Id);
                    continue;
                }
                NpcProfile owner = NpcProfileStore.FindByKey(pr.OwnerKey);
                if (p.Key == pr.OwnerKey || (owner != null && NpcFamily.IsKin(p, owner)))
                    Learn(p, pr.Id);
            }
        }

        /// <summary>Share one known public place from a to b (conversation / local report).</summary>
        public static void Hear(NpcProfile speaker, NpcProfile listener, TownSim ts)
        {
            if (speaker == null || listener == null || ts == null)
                return;
            LifeState life = NpcSimStore.Life(speaker);
            if (life == null || life.Places == null || life.Places.Count == 0)
                return;
            foreach (int id in life.Places)
            {
                RegistryPlace e = Find(ts, id);
                if (e == null || e.Status != "done" || !IsPublic(e.Kind))
                    continue;
                if (Knows(listener, id))
                    continue;
                Learn(listener, id);
                NpcProfileStore.AddMemory(listener, speaker.Name + " told me about " + e.Name + ".");
                return;
            }
        }

        /// <summary>Truthful answer about a named place from speaker knowledge + registry.</summary>
        public static string About(NpcProfile speaker, TownSim ts, string name)
        {
            if (speaker == null || ts == null || string.IsNullOrEmpty(name))
                return "";
            RegistryPlace e = NpcCityRegistry.FindByName(ts, name);
            if (e == null)
                return "I do not know a place called " + name + ".";
            if (!Knows(speaker, e.ProjectId))
                return "I have heard the name " + e.Name + ", but I do not know it well.";
            string line = e.Name + " is a " + e.Purpose + " (" + e.Status + ").";
            if (IsPublic(e.Kind) && !string.IsNullOrEmpty(e.OperatorName))
                line += " It is run by " + e.OperatorName + ".";
            else if (IsHome(e.Kind) && !string.IsNullOrEmpty(e.OwnerName) &&
                     (e.OwnerKey == speaker.Key || NpcFamily.IsKin(speaker, NpcProfileStore.FindByKey(e.OwnerKey))))
                line += " " + e.OwnerName + " lives there.";
            else if (IsHome(e.Kind))
                line += " Someone lives there.";
            return line;
        }

        /// <summary>Prompt lines: only places this speaker knows (never invent private owners).</summary>
        public static void AppendFacts(StringBuilder sb, NpcProfile p)
        {
            if (sb == null || p == null)
                return;
            TownSim ts = NpcSimStore.Town(p.Region, p.Town);
            if (ts == null)
                return;
            SeedResident(p, ts);
            LifeState life = NpcSimStore.Life(p);
            if (life == null || life.Places == null || life.Places.Count == 0)
                return;
            int n = 0;
            sb.Append("Places you personally know in town (say only these; if unsure say you do not know):\n");
            foreach (int id in life.Places)
            {
                RegistryPlace e = Find(ts, id);
                if (e == null || e.Status != "done")
                    continue;
                sb.Append("- ").Append(About(p, ts, e.Name)).Append('\n');
                if (++n >= 6)
                    break;
            }
        }

        static RegistryPlace Find(TownSim ts, int id)
        {
            foreach (RegistryPlace e in NpcCityRegistry.Places(ts))
                if (e != null && e.ProjectId == id)
                    return e;
            return null;
        }

        static bool IsPublic(string kind)
        {
            return kind == NpcPublicWorks.Road || kind == "road" || kind == NpcPublicWorks.Granary ||
                   kind == NpcPublicWorks.Market || kind == "hall" || kind == "guildhall" ||
                   kind == NpcPublicWorks.Monument || kind == NpcPublicWorks.Watchhouse;
        }

        static bool IsHome(string kind)
        {
            return kind == "house" || kind == NpcPublicWorks.TownHouse;
        }

        /// <summary>Resident knows a public done place; private house unknown to a non-kin stranger.</summary>
        public static string Test(TownSim ts)
        {
            string result = "know ok=False";
            if (ts != null)
            {
                NpcCityRegistry.Refresh(ts, null, NpcWorldStore.Today());
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ts.Region, ts.Town);
                NpcProfile resident = folk.Find(p => p != null && p.Status != "dead" && p.Occupation != "child");
                RegistryPlace pub = null, home = null;
                foreach (RegistryPlace e in ts.Registry)
                {
                    if (e == null || e.Status != "done")
                        continue;
                    if (pub == null && IsPublic(e.Kind))
                        pub = e;
                    if (home == null && IsHome(e.Kind) && !string.IsNullOrEmpty(e.OwnerKey))
                        home = e;
                }
                bool pubOk = false, privOk = false;
                if (resident != null && pub != null)
                {
                    SeedResident(resident, ts);
                    pubOk = Knows(resident, pub.ProjectId);
                }
                if (resident != null && home != null && home.OwnerKey != resident.Key &&
                    !NpcFamily.IsKin(resident, NpcProfileStore.FindByKey(home.OwnerKey)))
                {
                    // Reason: stranger must not auto-know a private house just from SeedResident.
                    privOk = !Knows(resident, home.ProjectId) || home.TemplateKey == resident.HomeKey;
                    // If they somehow know it, About must not leak owner to non-kin.
                    if (Knows(resident, home.ProjectId))
                    {
                        string ans = About(resident, ts, home.Name);
                        privOk = ans.IndexOf("lives there") < 0 || ans.IndexOf("Someone lives") >= 0;
                    }
                    else
                        privOk = true;
                }
                else
                    privOk = true;
                bool ok = pubOk && privOk;
                result = "know pub=" + pubOk + " priv=" + privOk + " ok=" + ok;
            }
            try
            {
                string dir = Application.persistentDataPath + "/NpcMinds";
                if (!System.IO.Directory.Exists(dir))
                    System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(dir + "/city_know_test.txt", result);
            }
            catch { }
            return result;
        }
    }
}
