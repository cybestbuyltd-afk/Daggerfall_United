// NPC Minds - F-guild-drill: once-a-day drill prefers Ambition+Skill, not list-order rolls.
using System.Collections.Generic;

namespace NpcMinds
{
    /// <summary>F-guild-drill: which guild member drills today (heal + GuildTrain.Day).</summary>
    public static class NpcGuildDrillPick
    {
        /// <summary>Among home guild members free of guild-need, prefer Ambition + Skill.</summary>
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
                // Reason: F-guild-drill — list-order RNG ignored Ambition and Skill.
                int score = NpcSimStore.Life(p).Ambition * 2 + p.Skill;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = p;
                }
            }
            return best;
        }

        /// <summary>Score used by heal evidence (Ambition*2 + Skill).</summary>
        public static int Score(NpcProfile p)
        {
            if (p == null)
                return int.MinValue;
            return NpcSimStore.Life(p).Ambition * 2 + p.Skill;
        }
    }
}
