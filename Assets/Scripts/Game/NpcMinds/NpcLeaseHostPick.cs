// NPC Minds - F-lease-host: spare-roof landlords by Reli*2+Ambition, not list order.
using System.Collections.Generic;

namespace NpcMinds
{
    public static class NpcLeaseHostPick
    {
        public static int Score(NpcProfile p)
        {
            if (p == null)
                return -9999;
            LifeState l = NpcSimStore.Life(p);
            int reli = l.Reliable > 0 ? l.Reliable : 50;
            return reli * 2 + l.Ambition;
        }

        /// <summary>Homeowner at home with a key and no open lease of their own; highest Score. Same gates as the old fallback.</summary>
        public static NpcProfile Among(List<NpcProfile> folk, TownSim ts)
        {
            if (folk == null)
                return null;
            NpcProfile best = null;
            int bestScore = -99999;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || p.Status != "home" || p.HomeKey == 0 || NpcResidence.HasLease(ts, p.Key))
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
