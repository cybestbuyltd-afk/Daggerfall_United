// NPC Minds - T2.09 water: thirst grows by the hour; people drink at home or the town well; a broken well
// forces a stream fetch and changes the day's schedule (no tavern lounge while desperate for water).
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcWater
    {
        public const int DrinkAt = 55, ThirstPerHour = 3, SleepThirst = 1;
        const int QuenchHome = 50, QuenchWell = 55, QuenchStream = 28;
        // Reason: matches NpcMaintain Damaged (30) — below that the well is not a reliable drink.
        const int WellMin = 30;

        /// <summary>True when the town well still gives drinkable water.</summary>
        public static bool WellOk(TownSim ts)
        {
            return ts != null && NpcMaintain.Condition(ts, NpcMaintain.Well) >= WellMin;
        }

        /// <summary>Hourly: thirst rises; drink when needed. Returns true when the hour was spent on water.</summary>
        public static bool Hour(NpcProfile p, LifeState l, TownSim ts, bool asleep)
        {
            if (p == null || l == null)
                return false;
            l.Thirst = Mathf.Min(100, l.Thirst + (asleep ? SleepThirst : ThirstPerHour));
            if (asleep || l.Thirst < DrinkAt)
                return false;
            return Drink(p, l, ts);
        }

        /// <summary>F-water-remote: offscreen day of thirst + drink (DayLife only ran Hour).</summary>
        public static void Day(List<NpcProfile> folk, TownSim ts)
        {
            if (folk == null)
                return;
            foreach (NpcProfile p in folk)
            {
                if (p == null)
                    continue;
                if (!SocietySim.CanAct(p) && !(p.Occupation == "child" && p.Status == "home"))
                    continue;
                LifeState l = NpcSimStore.Life(p);
                // Reason: one remote day ≈ 16 waking hours; Hour may drink mid-loop when thirsty.
                for (int h = 0; h < 16; h++)
                    Hour(p, l, ts, false);
                for (int h = 0; h < 8; h++)
                    Hour(p, l, ts, true);
            }
        }

        /// <summary>Drink from home, well, or stream. Returns true when this hour was spent on water.</summary>
        public static bool Drink(NpcProfile p, LifeState l, TownSim ts)
        {
            if (p == null || l == null)
                return false;
            if (p.HomeKey != 0 || l.Home == "inn")
            {
                l.Thirst = Mathf.Max(0, l.Thirst - QuenchHome);
                NpcEconomy.Doing(l, "drinking at home", "they keep water at home");
                l.Activity = NpcRoutine.Home;
                l.Place = NpcSchedule.PlaceOf(p, NpcRoutine.Home);
                NpcSimStore.MarkDirty();
                return true;
            }
            if (WellOk(ts))
            {
                l.Thirst = Mathf.Max(0, l.Thirst - QuenchWell);
                NpcEconomy.Doing(l, "drinking at the well", "the town well still holds");
                l.Activity = NpcRoutine.Home;
                l.Place = "the town well";
                NpcSimStore.MarkDirty();
                return true;
            }
            // Reason: broken/damaged well — stream water is worse and takes the hour (routine change).
            l.Thirst = Mathf.Max(0, l.Thirst - QuenchStream);
            NpcEconomy.Doing(l, "fetching stream water", "the town well is failing");
            l.Activity = NpcRoutine.Home;
            l.Place = "the stream outside " + (p.Town ?? "town");
            if (p.Memories.Find(m => m != null && m.Contains("stream for water")) == null)
                NpcProfileStore.AddMemory(p, "I had to fetch stream water because the well failed.");
            NpcSimStore.MarkDirty();
            return true;
        }

        /// <summary>Schedule hook: thirsty folk without home water skip the tavern while the well is down.</summary>
        public static bool DivertLeisure(NpcProfile p, LifeState l, TownSim ts, string where)
        {
            if (p == null || l == null || ts == null)
                return false;
            if (l.Thirst < DrinkAt)
                return false;
            if (p.HomeKey != 0 || l.Home == "inn")
                return false;
            if (WellOk(ts))
                return false;
            if (where != NpcRoutine.Tavern && where != NpcRoutine.Festival)
                return false;
            Drink(p, l, ts);
            return true;
        }

        /// <summary>Acceptance: home quench, well quench, broken well stream + leisure divert.</summary>
        public static string Test(TownState t, TownSim ts, List<NpcProfile> folk)
        {
            if (ts == null || folk == null)
                return "water ok=False need town";
            NpcProfile homeP = folk.Find(x => x != null && SocietySim.CanAct(x) && x.HomeKey != 0 && x.Occupation != "child");
            NpcProfile street = folk.Find(x => x != null && SocietySim.CanAct(x) && x.HomeKey == 0 && x.Occupation != "child");
            int savedKey = 0;
            // Reason: acceptance needs a street drinker; temporarily clear a home if every adult is housed.
            if (street == null && homeP != null)
            {
                street = folk.Find(x => x != null && SocietySim.CanAct(x) && x != homeP && x.Occupation != "child");
                if (street != null)
                {
                    savedKey = street.HomeKey;
                    street.HomeKey = 0;
                }
            }
            bool homeOk = false, wellOk = false, streamOk = false, divert = false;
            if (homeP != null)
            {
                LifeState lh = NpcSimStore.Life(homeP);
                lh.Thirst = 80;
                int t0 = lh.Thirst;
                homeOk = Drink(homeP, lh, ts) && lh.Thirst < t0 && (lh.Doing ?? "").IndexOf("drinking at home") >= 0;
            }
            int cond0 = NpcMaintain.Condition(ts, NpcMaintain.Well);
            NpcMaintain.SetCondPublic(ts, NpcMaintain.Well, 80);
            if (street != null)
            {
                LifeState ls = NpcSimStore.Life(street);
                ls.Thirst = 80;
                ls.Home = "";
                wellOk = Drink(street, ls, ts) && (ls.Doing ?? "").IndexOf("well") >= 0;
                NpcMaintain.SetCondPublic(ts, NpcMaintain.Well, 5);
                ls.Thirst = 80;
                streamOk = Drink(street, ls, ts) && (ls.Doing ?? "").IndexOf("stream") >= 0;
                ls.Thirst = 80;
                divert = DivertLeisure(street, ls, ts, NpcRoutine.Tavern) &&
                         (ls.Doing ?? "").IndexOf("stream") >= 0;
            }
            if (savedKey != 0 && street != null)
                street.HomeKey = savedKey;
            NpcMaintain.SetCondPublic(ts, NpcMaintain.Well, cond0);
            bool ok = homeOk && wellOk && streamOk && divert;
            string result = "water home=" + homeOk + " well=" + wellOk + " stream=" + streamOk +
                            " divert=" + divert + " ok=" + ok;
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "water_test.txt"), result);
            }
            catch { }
            return result;
        }
    }
}
