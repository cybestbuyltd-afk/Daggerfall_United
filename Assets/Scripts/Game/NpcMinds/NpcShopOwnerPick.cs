// NPC Minds - F-shop-owner: orphan shops go to ambitious skilled traders, not list-first.
using System.Collections.Generic;

namespace NpcMinds
{
    /// <summary>F-shop-owner: which adult claims a finished shop with no fitting owner.</summary>
    public static class NpcShopOwnerPick
    {
        /// <summary>Best fitting trader: no-shop first, then Ambition*2+Skill.</summary>
        public static NpcProfile Among(List<NpcProfile> folk, string want)
        {
            List<NpcProfile> free = Rank(folk, want, true);
            if (free.Count > 0)
                return free[0];
            List<NpcProfile> any = Rank(folk, want, false);
            return any.Count > 0 ? any[0] : null;
        }

        /// <summary>Fitting adult traders ranked by Ambition*2+Skill (highest first).</summary>
        public static List<NpcProfile> Rank(List<NpcProfile> folk, string want, bool noShopOnly)
        {
            var list = new List<NpcProfile>();
            if (folk == null)
                return list;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (!Eligible(p, want, noShopOnly))
                    continue;
                list.Add(p);
            }
            // Reason: F-shop-owner — insertion sort so C# 5 needs no LINQ; Ambition beats list order.
            for (int i = 1; i < list.Count; i++)
            {
                NpcProfile key = list[i];
                int keyScore = Score(key);
                int j = i - 1;
                while (j >= 0 && Score(list[j]) < keyScore)
                {
                    list[j + 1] = list[j];
                    j--;
                }
                list[j + 1] = key;
            }
            return list;
        }

        /// <summary>Ambition*2 + Skill so hungry skilled traders claim stalls first.</summary>
        public static int Score(NpcProfile p)
        {
            if (p == null)
                return int.MinValue;
            return NpcSimStore.Life(p).Ambition * 2 + p.Skill;
        }

        public static bool Eligible(NpcProfile p, string want, bool noShopOnly)
        {
            if (p == null || !NpcSiteStaff.FitsOrphanShop(p, want))
                return false;
            if (noShopOnly && p.HasShop)
                return false;
            return true;
        }
    }
}
