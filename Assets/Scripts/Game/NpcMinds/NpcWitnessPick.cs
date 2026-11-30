// NPC Minds - F-witness-pick: mystery clues prefer warm TiesRich to the victim.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    /// <summary>F-witness-pick: who saw the crime (heal + NpcMystery).</summary>
    public static class NpcWitnessPick
    {
        /// <summary>Order pool by BallotLean to victim (warm first); return up to take.</summary>
        public static List<NpcProfile> Caring(NpcProfile victim, List<NpcProfile> pool, int take, System.Random rng)
        {
            var outList = new List<NpcProfile>();
            if (victim == null || pool == null || take <= 0) return outList;
            var scored = new List<NpcProfile>();
            var scores = new List<int>();
            for (int i = 0; i < pool.Count; i++)
            {
                NpcProfile x = pool[i];
                if (x == null) continue;
                // Reason: F-witness-pick — people who care notice and talk.
                int lean = NpcTiesRich.BallotLean(x, victim) + NpcTiesRich.BallotLean(victim, x);
                int noise = rng != null ? rng.Next(0, 12) : 0;
                int s = lean + noise;
                int at = scored.Count;
                for (int j = 0; j < scores.Count; j++)
                {
                    if (s > scores[j]) { at = j; break; }
                }
                scored.Insert(at, x);
                scores.Insert(at, s);
            }
            for (int i = 0; i < take && i < scored.Count; i++)
                outList.Add(scored[i]);
            return outList;
        }
    }
}
