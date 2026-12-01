// NPC Minds - F-healer-pick: sick folk prefer warmest TiesRich healer.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    /// <summary>F-healer-pick: who treats an ailment (heal + NpcAilment.TryTreat).</summary>
    public static class NpcHealerPick
    {
        /// <summary>Among living healers, prefer warmest BallotLean from the patient.</summary>
        public static NpcProfile Among(NpcProfile patient, List<NpcProfile> folk, System.Random rng)
        {
            if (patient == null || folk == null) return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile h = folk[i];
                if (h == null || h == patient || !SocietySim.CanAct(h) || !NpcRemedy.IsHealer(h))
                    continue;
                // Reason: F-healer-pick — first Find ignored trust; warm healers are sought first.
                int lean = NpcTiesRich.BallotLean(patient, h) + NpcTiesRich.BallotLean(h, patient);
                int noise = rng != null ? rng.Next(0, 8) : 0;
                // Reason: D21 - a practised healer is sought out; a master outweighs a little more liking, not a close bond.
                int s = lean + noise + NpcSkills.Level(h, "heal") / 5;
                if (s > bestScore)
                {
                    bestScore = s;
                    best = h;
                }
            }
            return best;
        }
    }
}
