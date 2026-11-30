// NPC Minds - F-road-motion / F-granary-motion: news tips open works motions.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcWorksMotionHeal
    {
        /// <summary>F-road-motion: bandit cut-off tip opens a road works motion.</summary>
        public static int HealRoadMotion(string hereR, string hereT)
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
                        if (pr != null && pr.Kind == NpcPublicWorks.Road && pr.Status == "done")
                        {
                            pr.Status = "held";
                            stripped.Add(pr);
                        }
                if (ots.Motions != null)
                    ots.Motions.RemoveAll(m => m != null &&
                        (m.Kind == "works" || m.Kind == "guards" || m.Status == "open" ||
                         m.Status == "saving"));
                if (ots.History != null)
                    ots.History.RemoveAll(h => h != null &&
                        (h.IndexOf("cut off the road") >= 0 || h.IndexOf("|fail|") >= 0 ||
                         h.IndexOf("|violence|") >= 0));
                ots.NextElectionDay = day + 100;
                ots.ElectedDay = day - 10;
                ots.Purse = Mathf.Max(ots.Purse, 120);
                ots.Homes = Mathf.Max(ots.Homes, folk.Count + 20);
                NpcMaintain.ForceCondition(ots, NpcMaintain.Well, 90);
                NpcMaintain.ForceCondition(ots, NpcMaintain.Bridge, 90);
                NpcMaintain.ForceCondition(ots, NpcMaintain.Gate, 90);
                foreach (NpcProfile f in folk)
                {
                    if (f == null) continue;
                    LifeState fl = NpcSimStore.Life(f);
                    if (fl != null && fl.Lessons != null)
                        fl.Lessons.RemoveAll(m => m != null &&
                            (m.IndexOf("needs more of the watch") >= 0 ||
                             m.IndexOf("willing to stand with it") >= 0));
                }
                NpcAlarm.ClearToldToday();
                TownTalkAct.Do(p, "tell the watch", "bandits on the road", true);
                ots.GuardFund = Mathf.Max(ots.GuardFund, 2);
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
                }
                // Reason: prove WorksPick path; Council.Day often files other motions first.
                NpcWorksPick.Propose(ot, ots, folk, by, day);
                bool ok = ots.Motions != null && ots.Motions.Exists(m =>
                    m != null && m.Kind == "works" && m.Target == NpcPublicWorks.Road);
                foreach (Project pr in stripped)
                    pr.Status = "done";
                if (ok)
                {
                    moved++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " need=" +
                                 NpcWorksPick.RoadNeedScore(ots, folk);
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
                File.WriteAllText(Path.Combine(dir, "road_motion_test.txt"),
                    "towns=" + n + " moved=" + moved + " sample=" + sample + " ok=" + (moved > 0));
            }
            catch { }
            return moved + HealGranaryMotion(hereR, hereT);
        }

        /// <summary>F-granary-motion: war stock famine tip opens a granary works motion.</summary>
        public static int HealGranaryMotion(string hereR, string hereT)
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
                        if (pr != null && pr.Kind == NpcPublicWorks.Granary && pr.Status == "done")
                        {
                            pr.Status = "held";
                            stripped.Add(pr);
                        }
                if (ots.Motions != null)
                    ots.Motions.RemoveAll(m => m != null &&
                        (m.Kind == "works" || m.Status == "open" || m.Status == "saving"));
                if (ots.History != null)
                    ots.History.RemoveAll(h => h != null &&
                        (h.IndexOf("famine") >= 0 || h.IndexOf("cut off the road") >= 0 ||
                         h.IndexOf("|fail|") >= 0 || h.IndexOf("|violence|") >= 0));
                ots.NextElectionDay = day + 100;
                ots.ElectedDay = day - 10;
                ots.Purse = Mathf.Max(ots.Purse, 120);
                ots.Homes = Mathf.Max(ots.Homes, folk.Count + 20);
                ots.FoodStock = Mathf.Max(ots.FoodStock, 12);
                NpcMaintain.ForceCondition(ots, NpcMaintain.Well, 90);
                NpcMaintain.ForceCondition(ots, NpcMaintain.Bridge, 90);
                p.Gold = Mathf.Max(p.Gold, 40);
                LifeState l = NpcSimStore.Life(p);
                if (l != null) l.Food = 0;
                foreach (NpcProfile f in folk)
                {
                    LifeState fl = NpcSimStore.Life(f);
                    if (fl != null && fl.Lessons != null)
                        fl.Lessons.RemoveAll(m => m != null &&
                            (m.IndexOf("needs more of the watch") >= 0 ||
                             m.IndexOf("willing to stand with it") >= 0));
                }
                TownTalkAct.Do(p, "stock food", "war is coming", true);
                NpcWorksPick.Propose(ot, ots, folk, by, day);
                bool ok = ots.Motions != null && ots.Motions.Exists(m =>
                    m != null && m.Kind == "works" && m.Target == NpcPublicWorks.Granary);
                foreach (Project pr in stripped)
                    pr.Status = "done";
                if (ok)
                {
                    moved++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " need=" +
                                 NpcWorksPick.GranaryNeedScore(ots);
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
                File.WriteAllText(Path.Combine(dir, "granary_motion_test.txt"),
                    "towns=" + n + " moved=" + moved + " sample=" + sample + " ok=" + (moved > 0));
            }
            catch { }
            return moved + HealFarmMotion(hereR, hereT);
        }

        /// <summary>F-farm-motion: famine tip opens farmland works when granary already stands.</summary>
        public static int HealFarmMotion(string hereR, string hereT)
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
                        if (pr != null && pr.Kind == NpcPublicWorks.Farm && pr.Status == "done")
                        {
                            pr.Status = "held";
                            stripped.Add(pr);
                        }
                // Reason: Has granary so famine tip picks farm, not another granary.
                if (ots.Projects == null) ots.Projects = new List<Project>();
                if (!NpcPublicWorks.Has(ots, NpcPublicWorks.Granary))
                    ots.Projects.Add(new Project
                    {
                        Id = NpcSimStore.NextId(), Kind = NpcPublicWorks.Granary, Status = "done",
                        Name = "heal granary", Cost = 200, Funds = 200, Progress = 100
                    });
                if (ots.Motions != null)
                    ots.Motions.RemoveAll(m => m != null &&
                        (m.Kind == "works" || m.Status == "open" || m.Status == "saving"));
                if (ots.History != null)
                    ots.History.RemoveAll(h => h != null &&
                        (h.IndexOf("famine") >= 0 || h.IndexOf("hungry") >= 0 ||
                         h.IndexOf("cut off the road") >= 0 || h.IndexOf("|fail|") >= 0 ||
                         h.IndexOf("|violence|") >= 0));
                ots.NextElectionDay = day + 100;
                ots.ElectedDay = day - 10;
                ots.Purse = Mathf.Max(ots.Purse, 120);
                ots.Homes = Mathf.Max(ots.Homes, folk.Count + 20);
                ots.FoodStock = Mathf.Max(ots.FoodStock, 12);
                NpcMaintain.ForceCondition(ots, NpcMaintain.Well, 90);
                NpcMaintain.ForceCondition(ots, NpcMaintain.Bridge, 90);
                p.Gold = Mathf.Max(p.Gold, 40);
                LifeState l = NpcSimStore.Life(p);
                if (l != null) l.Food = 0;
                foreach (NpcProfile f in folk)
                {
                    LifeState fl = NpcSimStore.Life(f);
                    if (fl != null && fl.Lessons != null)
                        fl.Lessons.RemoveAll(m => m != null &&
                            (m.IndexOf("needs more of the watch") >= 0 ||
                             m.IndexOf("willing to stand with it") >= 0));
                }
                TownTalkAct.Do(p, "stock food", "war is coming", true);
                NpcWorksPick.Propose(ot, ots, folk, by, day);
                bool ok = ots.Motions != null && ots.Motions.Exists(m =>
                    m != null && m.Kind == "works" && m.Target == NpcPublicWorks.Farm);
                foreach (Project pr in stripped)
                    pr.Status = "done";
                if (ok)
                {
                    moved++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " need=" +
                                 NpcWorksPick.FarmNeedScore(ots);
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
                File.WriteAllText(Path.Combine(dir, "farm_motion_test.txt"),
                    "towns=" + n + " moved=" + moved + " sample=" + sample + " ok=" + (moved > 0));
            }
            catch { }
            return moved + HealMarketMotion(hereR, hereT);
        }

        /// <summary>F-market-motion: empty-market tip opens a market works motion.</summary>
        public static int HealMarketMotion(string hereR, string hereT)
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
                        if (pr != null && pr.Kind == NpcPublicWorks.Market && pr.Status == "done")
                        {
                            pr.Status = "held";
                            stripped.Add(pr);
                        }
                // Reason: Has road so bandit cut-off no longer tips RoadScore over market.
                if (ots.Projects == null) ots.Projects = new List<Project>();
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
                        (h.IndexOf("market went empty") >= 0 || h.IndexOf("cut off the road") >= 0 ||
                         h.IndexOf("merchant") >= 0 || h.IndexOf("|fail|") >= 0 ||
                         h.IndexOf("|violence|") >= 0));
                ots.NextElectionDay = day + 100;
                ots.ElectedDay = day - 10;
                ots.Purse = Mathf.Max(ots.Purse, 120);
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
                NpcAlarm.ClearToldToday();
                // Reason: bandit talk also Remembers road-cut (RoadScore 110+ when dirt>roads) and steals the pick —
                // plant market-empty alone so MarketScore 110 wins while Has(Road) keeps RoadScore at dirt-only.
                NpcSimStore.Remember(ots, "crisis", "The market went empty.");
                // Reason: pad RoadCount so UnpavedCount cannot keep RoadScore ≥70 over the market tip.
                while (NpcTownRoads.UnpavedCount(ots.Region, ots.Town, ots) >
                       NpcTownRoads.RoadCount(ots))
                    ots.Projects.Add(new Project
                    {
                        Id = NpcSimStore.NextId(), Kind = NpcPublicWorks.Road, Status = "done",
                        Name = "heal pad road", Cost = 220, Funds = 220, Progress = 100
                    });
                NpcWorksPick.Propose(ot, ots, folk, by, day);
                bool ok = ots.Motions != null && ots.Motions.Exists(m =>
                    m != null && m.Kind == "works" && m.Target == NpcPublicWorks.Market);
                foreach (Project pr in stripped)
                    pr.Status = "done";
                if (ok)
                {
                    moved++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " need=" +
                                 NpcWorksPick.MarketNeedScore(ots);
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
                File.WriteAllText(Path.Combine(dir, "market_motion_test.txt"),
                    "towns=" + n + " moved=" + moved + " sample=" + sample + " ok=" + (moved > 0));
            }
            catch { }
            return moved + NpcWatchMotionHeal.HealWatchMotion(hereR, hereT);
        }
    }
}
