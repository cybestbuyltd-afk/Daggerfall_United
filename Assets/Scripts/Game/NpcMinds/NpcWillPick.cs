// NPC Minds - F-will-primary / F-will-rival: heir lead and feud partner by lean.
using System.Collections.Generic;

namespace NpcMinds
{
    public static class NpcWillPick
    {
        /// <summary>F-will-primary: among co-heirs, prefer warm lean to the dead + Age for succession lead.</summary>
        public static NpcProfile AmongHeirs(NpcProfile dead, List<NpcProfile> heirs)
        {
            if (dead == null || heirs == null || heirs.Count == 0)
                return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < heirs.Count; i++)
            {
                NpcProfile h = heirs[i];
                if (h == null)
                    continue;
                // Reason: F-will-primary — list order ignored who was closest and eldest.
                int score = NpcTiesRich.BallotLean(dead, h) + NpcTiesRich.BallotLean(h, dead) + h.Age;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = h;
                }
            }
            return best;
        }

        /// <summary>F-will-rival: among co-heirs, prefer coldest mutual lean to the primary for WillFeud.</summary>
        public static NpcProfile AmongRivals(NpcProfile primary, List<NpcProfile> heirs)
        {
            if (primary == null || heirs == null || heirs.Count == 0)
                return null;
            NpcProfile best = null;
            int bestScore = int.MaxValue;
            for (int i = 0; i < heirs.Count; i++)
            {
                NpcProfile h = heirs[i];
                if (h == null || h == primary)
                    continue;
                // Reason: F-will-rival — heirs[1] list order ignored who was coldest to the lead.
                int score = NpcTiesRich.BallotLean(primary, h) + NpcTiesRich.BallotLean(h, primary);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = h;
                }
            }
            return best;
        }
    }
}
