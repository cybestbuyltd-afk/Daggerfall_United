// NPC Minds - prices for all goods (T4.08): gradual, bounded, from local stock and demand.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcPrices
    {
        public const int Min = 2, Max = 20, Default = 4;

        /// <summary>Current price for a goods kind in this town (creates a mid default if unseen).</summary>
        public static int Of(TownSim ts, string kind)
        {
            if (ts == null || string.IsNullOrEmpty(kind))
                return Default;
            if (ts.Prices == null)
                ts.Prices = new List<string>();
            string key = kind.ToLowerInvariant();
            for (int i = 0; i < ts.Prices.Count; i++)
            {
                string row = ts.Prices[i];
                int bar = row == null ? -1 : row.IndexOf('|');
                if (bar <= 0)
                    continue;
                if (row.Substring(0, bar).ToLowerInvariant() != key)
                    continue;
                int p;
                if (int.TryParse(row.Substring(bar + 1), out p))
                    return Mathf.Clamp(p, Min, Max);
            }
            ts.Prices.Add(key + "|" + Default);
            return Default;
        }

        /// <summary>Set a price after a gradual step; keeps the row list in sync.</summary>
        public static void Set(TownSim ts, string kind, int price)
        {
            if (ts == null || string.IsNullOrEmpty(kind))
                return;
            if (ts.Prices == null)
                ts.Prices = new List<string>();
            string key = kind.ToLowerInvariant();
            price = Mathf.Clamp(price, Min, Max);
            for (int i = 0; i < ts.Prices.Count; i++)
            {
                string row = ts.Prices[i];
                int bar = row == null ? -1 : row.IndexOf('|');
                if (bar > 0 && row.Substring(0, bar).ToLowerInvariant() == key)
                {
                    ts.Prices[i] = key + "|" + price;
                    return;
                }
            }
            ts.Prices.Add(key + "|" + price);
        }

        /// <summary>One day: nudge each seen kind by stock vs how many folk want that trade's goods.</summary>
        public static void Day(TownSim ts, List<NpcProfile> folk, System.Random rng)
        {
            if (ts == null || folk == null)
                return;
            var stock = new Dictionary<string, int>();
            var demand = new Dictionary<string, int>();
            foreach (NpcProfile p in folk)
            {
                if (p == null || p.Goods == null)
                    continue;
                for (int i = 0; i < p.Goods.Count; i++)
                {
                    string k = KindToken(p.Goods[i]);
                    if (string.IsNullOrEmpty(k))
                        continue;
                    int n;
                    stock.TryGetValue(k, out n);
                    stock[k] = n + 1;
                }
                string want = NpcInventory.MainKind(p.Occupation);
                if (!string.IsNullOrEmpty(want) && SocietySim.CanAct(p) && p.Gold >= Of(ts, want))
                {
                    int d;
                    demand.TryGetValue(want, out d);
                    demand[want] = d + 1;
                }
            }
            // Reason: food already has FoodPrice - keep it as the meal market and mirror into Prices.
            if (ts.FoodPrice > 0)
                Set(ts, "food", ts.FoodPrice);
            foreach (KeyValuePair<string, int> kv in stock)
            {
                string kind = kv.Key;
                int have = kv.Value;
                int want;
                demand.TryGetValue(kind, out want);
                int price = Of(ts, kind);
                int before = price;
                // Reason: scarce + wanted -> up; plenty vs little demand -> down; one step a day.
                if (have <= 2 && want >= 2)
                    price++;
                else if (have >= 10 && want <= 1)
                    price--;
                else if (have < want)
                    price++;
                else if (have > want * 2 && want >= 0)
                    price--;
                price = Mathf.Clamp(price, Min, Max);
                if (price != before)
                {
                    Set(ts, kind, price);
                    if (rng == null || rng.Next(8) == 0)
                        NpcHandover.Dbg("H203", "price move", "{\"town\":" + NpcHandover.Q(ts.Town) + ",\"kind\":" + NpcHandover.Q(kind) +
                            ",\"stock\":" + have + ",\"demand\":" + want + ",\"from\":" + before + ",\"to\":" + price + "}");
                }
            }
            NpcHandover.Dbg("H203", "prices day", "{\"town\":" + NpcHandover.Q(ts.Town) + ",\"kinds\":" + (ts.Prices == null ? 0 : ts.Prices.Count) +
                ",\"food\":" + ts.FoodPrice + ",\"sample\":" + NpcHandover.Q(Sample(ts)) + "}");
        }

        static string KindToken(string entry)
        {
            if (string.IsNullOrEmpty(entry))
                return "";
            // Reason: price by trade class (weapon/clothing/...), not every unique item name.
            int colon = entry.IndexOf(':');
            if (colon > 0)
                return entry.Substring(0, colon).ToLowerInvariant();
            int pipe = entry.IndexOf('|');
            return (pipe > 0 ? entry.Substring(0, pipe) : entry).ToLowerInvariant();
        }

        static string Sample(TownSim ts)
        {
            if (ts.Prices == null || ts.Prices.Count == 0)
                return "";
            int n = Mathf.Min(4, ts.Prices.Count);
            var parts = new List<string>();
            for (int i = 0; i < n; i++)
                parts.Add(ts.Prices[i]);
            return string.Join(",", parts.ToArray());
        }
    }
}
