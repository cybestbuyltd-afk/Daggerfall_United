// NPC Minds - food storage capacity and spoilage (T4.10): larder and market lose meals each day when over capacity.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcSpoil
    {
        public const int HomeCap = 6, MarketCapBase = 40, MarketCapPer = 2, GranaryBonus = 80;

        /// <summary>Town market + each household larder: clamp capacity, then spoil a little surplus.</summary>
        public static void Day(TownSim ts, List<NpcProfile> folk, System.Random rng)
        {
            if (ts == null)
                return;
            int cap = MarketCap(ts, folk == null ? 0 : folk.Count);
            int beforeMarket = ts.FoodStock;
            int spoiledMarket = 0;
            if (ts.FoodStock > cap)
            {
                spoiledMarket = ts.FoodStock - cap;
                ts.FoodStock = cap;
            }
            // Reason: even under cap, a little rot - more when stock is high relative to capacity.
            if (ts.FoodStock > cap / 2 && (rng == null || rng.Next(3) != 0))
            {
                int rot = Mathf.Max(1, ts.FoodStock / 20);
                spoiledMarket += rot;
                ts.FoodStock = Mathf.Max(0, ts.FoodStock - rot);
            }
            int spoiledHome = 0, homesOver = 0;
            if (folk != null)
            {
                foreach (NpcProfile p in folk)
                {
                    if (p == null || p.Occupation == "child")
                        continue;
                    LifeState l = NpcSimStore.Life(p);
                    if (l.Food > HomeCap)
                    {
                        spoiledHome += l.Food - HomeCap;
                        l.Food = HomeCap;
                        homesOver++;
                    }
                    else if (l.Food >= HomeCap - 1 && rng != null && rng.Next(5) == 0)
                    {
                        l.Food--;
                        spoiledHome++;
                    }
                }
            }
            if (spoiledMarket > 0 || spoiledHome > 0)
                NpcHandover.Dbg("H205", "spoilage", "{\"town\":" + NpcHandover.Q(ts.Town) + ",\"marketWas\":" + beforeMarket +
                    ",\"marketNow\":" + ts.FoodStock + ",\"cap\":" + cap + ",\"spoiledMarket\":" + spoiledMarket +
                    ",\"spoiledHome\":" + spoiledHome + ",\"homesOver\":" + homesOver + ",\"granary\":" + ts.Granary + "}");
        }

        public static int MarketCap(TownSim ts, int people)
        {
            int cap = MarketCapBase + MarketCapPer * Mathf.Max(0, people);
            // Reason: a finished granary (council works) raises market capacity even when empty.
            if (ts != null && (ts.Granary > 0 || NpcPublicWorks.Has(ts, NpcPublicWorks.Granary)))
                cap += GranaryBonus;
            // Reason: a finished town market gives more room for stalls' stock.
            if (ts != null && NpcPublicWorks.Has(ts, NpcPublicWorks.Market))
                cap += 30;
            return cap;
        }
    }
}
