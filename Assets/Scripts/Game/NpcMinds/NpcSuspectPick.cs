// NPC Minds - F-suspect-pick: mystery decoys prefer cold TiesRich from the victim.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    /// <summary>F-suspect-pick: who looks guilty beside the culprit (heal + NpcMystery).</summary>
    public static class NpcSuspectPick
    {
        /// <summary>Among pool, prefer coldest BallotLean from the victim.</summary>
        public static NpcProfile Decoy(NpcProfile victim, List<NpcProfile> pool, System.Random rng)
        {
            if (victim == null || pool == null || pool.Count == 0) return null;
            NpcProfile best = null;
            int bestScore = int.MaxValue;
            for (int i = 0; i < pool.Count; i++)
            {
                NpcProfile x = pool[i];
                if (x == null) continue;
                // Reason: F-suspect-pick — people the victim already distrusts look guiltier.
                int lean = NpcTiesRich.BallotLean(victim, x);
                int noise = rng != null ? rng.Next(0, 8) : 0;
                int s = lean + noise;
                if (s < bestScore)
                {
                    bestScore = s;
                    best = x;
                }
            }
            return best;
        }
    }
}
