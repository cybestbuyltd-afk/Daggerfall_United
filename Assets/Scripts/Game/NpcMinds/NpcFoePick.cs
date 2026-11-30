// NPC Minds - F-foe-pick: street fights / murder prefer coldest enemy or rival.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    /// <summary>F-foe-pick: which labeled foe is confronted (heal + Drama + Mystery).</summary>
    public static class NpcFoePick
    {
        static bool IsFoeLabel(string r)
        {
            if (string.IsNullOrEmpty(r)) return false;
            return r.StartsWith("enemy: ", System.StringComparison.OrdinalIgnoreCase) ||
                   r.StartsWith("rival: ", System.StringComparison.OrdinalIgnoreCase);
        }

        static string LabelName(string r)
        {
            int colon = r.IndexOf(':');
            if (colon < 0) return null;
            return r.Substring(colon + 1).Trim();
        }

        /// <summary>Among living enemy/rival rows, prefer coldest BallotLean from a.</summary>
        public static NpcProfile Among(NpcProfile a, List<NpcProfile> folk, System.Random rng)
        {
            if (a == null || folk == null || a.Relations == null) return null;
            NpcProfile best = null;
            int bestScore = int.MaxValue;
            for (int i = 0; i < a.Relations.Count; i++)
            {
                string r = a.Relations[i];
                if (!IsFoeLabel(r)) continue;
                string name = LabelName(r);
                if (string.IsNullOrEmpty(name)) continue;
                NpcProfile b = null;
                for (int j = 0; j < folk.Count; j++)
                {
                    NpcProfile o = folk[j];
                    if (o == null || o == a || !SocietySim.CanAct(o) || o.Protected) continue;
                    if (o.Name != null && o.Name.Equals(name, System.StringComparison.OrdinalIgnoreCase))
                    {
                        b = o;
                        break;
                    }
                }
                if (b == null) continue;
                // Reason: F-foe-pick — RelationTo is first-enemy only; coldest grudge acts first.
                int lean = NpcTiesRich.BallotLean(a, b);
                int noise = rng != null ? rng.Next(0, 8) : 0;
                int s = lean + noise;
                if (s < bestScore)
                {
                    bestScore = s;
                    best = b;
                }
            }
            return best;
        }
    }
}
