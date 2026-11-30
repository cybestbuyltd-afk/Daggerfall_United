// NPC Minds - F-fire-helper: blaze helpers prefer Courage+Loyalty+Empathy, not foreach order.
using System.Collections.Generic;

namespace NpcMinds
{
    /// <summary>F-fire-helper: which residents rush the flames first.</summary>
    public static class NpcFireHelperPick
    {
        /// <summary>Rank free adults by Courage/Loyalty/Empathy (+Close tip); highest first.</summary>
        public static List<NpcProfile> Rank(List<NpcProfile> folk, Crisis c)
        {
            var ranked = new List<NpcProfile>();
            if (folk == null)
                return ranked;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || !SocietySim.CanAct(p))
                    continue;
                if (c != null && p.Key == c.VictimKey)
                    continue;
                ranked.Add(p);
            }
            // Reason: F-fire-helper — insertion sort so C# 5 needs no LINQ; Courage/Loyalty beat list order.
            for (int i = 1; i < ranked.Count; i++)
            {
                NpcProfile key = ranked[i];
                int keyScore = Score(key, c);
                int j = i - 1;
                while (j >= 0 && Score(ranked[j], c) < keyScore)
                {
                    ranked[j + 1] = ranked[j];
                    j--;
                }
                ranked[j + 1] = key;
            }
            return ranked;
        }

        /// <summary>Courage/4 + Loyalty/5 + Empathy/6 + Close tip (matches Day chance weights).</summary>
        public static int Score(NpcProfile p, Crisis c)
        {
            if (p == null)
                return int.MinValue;
            LifeState l = NpcSimStore.Life(p);
            int score = l.Courage / 4 + l.Loyalty / 5 + l.Empathy / 6;
            if (c != null && !string.IsNullOrEmpty(c.Victim) && NpcFire.Close(p, c.Victim))
                score += 25;
            return score;
        }
    }
}
