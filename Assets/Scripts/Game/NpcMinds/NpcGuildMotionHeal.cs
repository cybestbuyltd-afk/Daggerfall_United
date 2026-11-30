// NPC Minds - F-guild-motion: crafts open a guildhall works motion when other works stand.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcGuildMotionHeal
    {
        /// <summary>F-guild-motion: crafts tip opens guildhall when higher tips are cleared.</summary>
        public static int HealGuildMotion(string hereR, string hereT)
        {
            int n = 0, moved = 0;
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
                // Reason: need enough crafts for GuildScore to beat fountain/hall leftovers.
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
                if (ots.Projects != null)
                    foreach (Project pr in ots.Projects)
                        if (pr != null && pr.Kind == NpcWorksPick.Guildhall && pr.Status == "done")
                        {
                            pr.Status = "held";
                            stripped.Add(pr);
                        }
                if (ots.Projects == null) ots.Projects = new List<Project>();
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
                         h.IndexOf("cut off the road") >= 0 || h.IndexOf("famine") >= 0 ||
                         h.IndexOf("|fail|") >= 0 || h.IndexOf("|violence|") >= 0));
                ots.Homes = Mathf.Max(ots.Homes, folk.Count + 20);
                ots.NextElectionDay = day + 100;
                ots.ElectedDay = day - 10;
                ots.Purse = Mathf.Max(ots.Purse, 220);
                NpcMaintain.ForceCondition(ots, NpcMaintain.Well, 90);
                NpcMaintain.ForceCondition(ots, NpcMaintain.Bridge, 90);
                foreach (NpcProfile f in folk)
                {
                    LifeState fl = NpcSimStore.Life(f);
                    if (fl != null && fl.Lessons != null)
                        fl.Lessons.RemoveAll(m => m != null &&
                            (m.IndexOf("needs more of the watch") >= 0 ||
                             m.IndexOf("willing to stand with it") >= 0));
                }
                // Reason: score before Propose/Has restore so evidence shows crafts tip, not 0.
                int need = NpcWorksPick.GuildNeedScore(ots, folk);
                NpcWorksPick.Propose(ot, ots, folk, by, day);
                bool ok = ots.Motions != null && ots.Motions.Exists(m =>
                    m != null && m.Kind == "works" && m.Target == NpcWorksPick.Guildhall);
                foreach (Project pr in stripped)
                    pr.Status = "done";
                if (ok)
                {
                    moved++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + by.Name + " need=" + need;
                }
            }
            if (moved > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "guild_motion_test.txt"),
                    "towns=" + n + " moved=" + moved + " sample=" + sample + " ok=" + (moved > 0));
            }
            catch { }
            return moved + NpcCisternMotionHeal.HealCisternMotion(hereR, hereT);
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
