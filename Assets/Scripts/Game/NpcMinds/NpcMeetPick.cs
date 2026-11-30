// NPC Minds - F-meet-pick: daily meets prefer warm TiesRich partners.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    /// <summary>F-meet-pick: who a person bumps into for Meet (heal + NpcBonds.Day).</summary>
    public static class NpcMeetPick
    {
        public static NpcProfile Partner(NpcProfile a, List<NpcProfile> live, System.Random rng)
        {
            if (a == null || live == null || live.Count < 2) return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < live.Count; i++)
            {
                NpcProfile x = live[i];
                if (x == null || x == a) continue;
                // Reason: F-meet-pick — warm bonds meet more often than strangers (noise keeps variety).
                int lean = NpcTiesRich.BallotLean(a, x) + NpcTiesRich.BallotLean(x, a);
                int noise = rng != null ? rng.Next(0, 20) : 0;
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
