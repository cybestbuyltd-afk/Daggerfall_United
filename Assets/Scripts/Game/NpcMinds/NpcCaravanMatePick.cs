// NPC Minds - F-caravan-mate: caravan seats prefer Ambition+goods, not foreach order.
using System.Collections.Generic;

namespace NpcMinds
{
    /// <summary>F-caravan-mate: which trusted traders fill MaxCaravan seats behind the lead.</summary>
    public static class NpcCaravanMatePick
    {
        /// <summary>Rank eligible mates by Ambition*2+goods (highest first).</summary>
        public static List<NpcProfile> Rank(NpcProfile lead, string town, List<NpcProfile> folk,
            System.Func<NpcProfile, bool> trader)
        {
            var ranked = new List<NpcProfile>();
            if (folk == null || trader == null)
                return ranked;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile o = folk[i];
                if (!Eligible(lead, town, o, trader))
                    continue;
                ranked.Add(o);
            }
            // Reason: F-caravan-mate — insertion sort by Score so C# 5 needs no LINQ OrderBy.
            for (int i = 1; i < ranked.Count; i++)
            {
                NpcProfile key = ranked[i];
                int keyScore = Score(key);
                int j = i - 1;
                while (j >= 0 && Score(ranked[j]) < keyScore)
                {
                    ranked[j + 1] = ranked[j];
                    j--;
                }
                ranked[j + 1] = key;
            }
            return ranked;
        }

        /// <summary>Ambition*2 + goods count (capped) so laden ambitious mates win seats.</summary>
        public static int Score(NpcProfile p)
        {
            if (p == null)
                return int.MinValue;
            int goods = p.Goods != null ? p.Goods.Count : 0;
            if (goods > 8)
                goods = 8;
            return NpcSimStore.Life(p).Ambition * 2 + goods;
        }

        /// <summary>Same gates KnowHow.Caravan used before append.</summary>
        public static bool Eligible(NpcProfile lead, string town, NpcProfile o,
            System.Func<NpcProfile, bool> trader)
        {
            if (o == null || o == lead || trader == null || !trader(o))
                return false;
            if (o.Goods == null || o.Goods.Count < 3 || !SocietySim.CanAct(o) || o.Protected)
                return false;
            if (o.Status != "home" || NpcRomance.IsBonded(o) || NpcPlan.Of(o.Key) != null)
                return false;
            if (o.Key != null && o.Key.Contains("|visitor|"))
                return false;
            LifeState lo = NpcSimStore.Life(o);
            if (lo.TripKind != null && lo.TripKind.Length > 0)
                return false;
            if (lo.AvoidTown == town)
                return false;
            float trust = NpcKnowHow.Trust(lo, "trade", town);
            if (trust < 0.4f)
                return false;
            if (!(NpcKnowHow.BadTimes(lo, "trade") > 0 || lo.Caution >= 55 || trust > 0.5f))
                return false;
            return true;
        }
    }
}
