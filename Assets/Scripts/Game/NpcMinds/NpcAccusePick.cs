// NPC Minds - F-accuse-pick: witch rumor starts from coldest TiesRich.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    /// <summary>F-accuse-pick: who starts a witch claim (heal + Suspicion).</summary>
    public static class NpcAccusePick
    {
        /// <summary>Prefer the folk whose coldest lean toward another is lowest.</summary>
        public static NpcProfile Accuser(List<NpcProfile> folk, System.Random rng)
        {
            if (folk == null || folk.Count == 0) return null;
            NpcProfile best = null;
            int bestScore = int.MaxValue;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || !SocietySim.CanAct(p) || p.Occupation == "child")
                    continue;
                int coldest = 99;
                for (int j = 0; j < folk.Count; j++)
                {
                    NpcProfile o = folk[j];
                    if (o == null || o == p || o.Status != "home")
                        continue;
                    // Reason: F-accuse-pick — spiteful cold bonds start witch claims.
                    int lean = NpcTiesRich.BallotLean(p, o);
                    if (lean < coldest)
                        coldest = lean;
                }
                int noise = rng != null ? rng.Next(0, 8) : 0;
                int s = coldest + noise;
                if (s < bestScore)
                {
                    bestScore = s;
                    best = p;
                }
            }
            return best;
        }
    }
}
