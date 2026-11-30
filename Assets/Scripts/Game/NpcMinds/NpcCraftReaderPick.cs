// NPC Minds - F-craft-reader: craft-book study prefers Curiosity+Skill, not first guild Find.
using System.Collections.Generic;

namespace NpcMinds
{
    /// <summary>F-craft-reader: which guild member studies a craft book (heal + HealReadTowns).</summary>
    public static class NpcCraftReaderPick
    {
        /// <summary>Among home guild members free of guild-need, prefer Curiosity + Skill.</summary>
        public static NpcProfile Among(List<NpcProfile> folk)
        {
            if (folk == null)
                return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || !NpcGuildLife.IsMember(p) || !SocietySim.CanAct(p) || p.Status != "home")
                    continue;
                if (NpcNeeds.Has(p) && (p.NeedText ?? "").StartsWith("My guild"))
                    continue;
                // Reason: F-craft-reader — first guild Find ignored Curiosity and Skill.
                int score = NpcSimStore.Life(p).Curiosity * 2 + p.Skill;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = p;
                }
            }
            return best;
        }

        /// <summary>Score used by heal evidence (Curiosity*2 + Skill).</summary>
        public static int Score(NpcProfile p)
        {
            if (p == null)
                return int.MinValue;
            return NpcSimStore.Life(p).Curiosity * 2 + p.Skill;
        }
    }
}
