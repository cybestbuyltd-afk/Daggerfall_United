// NPC Minds - F-healer-seed: emergency herbalist prefers Empathy+Skill, not first Find.
using System.Collections.Generic;

namespace NpcMinds
{
    /// <summary>F-healer-seed: who takes up herbalism when the town has injured and no healer.</summary>
    public static class NpcHealerSeedPick
    {
        /// <summary>Among able non-guards, prefer Empathy + Skill.</summary>
        public static NpcProfile Among(List<NpcProfile> folk)
        {
            if (folk == null)
                return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || !SocietySim.CanAct(p) || p.Protected ||
                    p.Occupation == "guard" || p.Occupation == "child")
                    continue;
                // Reason: F-healer-seed — first Find ignored Empathy and Skill.
                int score = NpcSimStore.Life(p).Empathy * 2 + p.Skill;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = p;
                }
            }
            return best;
        }

        /// <summary>Score used by heal evidence (Empathy*2 + Skill).</summary>
        public static int Score(NpcProfile p)
        {
            if (p == null)
                return int.MinValue;
            return NpcSimStore.Life(p).Empathy * 2 + p.Skill;
        }
    }
}
