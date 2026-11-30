// NPC Minds - F-bully-odds: shakedown skipped when TiesRich is warm.
using UnityEngine;

namespace NpcMinds
{
    /// <summary>F-bully-odds: whether a bully targets this person (heal + Meet).</summary>
    public static class NpcBullyOdds
    {
        /// <summary>True when mutual lean is cold enough to shake down.</summary>
        public static bool Would(NpcProfile bully, NpcProfile victim)
        {
            if (bully == null || victim == null) return false;
            // Reason: F-bully-odds — friends and kin are not easy marks; cold lean is.
            int lean = NpcTiesRich.BallotLean(bully, victim) + NpcTiesRich.BallotLean(victim, bully);
            return lean < 20;
        }
    }
}
