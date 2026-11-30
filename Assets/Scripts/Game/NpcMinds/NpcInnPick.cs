// NPC Minds - F-inn-seller: homeless folk pay a trusted innkeeper for a bed, not the town purse alone.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    /// <summary>F-inn-seller: who receives inn-bed coin (heal + Homes.SleepWhere).</summary>
    public static class NpcInnPick
    {
        static int JobScore(NpcProfile x)
        {
            if (x == null) return 0;
            string job = x.Occupation ?? "";
            if (job == "innkeeper") return 3;
            if (job == "cook") return 2;
            if (job == "merchant") return 1;
            return 0;
        }

        /// <summary>Among living hosts, prefer innkeeper + BallotLean from the guest.</summary>
        public static NpcProfile Among(NpcProfile guest, List<NpcProfile> folk, System.Random rng)
        {
            if (guest == null || folk == null) return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile x = folk[i];
                if (x == null || x.Key == guest.Key || !SocietySim.CanAct(x))
                    continue;
                int job = JobScore(x);
                if (job <= 0)
                    continue;
                // Reason: F-inn-seller — purse dump ignored trust; warm innkeepers get the bed coin.
                int lean = NpcTiesRich.BallotLean(guest, x);
                int trust = NpcTiesRich.WillBuy(guest, x) ? 40 : 0;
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
