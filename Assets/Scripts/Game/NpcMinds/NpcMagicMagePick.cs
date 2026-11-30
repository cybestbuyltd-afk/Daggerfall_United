// NPC Minds - F-magic-mage: enchant/gate mage prefers Skill, not first IsMage Find.
using System.Collections.Generic;

namespace NpcMinds
{
    /// <summary>F-magic-mage: which mage/scholar works magic services (heal + FindMage).</summary>
    public static class NpcMagicMagePick
    {
        /// <summary>Among home mages (then scholars), prefer highest Skill.</summary>
        public static NpcProfile Among(List<NpcProfile> folk)
        {
            if (folk == null)
                return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            bool anyMage = false;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p != null && p.Status == "home" && NpcMagicService.IsMage(p))
                {
                    anyMage = true;
                    break;
                }
            }
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || p.Status != "home")
                    continue;
                // Reason: F-magic-mage — when any true mage exists, skip scholar stand-ins.
                if (anyMage)
                {
                    if (!NpcMagicService.IsMage(p))
                        continue;
                }
                else if (p.Occupation != "scholar" && !NpcMagicService.IsMage(p))
                    continue;
                // Reason: F-magic-mage — first Find ignored Skill.
                int score = p.Skill;
                if (NpcMagicService.IsMage(p))
                    score += 20;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = p;
                }
            }
            return best;
        }

        /// <summary>Score used by heal evidence (Skill + mage bonus).</summary>
        public static int Score(NpcProfile p)
        {
            if (p == null)
                return int.MinValue;
            int score = p.Skill;
            if (NpcMagicService.IsMage(p))
                score += 20;
            return score;
        }
    }
}
