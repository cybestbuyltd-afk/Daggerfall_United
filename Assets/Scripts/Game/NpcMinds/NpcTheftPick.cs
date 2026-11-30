// NPC Minds - F-theft-pick: thieves prefer cold TiesRich victims.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    /// <summary>F-theft-pick: pick who to steal from by BallotLean (heal + SocietyDrama.Theft).</summary>
    public static class NpcTheftPick
    {
        /// <summary>Lower BallotLean = colder bond = likelier mark. Small rng noise avoids ties.</summary>
        public static int Score(NpcProfile thief, NpcProfile victim, System.Random rng)
        {
            if (thief == null || victim == null) return 9999;
            int lean = NpcTiesRich.BallotLean(thief, victim);
            int noise = rng != null ? rng.Next(0, 8) : 0;
            return lean + noise;
        }

        public static NpcProfile Victim(NpcProfile thief, List<NpcProfile> folk, System.Random rng)
        {
            if (thief == null || folk == null) return null;
            NpcProfile best = null;
            int bestScore = int.MaxValue;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile x = folk[i];
                if (x == null || x == thief || x.Status == "dead" || x.Gold < 20)
                    continue;
                // Reason: F-theft-pick — friends and kin are hard to steal from; strangers/enemies easier.
                int s = Score(thief, x, rng);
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
