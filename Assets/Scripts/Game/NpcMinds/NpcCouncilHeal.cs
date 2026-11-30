// NPC Minds - F-guards-news: council proposes funded watch after bandit watch lessons.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcCouncilHeal
    {
        /// <summary>F-guards-news: WatchBoost from bandit word + GuardFund=0 opens a guards motion.</summary>
        public static int HealGuardsNews(string hereR, string hereT)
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
                    x.Occupation != "child" && x.Occupation != "guard");
                if (p == null)
                    continue;
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                if (ot == null)
                    continue;
                n++;
                ots.GuardFund = 0;
                if (ots.Motions != null)
                    ots.Motions.RemoveAll(m => m != null &&
                        (m.Kind == "guards" || m.Status == "open" || m.Status == "saving"));
                if (ots.History != null)
                    ots.History.RemoveAll(h => h != null &&
                        (h.IndexOf("|guards|") >= 0 || h.IndexOf("|defence|") >= 0));
                LifeState l = NpcSimStore.Life(p);
                if (l != null && l.Lessons != null)
                    l.Lessons.RemoveAll(m => m != null &&
                        (m.IndexOf("needs more of the watch") >= 0 ||
                         m.IndexOf("willing to stand with it") >= 0));
                if (p.Memories != null)
                    p.Memories.RemoveAll(m => m != null && m.IndexOf("city watch") >= 0);
                if (p.MemoryRecords != null)
                    p.MemoryRecords.RemoveAll(r => r != null && r.Text != null &&
                        r.Text.IndexOf("city watch") >= 0);
                NpcAlarm.Reset();
                // Reason: ForNews would set GuardFund>0 and block the guards motion; plant after fund clear.
                TownTalkAct.Do(p, "tell the watch", "bandits on the road", true);
                ots.GuardFund = 0;
                if (ots.Council == null || ots.Council.Count == 0)
                {
                    ots.Council = new List<string>();
                    ots.Council.Add(by.Key);
                }
                NpcCouncil.Day(ot, ots, folk, day, new System.Random(7));
                bool ok = ots.Motions != null && ots.Motions.Exists(m =>
                    m != null && m.Kind == "guards" && m.Why != null &&
                    m.Why.IndexOf("folk learned") >= 0);
                if (ok)
                {
                    moved++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " boost=" + NpcLessonChoice.WatchBoost(folk);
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
                File.WriteAllText(Path.Combine(dir, "guards_news_test.txt"),
                    "towns=" + n + " moved=" + moved + " sample=" + sample + " ok=" + (moved > 0));
            }
            catch { }
            return moved;
        }

        /// <summary>F-war-granary: fromNews war stock remembers famine and raises GranaryNeedScore.</summary>
        public static int HealWarGranary(string hereR, string hereT)
        {
            int n = 0, tipped = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null)
                    continue;
                NpcProfile p = folk.Find(x => x != null && SocietySim.CanAct(x) && x.Occupation != "child");
                if (p == null)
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
                if (ots.History != null)
                    ots.History.RemoveAll(h => h != null && h.IndexOf("famine") >= 0);
                ots.FoodStock = Mathf.Max(ots.FoodStock, 12);
                p.Gold = Mathf.Max(p.Gold, 40);
                LifeState l = NpcSimStore.Life(p);
                if (l != null) l.Food = 0;
                int before = NpcWorksPick.GranaryNeedScore(ots);
                TownTalkAct.Do(p, "stock food", "war is coming", true);
                int after = NpcWorksPick.GranaryNeedScore(ots);
                foreach (Project pr in stripped)
                    pr.Status = "done";
                if (after > before && after >= 80)
                {
                    tipped++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " score=" + before + "->" + after;
                }
            }
            if (tipped > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "war_granary_test.txt"),
                    "towns=" + n + " tipped=" + tipped + " sample=" + sample + " ok=" + (tipped > 0));
            }
            catch { }
            return tipped + HealFarmWar(hereR, hereT);
        }

        /// <summary>F-farm-war: same famine Remember tips FarmNeedScore (farmland need).</summary>
        public static int HealFarmWar(string hereR, string hereT)
        {
            int n = 0, tipped = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null)
                    continue;
                NpcProfile p = folk.Find(x => x != null && SocietySim.CanAct(x) && x.Occupation != "child");
                if (p == null)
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
                if (ots.History != null)
                    ots.History.RemoveAll(h => h != null &&
                        (h.IndexOf("famine") >= 0 || h.IndexOf("hungry") >= 0));
                ots.FoodStock = Mathf.Max(ots.FoodStock, 12);
                p.Gold = Mathf.Max(p.Gold, 40);
                LifeState l = NpcSimStore.Life(p);
                if (l != null) l.Food = 0;
                int before = NpcWorksPick.FarmNeedScore(ots);
                TownTalkAct.Do(p, "stock food", "war is coming", true);
                int after = NpcWorksPick.FarmNeedScore(ots);
                foreach (Project pr in stripped)
                    pr.Status = "done";
                // Reason: base FarmScore is 15 without famine; famine word lifts to 110.
                if (after > before && after >= 110)
                {
                    tipped++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " score=" + before + "->" + after;
                }
            }
            if (tipped > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "farm_war_test.txt"),
                    "towns=" + n + " tipped=" + tipped + " sample=" + sample + " ok=" + (tipped > 0));
            }
            catch { }
            return tipped + HealRoadNews(hereR, hereT);
        }

        /// <summary>F-road-news: bandit ForNews Remember tips RoadNeedScore.</summary>
        public static int HealRoadNews(string hereR, string hereT)
        {
            int n = 0, tipped = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null)
                    continue;
                NpcProfile p = folk.Find(x => x != null && SocietySim.CanAct(x) && x.Occupation != "child");
                if (p == null)
                    continue;
                n++;
                if (ots.History != null)
                    ots.History.RemoveAll(h => h != null && h.IndexOf("cut off the road") >= 0);
                if (p.Memories != null)
                    p.Memories.RemoveAll(m => m != null &&
                        (m.IndexOf("robbed me on the way") >= 0 || m.IndexOf("robbed on the road") >= 0));
                int before = NpcWorksPick.RoadNeedScore(ots, folk);
                TownTalkAct.Do(p, "tell the watch", "bandits on the road", true);
                int after = NpcWorksPick.RoadNeedScore(ots, folk);
                // Reason: base RoadNeed is 0 without cut-off; bandit Remember lifts to 110.
                if (after > before && after >= 110)
                {
                    tipped++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " score=" + before + "->" + after;
                }
            }
            if (tipped > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "road_news_test.txt"),
                    "towns=" + n + " tipped=" + tipped + " sample=" + sample + " ok=" + (tipped > 0));
            }
            catch { }
            return tipped + HealMarketRoad(hereR, hereT);
        }

        /// <summary>F-market-road: same cut-off Remember tips MarketNeedScore.</summary>
        public static int HealMarketRoad(string hereR, string hereT)
        {
            int n = 0, tipped = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null)
                    continue;
                NpcProfile p = folk.Find(x => x != null && SocietySim.CanAct(x) && x.Occupation != "child");
                if (p == null)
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
                if (ots.History != null)
                    ots.History.RemoveAll(h => h != null &&
                        (h.IndexOf("market went empty") >= 0 || h.IndexOf("cut off the road") >= 0 ||
                         h.IndexOf("merchant") >= 0));
                // Reason: HealRoadNews already filled reported[day]; ForNews would no-op without this.
                NpcAlarm.ClearToldToday();
                int before = NpcWorksPick.MarketNeedScore(ots);
                TownTalkAct.Do(p, "tell the watch", "bandits on the road", true);
                int after = NpcWorksPick.MarketNeedScore(ots);
                foreach (Project pr in stripped)
                    pr.Status = "done";
                // Reason: base MarketNeed is 20; cut-off Remember lifts to 110 (F-market-motion).
                if (after > before && after >= 110)
                {
                    tipped++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " score=" + before + "->" + after;
                }
            }
            if (tipped > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "market_road_test.txt"),
                    "towns=" + n + " tipped=" + tipped + " sample=" + sample + " ok=" + (tipped > 0));
            }
            catch { }
            return tipped + NpcWorksMotionHeal.HealRoadMotion(hereR, hereT);
        }
    }
}
