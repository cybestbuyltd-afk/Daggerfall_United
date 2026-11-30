// NPC Minds - F-contagion-source: severe illness seeds first, not mild list-order cases.
using System.Collections.Generic;

namespace NpcMinds
{
    /// <summary>F-contagion-source: which sick person spreads before the seed cap fills.</summary>
    public static class NpcContagionSourcePick
    {
        /// <summary>Ill folk ranked by illness severity (highest first).</summary>
        public static List<NpcProfile> Rank(List<NpcProfile> folk)
        {
            var list = new List<NpcProfile>();
            if (folk == null)
                return list;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p != null && NpcContagion.IsIll(p))
                    list.Add(p);
            }
            for (int a = 0; a < list.Count; a++)
            {
                for (int b = a + 1; b < list.Count; b++)
                {
                    if (Score(list[b]) > Score(list[a]))
                    {
                        NpcProfile tmp = list[a];
                        list[a] = list[b];
                        list[b] = tmp;
                    }
                }
            }
            return list;
        }

        /// <summary>Illness severity from Ailment row; untreated severe cases outrank mild.</summary>
        public static int Score(NpcProfile p)
        {
            if (p == null || !NpcContagion.IsIll(p))
                return int.MinValue;
            LifeState l = NpcSimStore.Life(p);
            string kind; int sev, until, treated, lasting; string carer;
            if (!NpcAilment.Parse(l.Ailment, out kind, out sev, out until, out carer, out treated, out lasting))
                return 0;
            int score = sev * 10;
            if (treated == 0)
                score += 5;
            return score;
        }
    }
}
