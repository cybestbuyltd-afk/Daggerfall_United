// NPC Minds - F-party-pick: adventure companion by warm TiesRich.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    /// <summary>F-party-pick: who joins an outing (heal + Bonds.Companion).</summary>
    public static class NpcPartyPick
    {
        /// <summary>Among candidates, prefer warmest mutual BallotLean.</summary>
        public static NpcProfile Mate(NpcProfile lead, List<NpcProfile> cands, System.Random rng)
        {
            if (lead == null || cands == null || cands.Count == 0) return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < cands.Count; i++)
            {
                NpcProfile x = cands[i];
                if (x == null) continue;
                // Reason: F-party-pick — friends risk the road together.
                int lean = NpcTiesRich.BallotLean(lead, x) + NpcTiesRich.BallotLean(x, lead);
                int noise = rng != null ? rng.Next(0, 12) : 0;
                int s = lean + noise;
                if (s > bestScore)
                {
                    bestScore = s;
                    best = x;
                }
            }
            return best;
        }

        /// <summary>Join chance rises with mutual lean (base 35, +lean/2, cap 90).</summary>
        public static int Chance(NpcProfile lead, NpcProfile mate)
        {
            if (lead == null || mate == null) return 0;
            int lean = NpcTiesRich.BallotLean(lead, mate) + NpcTiesRich.BallotLean(mate, lead);
            int c = 35 + lean / 2;
            if (c < 20) c = 20;
            if (c > 90) c = 90;
            return c;
        }
    }
}
