// NPC Minds - F-feed-pick: hungry folk prefer warm TiesRich helpers.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    /// <summary>F-feed-pick: who feeds the hungry (heal + NpcBonds.Feed).</summary>
    public static class NpcFeedPick
    {
        public static NpcProfile Helper(NpcProfile hungry, List<NpcProfile> live, int day)
        {
            if (hungry == null || live == null) return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < live.Count; i++)
            {
                NpcProfile o = live[i];
                if (o == null || o == hungry) continue;
                LifeState lo = NpcSimStore.Life(o);
                if (lo.LastBondDay == day || (lo.Food < 2 && o.Gold < 30))
                    continue;
                // Reason: F-close-scan — all friend/sweet/foe rows, not RelationTo first.
                bool kin = NpcClose.Is(o, hungry);
                if (NpcClose.Foe(o, hungry)) continue;
                bool house = kin && hungry.HomeKey != 0 && o.HomeKey == hungry.HomeKey;
                bool kind = lo.Generosity >= 60 && lo.Empathy >= 50;
                if (!house && !kin && !kind) continue;
                // Reason: F-feed-pick — warmer bonds step in first; household kin get a tip.
                int lean = NpcTiesRich.BallotLean(o, hungry) + NpcTiesRich.BallotLean(hungry, o);
                if (house) lean += 40;
                else if (kin) lean += 20;
                if (lean > bestScore)
                {
                    bestScore = lean;
                    best = o;
                }
            }
            return best;
        }
    }
}
