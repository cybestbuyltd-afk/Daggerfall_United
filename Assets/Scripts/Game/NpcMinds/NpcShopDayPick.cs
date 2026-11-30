// NPC Minds - F-shop-day: Rank shop owners by Ambition so Business.Day purse sales are not list-first.
using System.Collections.Generic;

namespace NpcMinds
{
    public static class NpcShopDayPick
    {
        public static int Score(NpcProfile p)
        {
            if (p == null || !p.HasShop)
                return -9999;
            LifeState l = NpcSimStore.Life(p);
            return l.Ambition * 2 + p.Skill;
        }

        /// <summary>Shopkeepers highest Ambition*2+Skill first (can act).</summary>
        public static List<NpcProfile> Rank(List<NpcProfile> folk)
        {
            var ranked = new List<NpcProfile>();
            if (folk == null)
                return ranked;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || !p.HasShop || !SocietySim.CanAct(p))
                    continue;
                ranked.Add(p);
            }
            ranked.Sort((a, b) => Score(b).CompareTo(Score(a)));
            return ranked;
        }
    }
}
