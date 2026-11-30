// NPC Minds - F-contract-purchase: Among stocked sellers and paying buyers by Reli*2+Ambition.
using System.Collections.Generic;

namespace NpcMinds
{
    public static class NpcContractPurchasePick
    {
        public static int Score(NpcProfile p)
        {
            if (p == null)
                return -9999;
            LifeState l = NpcSimStore.Life(p);
            int reli = l.Reliable > 0 ? l.Reliable : 50;
            return reli * 2 + l.Ambition + p.Skill / 2;
        }

        /// <summary>Stocked actor with Reli&gt;=35; highest Score. Same gates as the old FormPurchase seller loop.</summary>
        public static NpcProfile AmongSellers(List<NpcProfile> folk)
        {
            if (folk == null)
                return null;
            NpcProfile best = null;
            int bestScore = -99999;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || !SocietySim.CanAct(p) || p.Goods == null || p.Goods.Count < 2)
                    continue;
                LifeState l = NpcSimStore.Life(p);
                int reli = l.Reliable > 0 ? l.Reliable : 50;
                if (reli < 35)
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

        /// <summary>Someone other than the seller with gold and Reli&gt;=30; highest Reli*2+Ambition.</summary>
        public static NpcProfile AmongBuyers(List<NpcProfile> folk, NpcProfile seller)
        {
            if (folk == null || seller == null)
                return null;
            NpcProfile best = null;
            int bestScore = -99999;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || p == seller || !SocietySim.CanAct(p) || p.Gold < 12)
                    continue;
                LifeState l = NpcSimStore.Life(p);
                int reli = l.Reliable > 0 ? l.Reliable : 50;
                if (reli < 30)
                    continue;
                int s = reli * 2 + l.Ambition;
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
