// NPC Minds - F-contract-shop: Among shop employers by Reli*2+Ambition for FormDelivery.
using System.Collections.Generic;

namespace NpcMinds
{
    public static class NpcContractShopPick
    {
        public static int Score(NpcProfile p)
        {
            if (p == null || !p.HasShop)
                return -9999;
            LifeState l = NpcSimStore.Life(p);
            int reli = l.Reliable;
            return reli * 2 + l.Ambition + p.Skill / 2;
        }

        /// <summary>Shop with account>=20 and Reli>=35; highest Score first.</summary>
        public static NpcProfile Among(List<NpcProfile> folk)
        {
            if (folk == null)
                return null;
            NpcProfile best = null;
            int bestScore = -99999;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || !p.HasShop || !SocietySim.CanAct(p))
                    continue;
                if (p.ShopAccount < 20)
                    continue;
                LifeState l = NpcSimStore.Life(p);
                if (l.Reliable < 35)
                    continue;
                int s = Score(p);
                if (s > bestScore)
                {
                    bestScore = s;
                    best = p;
                }
            }
            return best;
        }
    }
}
