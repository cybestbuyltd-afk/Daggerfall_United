// NPC Minds - F-magic-healer: temple healer prefers Skill (+priest tip), not list rewrite.
using System.Collections.Generic;

namespace NpcMinds
{
    /// <summary>F-magic-healer: which healer works temple care (heal + FindHealer).</summary>
    public static class NpcMagicHealerPick
    {
        /// <summary>Among home healers, prefer Skill; priests get a tip but skill still wins.</summary>
        public static NpcProfile Among(List<NpcProfile> folk)
        {
            if (folk == null)
                return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || p.Status != "home" || !NpcRemedy.IsHealer(p))
                    continue;
                // Reason: F-magic-healer — priest-last rewrite ignored Skill among healers.
                int score = p.Skill;
                if (p.Occupation == "priest")
                    score += 15;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = p;
                }
            }
            return best;
        }

        /// <summary>Score used by heal evidence (Skill + priest tip).</summary>
        public static int Score(NpcProfile p)
        {
            if (p == null)
                return int.MinValue;
            int score = p.Skill;
            if (p.Occupation == "priest")
                score += 15;
            return score;
        }
    }
}
