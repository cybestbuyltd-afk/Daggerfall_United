// NPC Minds - F-market-seller: hungry buyers prefer a trusted merchant, not hash-stable job rank alone.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    /// <summary>F-market-seller: who receives meal coin (heal + MarketSeller).</summary>
    public static class NpcMarketPick
    {
        static int JobScore(NpcProfile x)
        {
            if (x == null) return 0;
            string job = x.Occupation ?? "";
            if (job == "merchant")
                return x.WorkKey != 0 || x.HasShop ? 3 : 2;
            if (job == "innkeeper" || job == "cook")
                return 1;
            return 0;
        }

        /// <summary>Among living sellers, prefer WillBuy + BallotLean from the buyer (job as base).</summary>
        public static NpcProfile Among(NpcProfile buyer, List<NpcProfile> folk, System.Random rng)
        {
            if (buyer == null || folk == null) return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile x = folk[i];
                if (x == null || x.Key == buyer.Key || !SocietySim.CanAct(x))
                    continue;
                int job = JobScore(x);
                if (job <= 0)
                    continue;
                // Reason: F-market-seller — hash-stable job rank ignored trust; warm merchants get the custom.
                int lean = NpcTiesRich.BallotLean(buyer, x);
                int trust = NpcTiesRich.WillBuy(buyer, x) ? 40 : 0;
                int noise = rng != null ? rng.Next(0, 5) : 0;
                int tie = (x.Key.GetHashCode() & 0x7fffffff) % 100;
                int s = job * 1000 + trust + lean * 2 + noise + tie / 50;
                if (s > bestScore)
                {
                    bestScore = s;
                    best = x;
                }
            }
            return best;
        }
    }
}
