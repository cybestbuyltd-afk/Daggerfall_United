// NPC Minds - F-trade-guard: road escort prefers Skill+trust, not Skill alone.
using System.Collections.Generic;

namespace NpcMinds
{
    /// <summary>F-trade-guard: which guard/adventurer walks with the wares (heal + HireGuard).</summary>
    public static class NpcTradeGuardPick
    {
        const int MinSkill = 35;

        /// <summary>Among free guards/adventurers/hunters, prefer Skill + BallotLean to the trader.</summary>
        public static NpcProfile Among(NpcProfile trader, List<NpcProfile> folk)
        {
            if (trader == null || folk == null)
                return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile o = folk[i];
                if (o == null || o == trader || !SocietySim.CanAct(o) || o.Protected ||
                    o.Status != "home" || NpcPlan.Of(o.Key) != null || o.Key.Contains("|visitor|"))
                    continue;
                string job = o.Occupation ?? "";
                if ((job != "guard" && job != "adventurer" && job != "hunter") || o.Skill < MinSkill)
                    continue;
                LifeState lo = NpcSimStore.Life(o);
                if (lo.TripKind != null && lo.TripKind.Length > 0)
                    continue;
                // Reason: F-trade-guard — Skill-only HireGuard ignored trust to the trader.
                int score = o.Skill * 2 + NpcTiesRich.BallotLean(trader, o);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = o;
                }
            }
            return best;
        }

        /// <summary>Score used by heal evidence (Skill*2 + lean).</summary>
        public static int Score(NpcProfile trader, NpcProfile guard)
        {
            if (trader == null || guard == null)
                return int.MinValue;
            return guard.Skill * 2 + NpcTiesRich.BallotLean(trader, guard);
        }
    }
}
