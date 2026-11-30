// NPC Minds - F-contract-escort: Among guards and travelers by Reli*2+Ambition.
using System.Collections.Generic;

namespace NpcMinds
{
    public static class NpcContractEscortPick
    {
        public static int Score(NpcProfile p)
        {
            if (p == null)
                return -9999;
            LifeState l = NpcSimStore.Life(p);
            int reli = l.Reliable > 0 ? l.Reliable : 50;
            return reli * 2 + l.Ambition;
        }

        /// <summary>Acting guard with Reli&gt;=40; highest Score. Same gates as the old escort guard loop.</summary>
        public static NpcProfile AmongGuards(List<NpcProfile> folk)
        {
            if (folk == null)
                return null;
            NpcProfile best = null;
            int bestScore = -99999;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || !SocietySim.CanAct(p) || p.Occupation != "guard")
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

        /// <summary>Someone else who can pay, Reli&gt;=30, and is a merchant, adventurer, or employed; highest Score.</summary>
        public static NpcProfile AmongTravelers(List<NpcProfile> folk, NpcProfile guard)
        {
            if (folk == null || guard == null)
                return null;
            NpcProfile best = null;
            int bestScore = -99999;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || p == guard || !SocietySim.CanAct(p) || p.Gold < 15)
                    continue;
                LifeState l = NpcSimStore.Life(p);
                int reli = l.Reliable > 0 ? l.Reliable : 50;
                if (reli < 30)
                    continue;
                // Reason: F-contract-escort — merchant, adventurer, or a hired hand, matching the old traveler gates.
                if (p.Occupation != "merchant" && p.Occupation != "adventurer" && !NpcBusiness.Employed(p))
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
