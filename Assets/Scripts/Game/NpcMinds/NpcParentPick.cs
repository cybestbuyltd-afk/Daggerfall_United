// NPC Minds - F-parent-pick: hungry children prefer the warmest parent at home, not the first family row.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    /// <summary>F-parent-pick: who feeds a child at home (heal + Household.Parent).</summary>
    public static class NpcParentPick
    {
        /// <summary>Among family-at-home adults, prefer warmest BallotLean from the child.</summary>
        public static NpcProfile Among(NpcProfile child, List<NpcProfile> folk, System.Random rng)
        {
            if (child == null || folk == null || child.Relations == null)
                return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile o = folk[i];
                if (o == null || o == child || o.Occupation == "child" || o.Status != "home")
                    continue;
                if (!child.Relations.Contains("family: " + o.Name))
                    continue;
                // Reason: F-parent-pick — first family Find ignored warmth; warm parents feed first.
                int lean = NpcTiesRich.BallotLean(child, o) + NpcTiesRich.BallotLean(o, child);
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
