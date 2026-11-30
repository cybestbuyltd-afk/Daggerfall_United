// NPC Minds - F-plan-rival: plan fallback antagonist is coldest rival, not RelationTo first.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    /// <summary>F-plan-rival: which labeled rival backs a plan choice (heal + Behind).</summary>
    public static class NpcRivalPick
    {
        /// <summary>Among living rival rows, prefer coldest BallotLean from a.</summary>
        public static NpcProfile Among(NpcProfile a, List<NpcProfile> folk, System.Random rng)
        {
            if (a == null || folk == null || a.Relations == null) return null;
            NpcProfile best = null;
            int bestScore = int.MaxValue;
            for (int i = 0; i < a.Relations.Count; i++)
            {
                string r = a.Relations[i];
                if (string.IsNullOrEmpty(r) || !r.StartsWith("rival: ", System.StringComparison.OrdinalIgnoreCase))
                    continue;
                int colon = r.IndexOf(':');
                if (colon < 0) continue;
                string name = r.Substring(colon + 1).Trim();
                if (string.IsNullOrEmpty(name)) continue;
                NpcProfile b = null;
                for (int j = 0; j < folk.Count; j++)
                {
                    NpcProfile o = folk[j];
                    if (o == null || o == a || !SocietySim.CanAct(o) || o.Protected)
                        continue;
                    if (o.Status == "dead" || o.Status == "exiled")
                        continue;
                    if (o.Name != null && o.Name.Equals(name, System.StringComparison.OrdinalIgnoreCase))
                    {
                        b = o;
                        break;
                    }
                }
                if (b == null) continue;
                // Reason: F-plan-rival — RelationTo first rival ignored colder later rival rows.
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
