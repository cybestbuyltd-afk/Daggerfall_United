// NPC Minds - F-works-standing: finished tipped works raise council OfficeRep via RewardBuilt.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcWorksStandingHeal
    {
        /// <summary>F-works-standing: CloseBuild→RewardBuilt lifts sitting councillor OfficeRep +6.</summary>
        public static int HealWorksStanding(string hereR, string hereT)
        {
            int n = 0, raised = 0;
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
                        else if (pr != null && pr.Kind == NpcPublicWorks.Granary &&
                                 (pr.Status == "done" || pr.Status == "building"))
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
                if (!NpcPublicWorks.Has(ots, NpcPublicWorks.Farm))
                    ots.Projects.Add(new Project
                    {
                        Id = NpcSimStore.NextId(), Kind = NpcPublicWorks.Farm, Status = "done",
                        Name = "heal farm", Cost = 150, Funds = 150, Progress = 100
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
                        (h.IndexOf("famine") >= 0 || h.IndexOf("ran out of food") >= 0 ||
                         h.IndexOf("cut off the road") >= 0 || h.IndexOf("market went empty") >= 0 ||
                         h.IndexOf("|law|") >= 0 || h.IndexOf("|feast|") >= 0 ||
                         h.IndexOf("|fail|") >= 0 || h.IndexOf("|violence|") >= 0));
                if (ots.History == null) ots.History = new List<string>();
                ots.History.Add((day - 2) + "|crisis|heal famine Remember for works standing");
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
                // Reason: known baseline so RewardBuilt +6 is measurable.
                const int baseRep = 40;
                foreach (string ck in ots.Council)
                {
                    NpcProfile c = NpcProfileStore.FindByKey(ck);
                    if (c == null) continue;
                    NpcOfficial.SetRepPublic(c, baseRep);
                    // Reason: Note() dedupes against MemoryRecords; strip both so RewardBuilt re-plants.
                    if (c.Memories != null)
                        c.Memories.RemoveAll(m => m != null && m.Contains("my standing rose"));
                    if (c.MemoryRecords != null)
                        c.MemoryRecords.RemoveAll(r => r != null && r.Text != null &&
                            r.Text.Contains("my standing rose"));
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
                NpcWorksPick.Propose(ot, ots, folk, by, day);
                if (ots.Motions != null)
                    foreach (CouncilMotion m in ots.Motions)
                        if (m != null && m.Kind == "works" && m.Status == "open")
                            m.Day = day - 1;
                NpcCouncil.Day(ot, ots, folk, day, new System.Random(61));
                Project built = ots.Projects != null
                    ? ots.Projects.Find(pr => pr != null && pr.Kind == NpcPublicWorks.Granary &&
                        pr.Status == "building" && !stripped.Contains(pr))
                    : null;
                if (built != null)
                {
                    built.Progress = 100;
                    NpcProperty.CloseBuild(ot, ots, built, day);
                }
                int after = NpcOfficial.OfficeRep(by);
                bool roseMem = (by.Memories != null &&
                    by.Memories.Exists(m => m != null && m.Contains("my standing rose"))) ||
                    (by.MemoryRecords != null &&
                     by.MemoryRecords.Exists(r => r != null && r.Text != null &&
                         r.Text.Contains("my standing rose")));
                bool ok = built != null && NpcPublicWorks.Has(ots, NpcPublicWorks.Granary) &&
                          after == baseRep + 6 && roseMem;
                foreach (Project pr in stripped)
                {
                    if (NpcPublicWorks.Has(ots, NpcPublicWorks.Granary) && pr.Kind == NpcPublicWorks.Granary)
                        continue;
                    pr.Status = "done";
                }
                foreach (Project pr in wasBuilding)
                    if (pr.Status == "held")
                        pr.Status = "building";
                if (ok)
                {
                    raised++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + by.Name + " rep=" + after + " mem=True";
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " has=" + NpcPublicWorks.Has(ots, NpcPublicWorks.Granary) +
                             " rep=" + after + " mem=" + roseMem;
            }
            if (raised > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "works_standing_test.txt"),
                    "towns=" + n + " raised=" + raised + " sample=" + sample +
                    " ok=" + (raised > 0 && raised * 2 >= n));
            }
            catch { }
            return raised + NpcWorksLearnedHeal.HealWorksLearned(hereR, hereT);
        }
    }
}
