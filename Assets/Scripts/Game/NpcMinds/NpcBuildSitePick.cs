// NPC Minds - F-build-site: free hands prefer nearly-done funded works, not first Find.
using System.Collections.Generic;

namespace NpcMinds
{
    /// <summary>F-build-site: which building project a free hand joins when several are open.</summary>
    public static class NpcBuildSitePick
    {
        /// <summary>Open funded builds ranked by Progress*2+Funds tip (highest first).</summary>
        public static Project Among(TownSim ts, NpcProfile p)
        {
            List<Project> ranked = Rank(ts, p);
            return ranked.Count > 0 ? ranked[0] : null;
        }

        public static List<Project> Rank(TownSim ts, NpcProfile p)
        {
            var list = new List<Project>();
            if (ts == null || ts.Projects == null)
                return list;
            for (int i = 0; i < ts.Projects.Count; i++)
            {
                Project pr = ts.Projects[i];
                if (!Eligible(pr, p))
                    continue;
                list.Add(pr);
            }
            // Reason: F-build-site — insertion sort so C# 5 needs no LINQ; near-done beats list order.
            for (int i = 1; i < list.Count; i++)
            {
                Project key = list[i];
                int keyScore = Score(key, p);
                int j = i - 1;
                while (j >= 0 && Score(list[j], p) < keyScore)
                {
                    list[j + 1] = list[j];
                    j--;
                }
                list[j + 1] = key;
            }
            return list;
        }

        /// <summary>Progress*2 + already-on-site tip + Funds tip so stalled roofs finish first.</summary>
        public static int Score(Project pr, NpcProfile p)
        {
            if (pr == null)
                return int.MinValue;
            int score = pr.Progress * 2;
            if (pr.Funds > 0)
                score += 20;
            if (p != null && pr.Workers != null && pr.Workers.Contains(p.Key))
                score += 50;
            if (pr.Progress >= 50)
                score += 15;
            return score;
        }

        public static bool Eligible(Project pr, NpcProfile p)
        {
            if (pr == null || pr.Status != "building")
                return false;
            // Reason: match Property.Work fallbacks — funded, or half-built needing hands.
            if (pr.Funds > 0)
                return true;
            if (pr.Progress >= 50)
                return true;
            if (p != null && pr.Workers != null && pr.Workers.Contains(p.Key))
                return true;
            return false;
        }
    }
}
