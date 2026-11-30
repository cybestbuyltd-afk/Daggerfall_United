// NPC Minds - F-rent-landlord: shared-roof rent prefers the warmer richer roommate, not the first.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    /// <summary>F-rent-landlord: who receives room share (heal + Budget.PayRent).</summary>
    public static class NpcLandlordPick
    {
        /// <summary>Among richer same-home co-residents, prefer warmest BallotLean from the tenant.</summary>
        public static NpcProfile Among(NpcProfile tenant, List<NpcProfile> folk, System.Random rng)
        {
            if (tenant == null || folk == null || tenant.HomeKey == 0)
                return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile o = folk[i];
                if (o == null || o == tenant || o.HomeKey != tenant.HomeKey || !SocietySim.CanAct(o))
                    continue;
                if (o.Gold < tenant.Gold)
                    continue;
                // Reason: F-rent-landlord — first richer Find ignored warmth; warm roommates collect first.
                int lean = NpcTiesRich.BallotLean(tenant, o) + NpcTiesRich.BallotLean(o, tenant);
                int noise = rng != null ? rng.Next(0, 5) : 0;
                int s = lean + noise;
                if (s > bestScore)
                {
                    bestScore = s;
                    best = o;
                }
            }
            return best;
        }

        /// <summary>F-newcomer-land: among roofed hosts, prefer warm BallotLean for a new lease.</summary>
        public static NpcProfile AmongHosts(NpcProfile tenant, List<NpcProfile> folk, System.Random rng)
        {
            if (tenant == null || folk == null)
                return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile o = folk[i];
                if (o == null || o == tenant || o.HomeKey == 0 || o.Status != "home" || !SocietySim.CanAct(o))
                    continue;
                // Reason: F-newcomer-land — first HomeKey Find ignored warmth; warm hosts take tenants.
                int lean = NpcTiesRich.BallotLean(tenant, o) + NpcTiesRich.BallotLean(o, tenant);
                int noise = rng != null ? rng.Next(0, 5) : 0;
                int s = lean + noise;
                if (s > bestScore)
                {
                    bestScore = s;
                    best = o;
                }
            }
            return best;
        }
    }
}
