// NPC Minds - F-watch-recruit: watch hire prefers Courage+Idle+civic lean, not IdleDays alone.
using System.Collections.Generic;

namespace NpcMinds
{
    /// <summary>F-watch-recruit: which idle adult the watch takes (heal + Security.FindRecruit).</summary>
    public static class NpcWatchRecruitPick
    {
        static bool Eligible(NpcProfile p, bool anyAdult)
        {
            if (p == null || p.Status != "home" || p.Occupation == "guard" || p.Occupation == "child")
                return false;
            if (p.HasShop || NpcBusiness.Employed(p))
                return false;
            if (NpcAilment.WorkFactor(p) < 1f)
                return false;
            if (!anyAdult)
            {
                LifeState l = NpcSimStore.Life(p);
                if (l.IdleDays < 2 && p.Occupation != "labourer" && p.Occupation != "adventurer")
                    return false;
            }
            return true;
        }

        /// <summary>Among eligible adults, prefer Courage + IdleDays + lean to a council face.</summary>
        public static NpcProfile Among(List<NpcProfile> folk, NpcProfile face, bool anyAdult)
        {
            if (folk == null)
                return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (!Eligible(p, anyAdult))
                    continue;
                LifeState l = NpcSimStore.Life(p);
                // Reason: F-watch-recruit — IdleDays-only Find ignored Courage and civic warmth.
                int score = l.Courage * 3 + l.IdleDays + p.Skill / 2;
                if (face != null && p.Key != face.Key)
                    score += NpcTiesRich.BallotLean(p, face);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = p;
                }
            }
            return best;
        }

        /// <summary>Score used by heal evidence (Courage*3 + Idle + Skill/2 + lean).</summary>
        public static int Score(NpcProfile p, NpcProfile face)
        {
            if (p == null)
                return int.MinValue;
            LifeState l = NpcSimStore.Life(p);
            int score = l.Courage * 3 + l.IdleDays + p.Skill / 2;
            if (face != null && p.Key != face.Key)
                score += NpcTiesRich.BallotLean(p, face);
            return score;
        }
    }
}
