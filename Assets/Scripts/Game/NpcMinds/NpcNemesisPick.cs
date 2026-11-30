// NPC Minds - F-nemesis-close: warmest close hunts the murderer, not RelationTo last overwrite.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    /// <summary>F-nemesis-close: who becomes the nemesis after a murder (heal + Avenger).</summary>
    public static class NpcNemesisPick
    {
        /// <summary>Among close able folk, prefer warmest BallotLean from the victim.</summary>
        public static NpcProfile Among(NpcProfile victim, List<NpcProfile> folk, System.Random rng)
        {
            if (victim == null || folk == null) return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile o = folk[i];
                if (o == null || o == victim || !SocietySim.CanAct(o) || o.Protected)
                    continue;
                if (NpcRomance.IsBonded(o))
                    continue;
                // Reason: F-nemesis-close — RelationTo first/last miss warmer later close rows.
                if (!NpcClose.Is(o, victim) && o.Name != victim.Spouse && victim.Name != o.Spouse)
                    continue;
                int lean = NpcTiesRich.BallotLean(victim, o) + NpcTiesRich.BallotLean(o, victim);
                int noise = rng != null ? rng.Next(0, 8) : 0;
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
