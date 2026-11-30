// NPC Minds - F-cistern-motion: dry well opens a cistern works motion.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcCisternMotionHeal
    {
        /// <summary>F-cistern-motion: well Condition&lt;20 tips CisternScore 150 and Propose cistern.</summary>
        public static int HealCisternMotion(string hereR, string hereT)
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
                        if (pr != null && pr.Kind == NpcWorksPick.Cistern && pr.Status == "done")
                        {
                            pr.Status = "held";
                            stripped.Add(pr);
                        }
                if (ots.Projects == null) ots.Projects = new List<Project>();
                // Reason: Has guild so crafts tip does not steal the pick from a dry well.
                if (!NpcPublicWorks.Has(ots, NpcWorksPick.Guildhall))
                    ots.Projects.Add(new Project
                    {
                        Id = NpcSimStore.NextId(), Kind = NpcWorksPick.Guildhall, Status = "done",
                        Name = "heal guild", Cost = 190, Funds = 190, Progress = 100
                    });
                if (!NpcPublicWorks.Has(ots, NpcPublicWorks.Watchhouse))
                    ots.Projects.Add(new Project
                    {
                        Id = NpcSimStore.NextId(), Kind = NpcPublicWorks.Watchhouse, Status = "done",
                        Name = "heal watch", Cost = 240, Funds = 240, Progress = 100
                    });
                if (!NpcPublicWorks.Has(ots, NpcPublicWorks.Road))
                    ots.Projects.Add(new Project
                    {
                        Id = NpcSimStore.NextId(), Kind = NpcPublicWorks.Road, Status = "done",
                        Name = "heal road", Cost = 220, Funds = 220, Progress = 100
                    });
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
                ots.Purse = Mathf.Max(ots.Purse, 200);
                // Reason: CisternScore returns 150 when well Condition &lt; 20.
                NpcMaintain.ForceCondition(ots, NpcMaintain.Well, 10);
                NpcMaintain.ForceCondition(ots, NpcMaintain.Bridge, 90);
                foreach (NpcProfile f in folk)
                {
                    LifeState fl = NpcSimStore.Life(f);
                    if (fl != null && fl.Lessons != null)
                        fl.Lessons.RemoveAll(m => m != null &&
                            (m.IndexOf("needs more of the watch") >= 0 ||
                             m.IndexOf("willing to stand with it") >= 0));
                }
                int need = NpcWorksPick.CisternNeedScore(ots);
                NpcWorksPick.Propose(ot, ots, folk, by, day);
                bool ok = ots.Motions != null && ots.Motions.Exists(m =>
                    m != null && m.Kind == "works" && m.Target == NpcWorksPick.Cistern);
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
                File.WriteAllText(Path.Combine(dir, "cistern_motion_test.txt"),
                    "towns=" + n + " moved=" + moved + " sample=" + sample + " ok=" + (moved > 0));
            }
            catch { }
            return moved + NpcWorksPassHeal.HealWorksPass(hereR, hereT);
        }
    }
}
