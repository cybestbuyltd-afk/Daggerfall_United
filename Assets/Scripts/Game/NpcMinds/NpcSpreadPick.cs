// NPC Minds - F-spread-pick: rumour spreads prefer warm TiesRich listeners.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    /// <summary>F-spread-pick: who hears a belief retelling (heal + SpreadBeliefs).</summary>
    public static class NpcSpreadPick
    {
        public static NpcProfile Listener(NpcProfile teller, List<NpcProfile> folk, string accusedName, System.Random rng)
        {
            if (teller == null || folk == null) return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile x = folk[i];
                if (x == null || x == teller || x.Status != "home")
                    continue;
                if (!string.IsNullOrEmpty(accusedName) && x.Name == accusedName)
                    continue;
                // Reason: F-spread-pick — warm bonds hear the tale first, not a random ear.
                int lean = NpcTiesRich.BallotLean(teller, x);
                int noise = rng != null ? rng.Next(0, 8) : 0;
                int s = lean + noise;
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
