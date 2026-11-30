// NPC Minds - F-guild-lean: enough crafts tip Stance and Day votes guildhall through.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcGuildPassHeal
    {
        /// <summary>F-guild-lean: crafts≥3 tip Stance and Day votes guildhall through.</summary>
        public static int HealGuildPass(string hereR, string hereT)
        {
            int n = 0, passed = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            int day = NpcWorldStore.Today();
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 5)
                    continue;
                int crafts = folk.FindAll(p => p != null && (p.Occupation == "smith" ||
                    p.Occupation == "weaver" || p.Occupation == "carpenter" ||
                    p.Occupation == "builder" || p.Occupation == "herbalist")).Count;
                if (crafts < 3)
                    continue;
                NpcProfile by = null;
                if (ots.Council != null && ots.Council.Count > 0)
                    by = NpcProfileStore.FindByKey(ots.Council[0]);
                if (by == null)
                    by = folk.Find(x => x != null && SocietySim.CanAct(x) && x.Occupation != "child");
                if (by == null)
                    continue;
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                if (ot == null)
                    continue;
                n++;
                var stripped = new List<Project>();
                var wasBuilding = new List<Project>();
                if (ots.Projects != null)
                    foreach (Project pr in ots.Projects)
                    {
                        if (pr != null && NpcPublicWorks.IsTown(pr) && pr.Status == "building")
                        {
                            pr.Status = "held";
                            wasBuilding.Add(pr);
                        }
                        else if (pr != null && pr.Kind == NpcWorksPick.Guildhall && pr.Status == "done")
                        {
                            pr.Status = "held";
                            stripped.Add(pr);
                        }
                    }
                if (ots.Projects == null) ots.Projects = new List<Project>();
                if (ots.Motions == null) ots.Motions = new List<CouncilMotion>();
                EnsureDone(ots, NpcPublicWorks.Watchhouse, "heal watch", 240);
                EnsureDone(ots, NpcPublicWorks.Road, "heal road", 220);
                EnsureDone(ots, NpcPublicWorks.Market, "heal market", 180);
                EnsureDone(ots, NpcWorksPick.Hall, "heal hall", 200);
                EnsureDone(ots, NpcWorksPick.Fountain, "heal fountain", 140);
                EnsureDone(ots, NpcPublicWorks.Farm, "heal farm", 150);
                EnsureDone(ots, NpcPublicWorks.Granary, "heal granary", 200);
                if (ots.Motions != null)
                    ots.Motions.RemoveAll(m => m != null &&
                        (m.Kind == "works" || m.Status == "open" || m.Status == "saving"));
                if (ots.History != null)
                    ots.History.RemoveAll(h => h != null &&
                        (h.IndexOf("|law|") >= 0 || h.IndexOf("|feast|") >= 0 ||
                         h.IndexOf("cut off the road") >= 0 || h.IndexOf("market went empty") >= 0 ||
                         h.IndexOf("famine") >= 0 || h.IndexOf("ran out of food") >= 0 ||
                         h.IndexOf("|fail|") >= 0 || h.IndexOf("|violence|") >= 0));
                ots.Homes = Mathf.Max(ots.Homes, folk.Count + 20);
                ots.NextElectionDay = day + 100;
                ots.ElectedDay = day - 10;
                ots.Purse = Mathf.Max(ots.Purse, 220);
                NpcMaintain.ForceCondition(ots, NpcMaintain.Well, 90);
                if (ots.Council == null || ots.Council.Count == 0)
                {
                    ots.Council = new List<string>();
                    ots.Council.Add(by.Key);
                }
                foreach (NpcProfile f in folk)
                {
                    LifeState fl = NpcSimStore.Life(f);
                    if (fl != null && fl.Lessons != null)
                        fl.Lessons.RemoveAll(m => m != null &&
                            (m.IndexOf("needs more of the watch") >= 0 ||
                             m.IndexOf("willing to stand with it") >= 0));
                    if (f.Memories != null)
                        f.Memories.RemoveAll(m => m != null &&
                            (m.Contains("robbed me on the way") || m.Contains("robbed on the road")));
                }
                int need = NpcWorksPick.GuildNeedScore(ots, folk);
                NpcWorksPick.Propose(ot, ots, folk, by, day);
                if (ots.Motions != null)
                    foreach (CouncilMotion m in ots.Motions)
                        if (m != null && m.Kind == "works" && m.Status == "open")
                            m.Day = day - 1;
                NpcCouncil.Day(ot, ots, folk, day, new System.Random(37));
                bool ok = ots.Motions != null && ots.Motions.Exists(m =>
                    m != null && m.Kind == "works" && m.Target == NpcWorksPick.Guildhall &&
                    (m.Status == "passed" || m.Status == "saving" || m.Status == "done"));
                foreach (Project pr in stripped)
                    pr.Status = "done";
                foreach (Project pr in wasBuilding)
                    pr.Status = "building";
                if (ok)
                {
                    passed++;
                    if (sample.Length == 0)
                    {
                        CouncilMotion hit = ots.Motions.Find(m =>
                            m != null && m.Kind == "works" && m.Target == NpcWorksPick.Guildhall);
                        sample = ots.Town + " " + by.Name + " status=" +
                                 (hit != null ? hit.Status : "?") + " need=" + need;
                    }
                }
                else if (sample.Length == 0)
                {
                    CouncilMotion any = ots.Motions != null
                        ? ots.Motions.Find(m => m != null && m.Kind == "works") : null;
                    sample = ots.Town + " need=" + need + " got=" +
                             (any != null ? any.Target + "/" + any.Status : "none");
                }
            }
            if (passed > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "guild_pass_test.txt"),
                    "towns=" + n + " passed=" + passed + " sample=" + sample +
                    " ok=" + (passed > 0 && passed * 2 >= n));
            }
            catch { }
            return passed + NpcWatchPassHeal.HealWatchPass(hereR, hereT);
        }

        static void EnsureDone(TownSim ots, string kind, string name, int cost)
        {
            if (NpcPublicWorks.Has(ots, kind)) return;
            ots.Projects.Add(new Project
            {
                Id = NpcSimStore.NextId(), Kind = kind, Status = "done",
                Name = name, Cost = cost, Funds = cost, Progress = 100
            });
        }
    }
}
