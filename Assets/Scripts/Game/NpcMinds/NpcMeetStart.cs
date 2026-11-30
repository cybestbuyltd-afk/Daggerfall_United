// NPC Minds - F-meet-starter: Day meets start from folk with warm available partners.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    /// <summary>F-meet-starter: who initiates a Meet (heal + NpcBonds.Day).</summary>
    public static class NpcMeetStart
    {
        /// <summary>Prefer free folk whose best mutual lean to another free person is highest.</summary>
        public static NpcProfile Starter(List<NpcProfile> live, int day, System.Random rng)
        {
            if (live == null || live.Count < 2) return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < live.Count; i++)
            {
                NpcProfile a = live[i];
                if (a == null || !SocietySim.CanAct(a)) continue;
                LifeState la = NpcSimStore.Life(a);
                if (la == null || la.LastBondDay == day) continue;
                int warmest = -999;
                for (int j = 0; j < live.Count; j++)
                {
                    NpcProfile b = live[j];
                    if (b == null || b == a || !SocietySim.CanAct(b)) continue;
                    LifeState lb = NpcSimStore.Life(b);
                    if (lb == null || lb.LastBondDay == day) continue;
                    // Reason: F-meet-starter — people with a warm free partner seek meets.
                    int lean = NpcTiesRich.BallotLean(a, b) + NpcTiesRich.BallotLean(b, a);
                    if (lean > warmest) warmest = lean;
                }
                if (warmest == -999) continue;
                int noise = rng != null ? rng.Next(0, 15) : 0;
                int s = warmest + noise;
                if (s > bestScore)
                {
                    bestScore = s;
                    best = a;
                }
            }
            return best;
        }
    }
}
