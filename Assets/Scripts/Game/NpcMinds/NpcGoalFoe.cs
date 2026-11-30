// NPC Minds - F-goal-foe: revenge goals aim at the coldest labeled foe.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    /// <summary>F-goal-foe: who a rival-goal dreams of harming (heal + NpcLife).</summary>
    public static class NpcGoalFoe
    {
        static bool LabelsFoe(NpcProfile x, string name)
        {
            if (x == null || x.Relations == null || string.IsNullOrEmpty(name)) return false;
            for (int i = 0; i < x.Relations.Count; i++)
            {
                string r = x.Relations[i];
                if (string.IsNullOrEmpty(r)) continue;
                if (!r.StartsWith("enemy: ", System.StringComparison.OrdinalIgnoreCase) &&
                    !r.StartsWith("rival: ", System.StringComparison.OrdinalIgnoreCase))
                    continue;
                int colon = r.IndexOf(':');
                if (colon >= 0 && r.Substring(colon + 1).Trim().Equals(name, System.StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        static bool InTown(NpcProfile o, NpcProfile p)
        {
            return o != null && o != p && (o.Status == "home" || o.Status == "injured") && !o.Protected;
        }

        /// <summary>Coldest foe of p in town, else coldest neighbour who labels p a foe.</summary>
        public static NpcProfile Target(NpcProfile p, List<NpcProfile> folk, System.Random rng)
        {
            if (p == null || folk == null) return null;
            // Reason: F-goal-foe — RelationTo first enemy ignored colder labeled foes.
            NpcProfile own = NpcFoePick.Among(p, folk, rng);
            if (InTown(own, p))
                return own;
            NpcProfile best = null;
            int bestScore = int.MaxValue;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile x = folk[i];
                if (!InTown(x, p) || !LabelsFoe(x, p.Name))
                    continue;
                // Reason: F-goal-foe — one-way feud: they named p; coldest mutual lean is the live grudge.
                int lean = NpcTiesRich.BallotLean(x, p) + NpcTiesRich.BallotLean(p, x);
                int noise = rng != null ? rng.Next(0, 8) : 0;
                int s = lean + noise;
                if (s < bestScore)
                {
                    bestScore = s;
                    best = x;
                }
            }
            return best;
        }
    }
}
