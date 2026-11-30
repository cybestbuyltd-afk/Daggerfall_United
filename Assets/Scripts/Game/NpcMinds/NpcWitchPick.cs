// NPC Minds - F-witch-pick: witch accusation prefers cold TiesRich marks.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    /// <summary>F-witch-pick: among odd suspects, pick the coldest BallotLean (heal + Suspicion).</summary>
    public static class NpcWitchPick
    {
        public static NpcProfile AmongOdd(NpcProfile accuser, List<NpcProfile> odd, System.Random rng)
        {
            if (accuser == null || odd == null || odd.Count == 0) return null;
            NpcProfile best = null;
            int bestScore = int.MaxValue;
            for (int i = 0; i < odd.Count; i++)
            {
                NpcProfile x = odd[i];
                if (x == null) continue;
                // Reason: F-witch-pick — cold bonds are easier to blame than warm ones.
                int lean = NpcTiesRich.BallotLean(accuser, x);
                int noise = rng != null ? rng.Next(0, 6) : 0;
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
