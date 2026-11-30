// NPC Minds - F-shop-guardian: child shops prefer warm kin, not first-foreach kin.
using System.Collections.Generic;

namespace NpcMinds
{
    /// <summary>F-shop-guardian: who runs the counter for a child shop owner.</summary>
    public static class NpcShopGuardianPick
    {
        /// <summary>Warmest kin by BallotLean; else warmest AdultTrade adult.</summary>
        public static NpcProfile Among(NpcProfile child, List<NpcProfile> folk)
        {
            if (child == null || folk == null)
                return null;
            NpcProfile kin = Best(child, folk, true);
            if (kin != null)
                return kin;
            return Best(child, folk, false);
        }

        static NpcProfile Best(NpcProfile child, List<NpcProfile> folk, bool kinOnly)
        {
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (!Eligible(child, p, kinOnly))
                    continue;
                int s = Score(child, p);
                if (s > bestScore)
                {
                    bestScore = s;
                    best = p;
                }
            }
            return best;
        }

        /// <summary>Mutual BallotLean so warm family wins the counter.</summary>
        public static int Score(NpcProfile child, NpcProfile p)
        {
            if (child == null || p == null)
                return int.MinValue;
            return NpcTiesRich.BallotLean(child, p) + NpcTiesRich.BallotLean(p, child);
        }

        public static bool Eligible(NpcProfile child, NpcProfile p, bool kinOnly)
        {
            if (child == null || p == null || p.Key == child.Key)
                return false;
            if (!SocietySim.CanAct(p) || p.Occupation == "child")
                return false;
            if (kinOnly)
                return NpcFamily.IsKin(p, child);
            return NpcSiteStaff.IsAdultTrade(p);
        }
    }
}
