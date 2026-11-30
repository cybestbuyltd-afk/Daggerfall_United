// NPC Minds - F-contract-maker: Among stocked couriers by Reli*2+Ambition for FormDelivery.
using System.Collections.Generic;

namespace NpcMinds
{
    public static class NpcContractMakerPick
    {
        public static int Score(NpcProfile p)
        {
            if (p == null)
                return -9999;
            LifeState l = NpcSimStore.Life(p);
            int reli = l.Reliable > 0 ? l.Reliable : 50;
            return reli * 2 + l.Ambition + p.Skill / 2;
        }

        /// <summary>Best stocked courier for shop need; not shop staff; Reli&gt;=30; &gt;=2 goods.</summary>
        public static NpcProfile Among(List<NpcProfile> folk, NpcProfile shop, string prefer, out string kind)
        {
            kind = "";
            if (folk == null || shop == null)
                return null;
            NpcProfile best = null;
            int bestScore = -99999;
            string bestKind = "";
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == shop || p == null || !SocietySim.CanAct(p))
                    continue;
                if (NpcBusiness.Employed(p) && p.EmployerKey == shop.Key)
                    continue;
                LifeState l = NpcSimStore.Life(p);
                int reli = l.Reliable > 0 ? l.Reliable : 50;
                if (reli < 30 || p.Goods == null || p.Goods.Count < 2)
                    continue;
                // Reason: F-contract-maker — same stock gates as FormDelivery foreach, then score.
                string have = string.IsNullOrEmpty(prefer) ? NpcInventory.FirstKind(p) : prefer;
                if (NpcInventory.Count(p, have) < 2)
                    have = NpcInventory.FirstKind(p);
                if (NpcInventory.Count(p, have) < 2)
                    continue;
                int s = Score(p);
                if (s > bestScore)
                {
                    bestScore = s;
                    best = p;
                    bestKind = have;
                }
            }
            kind = bestKind;
            return best;
        }
    }
}
