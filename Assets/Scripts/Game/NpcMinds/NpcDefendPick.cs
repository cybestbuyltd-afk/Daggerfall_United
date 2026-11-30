// NPC Minds - F-defend-close: offended folk call the warmest close brawler, not RelationTo first.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    /// <summary>F-defend-close: who steps in when talk turns hostile (heal + FindDefender).</summary>
    public static class NpcDefendPick
    {
        static bool CanBrawl(NpcProfile o)
        {
            return o != null && !o.Protected && SocietySim.CanAct(o) &&
                   o.Key != NpcWorldStore.World.CompanionKey;
        }

        /// <summary>Among close folk who can brawl, prefer warmest BallotLean from the offended.</summary>
        public static NpcProfile Among(NpcProfile p, List<NpcProfile> folk, System.Random rng)
        {
            if (p == null || folk == null) return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile o = folk[i];
                if (o == null || o.Key == p.Key || !CanBrawl(o))
                    continue;
                // Reason: F-defend-close — RelationTo first friend/family missed later close rows.
                if (!NpcClose.Is(p, o) && p.Spouse != o.Name && o.Spouse != p.Name)
                    continue;
                int lean = NpcTiesRich.BallotLean(p, o) + NpcTiesRich.BallotLean(o, p);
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

        /// <summary>Tough neighbour who dislikes the player when no close defender exists.</summary>
        public static NpcProfile ToughFallback(NpcProfile p, List<NpcProfile> folk)
        {
            if (p == null || folk == null) return null;
            NpcProfile best = null;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile o = folk[i];
                if (o == null || o.Key == p.Key || !CanBrawl(o))
                    continue;
                if (o.Disposition >= 20 || o.Skill < 30)
                    continue;
                if (best == null || o.Skill > best.Skill)
                    best = o;
            }
            return best;
        }
    }
}
