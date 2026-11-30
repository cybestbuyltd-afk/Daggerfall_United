// NPC Minds - F-fountain-lean: feast history tips Stance and Day votes fountain through.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcFountainPassHeal
    {
        /// <summary>F-fountain-lean: feast≥2 tip Stance and Day votes fountain through.</summary>
        public static int HealFountainPass(string hereR, string hereT)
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
                        else if (pr != null && pr.Kind == NpcWorksPick.Fountain && pr.Status == "done")
                        {
                            pr.Status = "held";
                            stripped.Add(pr);
                        }
                    }
                if (ots.Projects == null) ots.Projects = new List<Project>();
                if (ots.Motions == null) ots.Motions = new List<CouncilMotion>();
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
                // Reason: FountainScore needs a standing hall for the feast tip.
                if (!NpcPublicWorks.Has(ots, NpcWorksPick.Hall))
                    ots.Projects.Add(new Project
                    {
                        Id = NpcSimStore.NextId(), Kind = NpcWorksPick.Hall, Status = "done",
                        Name = "heal hall", Cost = 200, Funds = 200, Progress = 100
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
                        (h.IndexOf("|feast|") >= 0 || h.IndexOf("|gather|") >= 0 ||
                         h.IndexOf("|law|") >= 0 || h.IndexOf("cut off the road") >= 0 ||
                         h.IndexOf("market went empty") >= 0 || h.IndexOf("famine") >= 0 ||
                         h.IndexOf("ran out of food") >= 0 || h.IndexOf("|fail|") >= 0 ||
                         h.IndexOf("|violence|") >= 0));
                if (ots.History == null) ots.History = new List<string>();
                ots.History.Add((day - 3) + "|feast|heal feast one");
                ots.History.Add((day - 2) + "|feast|heal feast two");
                ots.Homes = Mathf.Max(ots.Homes, folk.Count + 20);
                ots.NextElectionDay = day + 100;
                ots.ElectedDay = day - 10;
                ots.Purse = Mathf.Max(ots.Purse, 200);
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
                int need = NpcWorksPick.FountainNeedScore(ots);
                NpcWorksPick.Propose(ot, ots, folk, by, day);
                if (ots.Motions != null)
                    foreach (CouncilMotion m in ots.Motions)
                        if (m != null && m.Kind == "works" && m.Status == "open")
                            m.Day = day - 1;
                NpcCouncil.Day(ot, ots, folk, day, new System.Random(29));
                bool ok = ots.Motions != null && ots.Motions.Exists(m =>
                    m != null && m.Kind == "works" && m.Target == NpcWorksPick.Fountain &&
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
                            m != null && m.Kind == "works" && m.Target == NpcWorksPick.Fountain);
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
                File.WriteAllText(Path.Combine(dir, "fountain_pass_test.txt"),
                    "towns=" + n + " passed=" + passed + " sample=" + sample +
                    " ok=" + (passed > 0 && passed * 2 >= n));
            }
            catch { }
            return passed + NpcHousePassHeal.HealHousePass(hereR, hereT);
        }
    }
}
