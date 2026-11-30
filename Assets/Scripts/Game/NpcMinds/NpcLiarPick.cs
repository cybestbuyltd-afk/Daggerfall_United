// NPC Minds - F-liar-pick: mystery liar is warmest TiesRich to the culprit.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    /// <summary>F-liar-pick: who covers for the culprit (heal + NpcMystery).</summary>
    public static class NpcLiarPick
    {
        /// <summary>Prefer the witness with warmest lean to the culprit.</summary>
        public static NpcProfile Protector(NpcProfile culprit, List<NpcProfile> witnesses, System.Random rng)
        {
            if (culprit == null || witnesses == null || witnesses.Count == 0) return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < witnesses.Count; i++)
            {
                NpcProfile x = witnesses[i];
                if (x == null) continue;
                // Reason: F-liar-pick — loyalty (warm lean) covers for the culprit.
                int lean = NpcTiesRich.BallotLean(x, culprit) + NpcTiesRich.BallotLean(culprit, x);
                int noise = rng != null ? rng.Next(0, 10) : 0;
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
