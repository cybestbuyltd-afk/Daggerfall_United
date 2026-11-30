// NPC Minds - F-chain-grower: Among growers/procs/sellers by Ambition*2+Skill for supply chain.
using System.Collections.Generic;

namespace NpcMinds
{
    public static class NpcChainGrowerPick
    {
        public static int Score(NpcProfile p)
        {
            if (p == null)
                return -9999;
            LifeState l = NpcSimStore.Life(p);
            return l.Ambition * 2 + p.Skill;
        }

        public static bool IsGrower(NpcProfile p)
        {
            if (p == null) return false;
            string job = p.Occupation ?? "";
            return job == "farmer" || job == "fisher" || job == "hunter" || job == "herbalist";
        }

        public static bool IsProc(NpcProfile p)
        {
            if (p == null) return false;
            string job = p.Occupation ?? "";
            return job == "cook" || job == "alchemist" || job == "innkeeper";
        }

        public static bool IsSeller(NpcProfile p)
        {
            if (p == null) return false;
            string job = p.Occupation ?? "";
            return p.HasShop || job == "merchant";
        }

        static NpcProfile Best(List<NpcProfile> folk, bool grower, bool proc, bool seller)
        {
            if (folk == null)
                return null;
            NpcProfile best = null;
            int bestScore = -99999;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || !SocietySim.CanAct(p))
                    continue;
                if (grower && !IsGrower(p)) continue;
                if (proc && !IsProc(p)) continue;
                if (seller && !IsSeller(p)) continue;
                int s = Score(p);
                if (s > bestScore)
                {
                    bestScore = s;
                    best = p;
                }
            }
            return best;
        }

        public static NpcProfile AmongGrowers(List<NpcProfile> folk) { return Best(folk, true, false, false); }
        public static NpcProfile AmongProcs(List<NpcProfile> folk) { return Best(folk, false, true, false); }
        public static NpcProfile AmongSellers(List<NpcProfile> folk) { return Best(folk, false, false, true); }
    }
}
