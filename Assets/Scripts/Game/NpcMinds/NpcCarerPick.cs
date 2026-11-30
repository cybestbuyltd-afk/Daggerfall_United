// NPC Minds - F-carer-pick: sick folk prefer warmest kin to tend them.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    /// <summary>F-carer-pick: who sits with the sick (heal + NpcAilment.TryCare).</summary>
    public static class NpcCarerPick
    {
        /// <summary>Among living kin, prefer warmest BallotLean from the patient.</summary>
        public static NpcProfile Among(NpcProfile patient, List<NpcProfile> folk, System.Random rng)
        {
            if (patient == null || folk == null) return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile k = folk[i];
                if (k == null || k == patient || !SocietySim.CanAct(k) || !NpcFamily.IsKin(patient, k))
                    continue;
                // Reason: F-carer-pick — first kin Find ignored warmth; closest kin tend first.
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
