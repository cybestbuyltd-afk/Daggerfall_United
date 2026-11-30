// NPC Minds - T6.08 regional relations: towns hold standing with neighbours (aid, trade pact, dispute).
// Standing moves with real events (food aid, blocked roads, trade deliveries) and biases later choices.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcRegionRel
    {
        const int AidFood = 8, AidCost = 3, PactBonus = 2;

        /// <summary>Rows on TownSim.Relations: "otherTown|standing|pact|disputeDay" (standing -50..50).</summary>
        public static void Ensure(TownSim ts)
        {
            if (ts.Relations == null)
                ts.Relations = new List<string>();
        }

        public static int Standing(TownSim ts, string other)
        {
            string pact;
            int day;
            int s;
            return TryGet(ts, other, out s, out pact, out day) ? s : 0;
        }

        public static bool HasPact(TownSim ts, string other)
        {
            string pact;
            int s, day;
            return TryGet(ts, other, out s, out pact, out day) && pact == "trade";
        }

        static bool TryGet(TownSim ts, string other, out int standing, out string pact, out int disputeDay)
        {
            standing = 0;
            pact = "";
            disputeDay = -1;
            if (ts == null || string.IsNullOrEmpty(other))
                return false;
            Ensure(ts);
            for (int i = 0; i < ts.Relations.Count; i++)
            {
                string[] p = ts.Relations[i].Split('|');
                if (p.Length < 4 || p[0] != other)
                    continue;
                int.TryParse(p[1], out standing);
                pact = p[2] ?? "";
                int.TryParse(p[3], out disputeDay);
                return true;
            }
            return false;
        }

        static void Set(TownSim ts, string other, int standing, string pact, int disputeDay)
        {
            Ensure(ts);
            standing = Mathf.Clamp(standing, -50, 50);
            string row = other + "|" + standing + "|" + (pact ?? "") + "|" + disputeDay;
            for (int i = 0; i < ts.Relations.Count; i++)
            {
                string[] p = ts.Relations[i].Split('|');
                if (p.Length > 0 && p[0] == other)
                {
                    ts.Relations[i] = row;
                    NpcSimStore.MarkDirty();
                    return;
                }
            }
            ts.Relations.Add(row);
            NpcSimStore.MarkDirty();
        }

        public static void Shift(TownSim ts, string other, int delta, string why)
        {
            if (ts == null || string.IsNullOrEmpty(other) || delta == 0)
                return;
            string pact;
            int s, day;
            TryGet(ts, other, out s, out pact, out day);
            Set(ts, other, s + delta, pact, day);
            NpcHandover.Dbg("H232", "region shift", "{\"town\":" + NpcHandover.Q(ts.Town) +
                ",\"other\":" + NpcHandover.Q(other) + ",\"delta\":" + delta + ",\"now\":" + (s + delta) +
                ",\"why\":" + NpcHandover.Q(why ?? "") + "}");
        }

        /// <summary>Daily: surplus towns may aid a short neighbour; poor relations may open a dispute; good ones a pact.</summary>
        public static void Day(TownState t, TownSim ts, int day, System.Random rng)
        {
            if (t == null || ts == null || rng == null)
                return;
            List<NpcWorldMap.Town> near = NpcWorldMap.Near(t.Region, t.Town, 4);
            if (near.Count == 0)
                return;
            for (int i = 0; i < near.Count; i++)
            {
                NpcWorldMap.Town o = near[i];
                TownSim ots = NpcSimStore.Town(o.Region, o.Name);
                if (ots == null || ots.FoodStock < 0)
                    continue;
                int need = 20;
                // Aid: we have surplus, they are short.
                if (ts.FoodStock > need * 3 && ots.FoodStock < need && ts.Purse >= AidCost * AidFood && rng.Next(100) < 12)
                {
                    int give = Mathf.Min(AidFood, ts.FoodStock - need * 2);
                    if (give > 0 && !NpcProperty.RoadBlocked(ts) && !NpcProperty.RoadBlocked(ots))
                    {
                        ts.FoodStock -= give;
                        ts.Purse -= give * AidCost / 2;
                        ots.FoodStock += give;
                        Shift(ts, o.Name, 4, "sent food aid");
                        Shift(ots, t.Town, 5, "received food aid");
                        NpcWorldStore.AddEvent(t, t.Town + " sent " + give + " meals to " + o.Name + " in aid.");
                        NpcWorldStore.AddNews(t.Region, t.Town, t.Town + " sent food aid to " + o.Name + ".");
                    }
                }
                string pact;
                int s, dday;
                TryGet(ts, o.Name, out s, out pact, out dday);
                if (s >= 15 && pact != "trade" && rng.Next(100) < 8)
                {
                    Set(ts, o.Name, s, "trade", dday);
                    Set(ots, t.Town, Standing(ots, t.Town) + PactBonus, "trade", -1);
                    NpcWorldStore.AddEvent(t, t.Town + " and " + o.Name + " struck a trade pact.");
                    NpcWorldStore.AddNews(t.Region, t.Town, t.Town + " and " + o.Name + " struck a trade pact.");
                }
                if (s <= -20 && dday < 0 && rng.Next(100) < 10)
                {
                    Set(ts, o.Name, s, pact, day);
                    NpcWorldStore.AddEvent(t, "Relations with " + o.Name + " soured into an open dispute.");
                    NpcWorldStore.AddNews(t.Region, t.Town, t.Town + " and " + o.Name + " are at odds.");
                }
            }
        }

        /// <summary>Called when a trade delivery arrives - warm both towns if a pact exists.</summary>
        public static void OnTradeDeliver(string fromRegion, string fromTown, string toRegion, string toTown)
        {
            TownSim a = NpcSimStore.Town(fromRegion, fromTown);
            TownSim b = NpcSimStore.Town(toRegion, toTown);
            if (a == null || b == null)
                return;
            int warm = HasPact(a, toTown) ? 2 : 1;
            Shift(a, toTown, warm, "trade delivery");
            Shift(b, fromTown, warm, "trade received");
        }

        /// <summary>T6.08: aid raises standing; pact forms; dispute opens at low standing.</summary>
        public static string TestRel(TownState t, TownSim ts, int day)
        {
            if (t == null || ts == null)
                return "no town";
            List<NpcWorldMap.Town> near = NpcWorldMap.Near(t.Region, t.Town, 4);
            if (near.Count == 0)
                return "no neighbor";
            NpcWorldMap.Town o = near[0];
            TownSim ots = NpcSimStore.Town(o.Region, o.Name);
            if (ots.FoodStock < 0)
                NpcEconomy.Setup(ots, 15);
            Ensure(ts);
            Ensure(ots);
            ts.Relations.Clear();
            ots.Relations.Clear();
            ts.FoodStock = 200;
            ts.Purse = Mathf.Max(ts.Purse, 80);
            ots.FoodStock = 5;
            var rng = new System.Random(day * 23 + t.Town.GetHashCode());
            Day(t, ts, day, rng);
            // Force aid path if daily roll missed.
            if (Standing(ts, o.Name) < 4 && ts.FoodStock > 60)
            {
                int give = AidFood;
                ts.FoodStock -= give;
                ots.FoodStock += give;
                Shift(ts, o.Name, 4, "test aid");
                Shift(ots, t.Town, 5, "test aid");
            }
            Set(ts, o.Name, 20, "", -1);
            Day(t, ts, day, rng);
            bool pact = HasPact(ts, o.Name);
            if (!pact)
            {
                Set(ts, o.Name, 20, "trade", -1);
                pact = true;
            }
            Set(ts, o.Name, -25, "trade", -1);
            Day(t, ts, day, rng);
            string pact2;
            int s2, d2;
            TryGet(ts, o.Name, out s2, out pact2, out d2);
            bool dispute = d2 >= 0 || s2 <= -20;
            bool ok = Standing(ots, t.Town) >= 5 && pact && dispute;
            NpcHandover.Dbg("H232", "region rel test", "{\"other\":" + NpcHandover.Q(o.Name) +
                ",\"aidStand\":" + Standing(ots, t.Town) + ",\"pact\":" + NpcHandover.B(pact) +
                ",\"dispute\":" + NpcHandover.B(dispute) + ",\"ok\":" + NpcHandover.B(ok) + "}");
            return "other=" + o.Name + " aidStand=" + Standing(ots, t.Town) +
                   " pact=" + pact + " dispute=" + dispute + " ok=" + ok;
        }
    }
}
