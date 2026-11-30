// NPC Minds - F-pay-kin: treatment cost paid by warmest kin who can afford it.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    /// <summary>F-pay-kin: who covers a patient's bill (heal + NpcAilment.Pay).</summary>
    public static class NpcPayKin
    {
        /// <summary>Among kin with enough gold, prefer warmest BallotLean from the patient.</summary>
        public static NpcProfile Among(NpcProfile patient, List<NpcProfile> folk, int cost, System.Random rng)
        {
            if (patient == null || folk == null || cost <= 0) return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile k = folk[i];
                if (k == null || k == patient || !SocietySim.CanAct(k) || !NpcFamily.IsKin(patient, k) || k.Gold < cost)
                    continue;
                // Reason: F-pay-kin — first rich kin Find ignored warmth; closest kin pay first.
                int lean = NpcTiesRich.BallotLean(patient, k) + NpcTiesRich.BallotLean(k, patient);
                int noise = rng != null ? rng.Next(0, 8) : 0;
                int s = lean + noise;
                if (s > bestScore)
                {
                    bestScore = s;
                    best = k;
                }
            }
            return best;
        }
    }
}
