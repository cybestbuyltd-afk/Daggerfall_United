// NPC Minds - F-guard-pick: warmest friend stands up to a bully.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    /// <summary>F-guard-pick: who defends a shake-down victim (heal + Bully).</summary>
    public static class NpcGuardPick
    {
        /// <summary>Among brave free Close folk, prefer warmest BallotLean to the victim.</summary>
        public static NpcProfile Defender(NpcProfile bully, NpcProfile victim, List<NpcProfile> live, int day, System.Random rng)
        {
            if (bully == null || victim == null || live == null) return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < live.Count; i++)
            {
                NpcProfile o = live[i];
                // Reason: F-close-scan — shared NpcClose scans all friend/sweet rows.
                if (o == null || o == bully || o == victim || !NpcClose.Is(o, victim))
                    continue;
                LifeState lo = NpcSimStore.Life(o);
                if (lo == null || lo.Courage < 55 || lo.LastBondDay == day)
                    continue;
                // Reason: F-guard-pick — the warmest bond risks themselves first.
                int lean = NpcTiesRich.BallotLean(o, victim) + NpcTiesRich.BallotLean(victim, o);
                int noise = rng != null ? rng.Next(0, 10) : 0;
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
