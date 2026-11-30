// NPC Minds - F-hall-clerk: hall reception prefers skilled warm clerk, not first Find.
using System.Collections.Generic;

namespace NpcMinds
{
    /// <summary>F-hall-clerk: who sits reception while the council sits (heal + SeatReception).</summary>
    public static class NpcHallClerkPick
    {
        static bool FitJob(NpcProfile p, Project h)
        {
            if (p == null)
                return false;
            string job = p.Occupation ?? "";
            if (job == "scribe" || job == "merchant" || job == "clerk")
                return true;
            return h != null && !string.IsNullOrEmpty(h.Name) && p.WorkName == h.Name;
        }

        static NpcProfile CouncilFace(TownSim ts, List<NpcProfile> folk)
        {
            if (ts == null || ts.Council == null || folk == null)
                return null;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile x = folk[i];
                if (x != null && ts.Council.Contains(x.Key) && SocietySim.CanAct(x))
                    return x;
            }
            return null;
        }

        /// <summary>Among non-council adults, prefer job-fit then Skill + lean to a council face.</summary>
        public static NpcProfile Among(List<NpcProfile> folk, TownSim ts, Project h)
        {
            if (folk == null || ts == null)
                return null;
            NpcProfile face = CouncilFace(ts, folk);
            NpcProfile best = null;
            int bestScore = int.MinValue;
            bool anyFit = false;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || !SocietySim.CanAct(p) || p.Occupation == "child")
                    continue;
                if (ts.Council != null && ts.Council.Contains(p.Key))
                    continue;
                if (FitJob(p, h))
                    anyFit = true;
            }
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || !SocietySim.CanAct(p) || p.Occupation == "child")
                    continue;
                if (ts.Council != null && ts.Council.Contains(p.Key))
                    continue;
                // Reason: F-hall-clerk — when any job-fit clerk exists, skip strangers to the desk.
                if (anyFit && !FitJob(p, h))
                    continue;
                // Reason: F-hall-clerk — first Find ignored Skill and civic warmth.
                int score = p.Skill * 2;
                if (FitJob(p, h))
                    score += 20;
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

        /// <summary>Score used by heal evidence (Skill*2 + fit + lean).</summary>
        public static int Score(NpcProfile p, NpcProfile face, Project h)
        {
            if (p == null)
                return int.MinValue;
            int score = p.Skill * 2;
            if (FitJob(p, h))
                score += 20;
            if (face != null && p.Key != face.Key)
                score += NpcTiesRich.BallotLean(p, face);
            return score;
        }
    }
}
