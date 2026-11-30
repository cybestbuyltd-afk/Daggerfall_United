// NPC Minds - F-contagion-victim: spread prefers kin/place + low Caution, not list order.
using System.Collections.Generic;

namespace NpcMinds
{
    /// <summary>F-contagion-victim: who catches next (heal + Contagion.Day seed order).</summary>
    public static class NpcContagionPick
    {
        /// <summary>Score: kin and shared place raise risk; Caution lowers it.</summary>
        public static int Score(NpcProfile src, NpcProfile other)
        {
            if (src == null || other == null || other == src)
                return int.MinValue;
            if (!NpcContagion.CanCatch(other))
                return int.MinValue;
            LifeState ls = NpcSimStore.Life(src);
            string place = (ls.Place ?? "").Trim();
            string act = (ls.Activity ?? "").Trim();
            int score = 100 - NpcSimStore.Life(other).Caution;
            // Reason: F-contagion-victim — list-order Find ignored kin/place and Caution.
            if (NpcFamily.IsKin(src, other))
                score += 40;
            if (NpcContagion.SamePlacePublic(src, other, place, act))
                score += 25;
            return score;
        }

        /// <summary>Among catchable folk, prefer kin/place with lowest Caution.</summary>
        public static NpcProfile Among(NpcProfile src, List<NpcProfile> folk)
        {
            if (src == null || folk == null)
                return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile o = folk[i];
                if (o == null || o == src)
                    continue;
                int s = Score(src, o);
                if (s > bestScore)
                {
                    bestScore = s;
                    best = o;
                }
            }
            return best;
        }

        /// <summary>Eligible catchers sorted high-risk first (for Day seed cap).</summary>
        public static List<NpcProfile> Ranked(NpcProfile src, List<NpcProfile> folk)
        {
            var list = new List<NpcProfile>();
            if (src == null || folk == null)
                return list;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile o = folk[i];
                if (o != null && o != src && NpcContagion.CanCatch(o) && Score(src, o) > int.MinValue)
                    list.Add(o);
            }
            // Reason: seed cap of 4 must hit reckless kin before cautious strangers in list order.
            for (int a = 0; a < list.Count; a++)
            {
                for (int b = a + 1; b < list.Count; b++)
                {
                    if (Score(src, list[b]) > Score(src, list[a]))
                    {
                        NpcProfile tmp = list[a];
                        list[a] = list[b];
                        list[b] = tmp;
                    }
                }
            }
            return list;
        }
    }
}
