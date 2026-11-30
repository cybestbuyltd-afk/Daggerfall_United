// NPC Minds - F-contract-rent: Among landlords and tenants by Reli*2+Ambition.
using System.Collections.Generic;

namespace NpcMinds
{
    public static class NpcContractRentPick
    {
        public static int Score(NpcProfile p)
        {
            if (p == null)
                return -9999;
            LifeState l = NpcSimStore.Life(p);
            int reli = l.Reliable > 0 ? l.Reliable : 50;
            return reli * 2 + l.Ambition;
        }

        /// <summary>Homeowner who can act, Reli&gt;=40 and gold&gt;=10; highest Score. Same gates as the old landlord loop.</summary>
        public static NpcProfile AmongLandlords(List<NpcProfile> folk)
        {
            if (folk == null)
                return null;
            NpcProfile best = null;
            int bestScore = -99999;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || !SocietySim.CanAct(p) || p.HomeKey == 0 || p.Gold < 10)
                    continue;
                LifeState l = NpcSimStore.Life(p);
                int reli = l.Reliable > 0 ? l.Reliable : 50;
                if (reli < 40)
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

        /// <summary>Someone else who can pay, Reli&gt;=25, sharing the roof or living at an inn or homeless; highest Score.</summary>
        public static NpcProfile AmongTenants(List<NpcProfile> folk, NpcProfile landlord)
        {
            if (folk == null || landlord == null)
                return null;
            NpcProfile best = null;
            int bestScore = -99999;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || p == landlord || !SocietySim.CanAct(p) || p.Gold < 8)
                    continue;
                LifeState l = NpcSimStore.Life(p);
                int reli = l.Reliable > 0 ? l.Reliable : 50;
                if (reli < 25)
                    continue;
                // Reason: F-contract-rent — same roof, inn, or homeless, matching the old tenant gates.
                if (p.HomeKey != landlord.HomeKey && l.Home != "inn" && l.Home != "homeless")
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
