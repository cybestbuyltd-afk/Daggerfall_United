// NPC Minds - F-explore-teller: explore leads prefer knower Skill+Ambition, not first Find.
using System.Collections.Generic;

namespace NpcMinds
{
    /// <summary>F-explore-teller: who offers a town explore fact or rumour.</summary>
    public static class NpcExploreTellerPick
    {
        /// <summary>Among CanAct adults; place-knowers get a large tip so Find-first loses.</summary>
        public static NpcProfile Among(List<NpcProfile> folk, int projectId)
        {
            if (folk == null)
                return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || !SocietySim.CanAct(p) || p.Occupation == "child")
                    continue;
                // Reason: F-explore-teller — first CanAct/Knows Find ignored Skill and Ambition.
                int score = Score(p, projectId);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = p;
                }
            }
            return best;
        }

        /// <summary>Skill + Ambition; +100 when they already Know the place.</summary>
        public static int Score(NpcProfile p, int projectId)
        {
            if (p == null)
                return int.MinValue;
            int score = p.Skill + NpcSimStore.Life(p).Ambition;
            if (projectId > 0 && NpcCityKnow.Knows(p, projectId))
                score += 100;
            return score;
        }
    }
}
