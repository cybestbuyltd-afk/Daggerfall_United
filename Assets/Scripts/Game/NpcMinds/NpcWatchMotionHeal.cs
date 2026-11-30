// NPC Minds - F-watch-motion: bandit watch lessons open a watchhouse works motion.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcWatchMotionHeal
    {
        /// <summary>F-watch-motion: WatchBoost tip opens watchhouse works when the house is missing.</summary>
        public static int HealWatchMotion(string hereR, string hereT)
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
                NpcProfile p = folk.Find(x => x != null && x != by && SocietySim.CanAct(x) &&
                    x.Occupation != "child");
                if (p == null)
                    continue;
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                if (ot == null)
                    continue;
                n++;
                var stripped = new List<Project>();
                if (ots.Projects != null)
                    foreach (Project pr in ots.Projects)
                        if (pr != null && pr.Kind == NpcPublicWorks.Watchhouse && pr.Status == "done")
                        {
                            pr.Status = "held";
                            stripped.Add(pr);
                        }
                // Reason: Has road+market so bandit cut-off does not tip those over watchhouse.
                if (ots.Projects == null) ots.Projects = new List<Project>();
                if (!NpcPublicWorks.Has(ots, NpcPublicWorks.Road))
                    ots.Projects.Add(new Project
                    {
                        Id = NpcSimStore.NextId(), Kind = NpcPublicWorks.Road, Status = "done",
                        Name = "heal road", Cost = 220, Funds = 220, Progress = 100
                    });
                if (!NpcPublicWorks.Has(ots, NpcPublicWorks.Market))
                    ots.Projects.Add(new Project
                    {
                        Id = NpcSimStore.NextId(), Kind = NpcPublicWorks.Market, Status = "done",
                        Name = "heal market", Cost = 180, Funds = 180, Progress = 100
                    });
                if (ots.Motions != null)
                    ots.Motions.RemoveAll(m => m != null &&
                        (m.Kind == "works" || m.Kind == "guards" || m.Status == "open" ||
                         m.Status == "saving"));
                if (ots.History != null)
                    ots.History.RemoveAll(h => h != null &&
                        (h.IndexOf("cut off the road") >= 0 || h.IndexOf("|fail|") >= 0 ||
                         h.IndexOf("|violence|") >= 0 || h.IndexOf("famine") >= 0));
                ots.NextElectionDay = day + 100;
                ots.ElectedDay = day - 10;
                ots.Purse = Mathf.Max(ots.Purse, 280);
                ots.Homes = Mathf.Max(ots.Homes, folk.Count + 20);
                ots.GuardFund = Mathf.Max(ots.GuardFund, 2);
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
                NpcAlarm.ClearToldToday();
                TownTalkAct.Do(p, "tell the watch", "bandits on the road", true);
                NpcWorksPick.Propose(ot, ots, folk, by, day);
                bool ok = ots.Motions != null && ots.Motions.Exists(m =>
                    m != null && m.Kind == "works" && m.Target == NpcPublicWorks.Watchhouse);
                foreach (Project pr in stripped)
                    pr.Status = "done";
                if (ok)
                {
                    moved++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " need=" +
                                 NpcWorksPick.WatchNeedScore(ots, folk);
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
                File.WriteAllText(Path.Combine(dir, "watch_motion_test.txt"),
                    "towns=" + n + " moved=" + moved + " sample=" + sample + " ok=" + (moved > 0));
            }
            catch { }
            return moved + HealHallMotion(hereR, hereT);
        }

        /// <summary>F-hall-motion: enough |law| history opens a town hall works motion.</summary>
        public static int HealHallMotion(string hereR, string hereT)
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
                        if (pr != null && pr.Kind == NpcWorksPick.Hall && pr.Status == "done")
                        {
                            pr.Status = "held";
                            stripped.Add(pr);
                        }
                // Reason: leave guild missing so Hall tip 110 must beat GuildScore(~95).
                if (ots.Projects != null)
                    foreach (Project pr in ots.Projects)
                        if (pr != null && pr.Kind == NpcWorksPick.Guildhall && pr.Status == "done")
                        {
                            pr.Status = "held";
                            stripped.Add(pr);
                        }
                if (ots.Projects == null) ots.Projects = new List<Project>();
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
                if (!NpcPublicWorks.Has(ots, NpcPublicWorks.Market))
                    ots.Projects.Add(new Project
                    {
                        Id = NpcSimStore.NextId(), Kind = NpcPublicWorks.Market, Status = "done",
                        Name = "heal market", Cost = 180, Funds = 180, Progress = 100
                    });
                if (ots.Motions != null)
                    ots.Motions.RemoveAll(m => m != null &&
                        (m.Kind == "works" || m.Status == "open" || m.Status == "saving"));
                if (ots.History != null)
                    ots.History.RemoveAll(h => h != null &&
                        (h.IndexOf("|law|") >= 0 || h.IndexOf("cut off the road") >= 0 ||
                         h.IndexOf("famine") >= 0 || h.IndexOf("|fail|") >= 0 ||
                         h.IndexOf("|violence|") >= 0));
                // Reason: three law rows tip HallScore to 110.
                if (ots.History == null) ots.History = new List<string>();
                ots.History.Add((day - 5) + "|law|heal hall law one");
                ots.History.Add((day - 4) + "|law|heal hall law two");
                ots.History.Add((day - 3) + "|law|heal hall law three");
                ots.NextElectionDay = day + 100;
                ots.ElectedDay = day - 10;
                ots.Purse = Mathf.Max(ots.Purse, 220);
                ots.Homes = Mathf.Max(ots.Homes, folk.Count + 20);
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
                NpcWorksPick.Propose(ot, ots, folk, by, day);
                bool ok = ots.Motions != null && ots.Motions.Exists(m =>
                    m != null && m.Kind == "works" && m.Target == NpcWorksPick.Hall);
                foreach (Project pr in stripped)
                    pr.Status = "done";
                if (ok)
                {
                    moved++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + by.Name + " need=" +
                                 NpcWorksPick.HallNeedScore(ots);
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
                File.WriteAllText(Path.Combine(dir, "hall_motion_test.txt"),
                    "towns=" + n + " moved=" + moved + " sample=" + sample + " ok=" + (moved > 0));
            }
            catch { }
            return moved + HealFountainMotion(hereR, hereT);
        }

        /// <summary>F-fountain-motion: feast history with a hall opens a fountain works motion.</summary>
        public static int HealFountainMotion(string hereR, string hereT)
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
                        if (pr != null &&
                            (pr.Kind == NpcWorksPick.Fountain || pr.Kind == NpcWorksPick.Guildhall) &&
                            pr.Status == "done")
                        {
                            pr.Status = "held";
                            stripped.Add(pr);
                        }
                if (ots.Projects == null) ots.Projects = new List<Project>();
                if (!NpcPublicWorks.Has(ots, NpcWorksPick.Hall))
                    ots.Projects.Add(new Project
                    {
                        Id = NpcSimStore.NextId(), Kind = NpcWorksPick.Hall, Status = "done",
                        Name = "heal hall", Cost = 200, Funds = 200, Progress = 100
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
                if (!NpcPublicWorks.Has(ots, NpcPublicWorks.Market))
                    ots.Projects.Add(new Project
                    {
                        Id = NpcSimStore.NextId(), Kind = NpcPublicWorks.Market, Status = "done",
                        Name = "heal market", Cost = 180, Funds = 180, Progress = 100
                    });
                if (ots.Motions != null)
                    ots.Motions.RemoveAll(m => m != null &&
                        (m.Kind == "works" || m.Status == "open" || m.Status == "saving"));
                if (ots.History != null)
                    ots.History.RemoveAll(h => h != null &&
                        (h.IndexOf("|feast|") >= 0 || h.IndexOf("|gather|") >= 0 ||
                         h.IndexOf("|law|") >= 0 || h.IndexOf("cut off the road") >= 0 ||
                         h.IndexOf("famine") >= 0 || h.IndexOf("|fail|") >= 0 ||
                         h.IndexOf("|violence|") >= 0));
                if (ots.History == null) ots.History = new List<string>();
                ots.History.Add((day - 5) + "|feast|heal fountain feast one");
                ots.History.Add((day - 4) + "|feast|heal fountain feast two");
                ots.NextElectionDay = day + 100;
                ots.ElectedDay = day - 10;
                ots.Purse = Mathf.Max(ots.Purse, 160);
                ots.Homes = Mathf.Max(ots.Homes, folk.Count + 20);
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
                NpcWorksPick.Propose(ot, ots, folk, by, day);
                bool ok = ots.Motions != null && ots.Motions.Exists(m =>
                    m != null && m.Kind == "works" && m.Target == NpcWorksPick.Fountain);
                foreach (Project pr in stripped)
                    pr.Status = "done";
                if (ok)
                {
                    moved++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + by.Name + " need=" +
                                 NpcWorksPick.FountainNeedScore(ots);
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
                File.WriteAllText(Path.Combine(dir, "fountain_motion_test.txt"),
                    "towns=" + n + " moved=" + moved + " sample=" + sample + " ok=" + (moved > 0));
            }
            catch { }
            return moved + HealHouseMotion(hereR, hereT);
        }

        /// <summary>F-house-motion: full homes open a townhouse works motion over guild.</summary>
        public static int HealHouseMotion(string hereR, string hereT)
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
                        if (pr != null &&
                            (pr.Kind == NpcPublicWorks.TownHouse || pr.Kind == NpcWorksPick.Guildhall) &&
                            pr.Status == "done")
                        {
                            pr.Status = "held";
                            stripped.Add(pr);
                        }
                if (ots.Projects == null) ots.Projects = new List<Project>();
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
                if (!NpcPublicWorks.Has(ots, NpcPublicWorks.Market))
                    ots.Projects.Add(new Project
                    {
                        Id = NpcSimStore.NextId(), Kind = NpcPublicWorks.Market, Status = "done",
                        Name = "heal market", Cost = 180, Funds = 180, Progress = 100
                    });
                if (ots.Motions != null)
                    ots.Motions.RemoveAll(m => m != null &&
                        (m.Kind == "works" || m.Status == "open" || m.Status == "saving"));
                if (ots.History != null)
                    ots.History.RemoveAll(h => h != null &&
                        (h.IndexOf("|law|") >= 0 || h.IndexOf("|feast|") >= 0 ||
                         h.IndexOf("cut off the road") >= 0 || h.IndexOf("famine") >= 0 ||
                         h.IndexOf("|fail|") >= 0 || h.IndexOf("|violence|") >= 0));
                // Reason: Homes short of folk so HouseScore tips; leave guild missing to prove beat 95.
                ots.Homes = Mathf.Max(1, folk.Count - 5);
                ots.NextElectionDay = day + 100;
                ots.ElectedDay = day - 10;
                ots.Purse = Mathf.Max(ots.Purse, 280);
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
                NpcWorksPick.Propose(ot, ots, folk, by, day);
                bool ok = ots.Motions != null && ots.Motions.Exists(m =>
                    m != null && m.Kind == "works" && m.Target == NpcPublicWorks.TownHouse);
                foreach (Project pr in stripped)
                    pr.Status = "done";
                if (ok)
                {
                    moved++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + by.Name + " need=" +
                                 NpcWorksPick.HouseNeedScore(ots, folk);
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
                File.WriteAllText(Path.Combine(dir, "house_motion_test.txt"),
                    "towns=" + n + " moved=" + moved + " sample=" + sample + " ok=" + (moved > 0));
            }
            catch { }
            return moved + NpcGuildMotionHeal.HealGuildMotion(hereR, hereT);
        }
    }
}
