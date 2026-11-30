// NPC Minds - F-brawl-odds: fists only when TiesRich is still cold.
using UnityEngine;

namespace NpcMinds
{
    /// <summary>F-brawl-odds: whether foes come to blows (heal + Meet).</summary>
    public static class NpcBrawlOdds
    {
        /// <summary>True when mutual lean is cold enough for a street fight.</summary>
        public static bool Would(NpcProfile a, NpcProfile b)
        {
            if (a == null || b == null) return false;
            // Reason: F-brawl-odds — rival labels with warm lean cool to words, not fists.
            int lean = NpcTiesRich.BallotLean(a, b) + NpcTiesRich.BallotLean(b, a);
            return lean < 25;
        }
    }
}
