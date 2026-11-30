// NPC Minds - F-tool-seller: tool mend coin prefers a trusted smith, not an abstract sink.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    /// <summary>F-tool-seller: who receives tool-mend coin (heal + Budget.MendTools).</summary>
    public static class NpcSmithPick
    {
        static int JobScore(NpcProfile x)
        {
            if (x == null) return 0;
            string job = x.Occupation ?? "";
            if (job == "smith" || job == "armourer") return 3;
            if (job == "carpenter" || job == "builder") return 2;
            if (job == "labourer" || job == "miner") return 1;
            return 0;
        }

        static int BuildScore(NpcProfile x)
        {
            if (x == null) return 0;
            string job = x.Occupation ?? "";
            if (job == "carpenter" || job == "builder") return 3;
            if (job == "labourer" || job == "miner") return 2;
            if (job == "smith" || job == "armourer") return 1;
            return 0;
        }

        /// <summary>Among living craftsfolk, prefer smith + BallotLean from the owner.</summary>
        public static NpcProfile Among(NpcProfile owner, List<NpcProfile> folk, System.Random rng)
        {
            return Pick(owner, folk, rng, false);
        }

        /// <summary>F-stall-seller: prefer carpenter/builder for stall setup.</summary>
        public static NpcProfile AmongBuilders(NpcProfile owner, List<NpcProfile> folk, System.Random rng)
        {
            return Pick(owner, folk, rng, true);
        }

        static NpcProfile Pick(NpcProfile owner, List<NpcProfile> folk, System.Random rng, bool builders)
        {
            if (owner == null || folk == null) return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile x = folk[i];
                if (x == null || x.Key == owner.Key || !SocietySim.CanAct(x))
                    continue;
                int job = builders ? BuildScore(x) : JobScore(x);
                if (job <= 0)
                    continue;
                // Reason: F-tool-seller / F-stall-seller — abstract sinks ignored trust; warm hands get coin.
                int lean = NpcTiesRich.BallotLean(owner, x);
                int trust = NpcTiesRich.WillBuy(owner, x) ? 40 : 0;
                int noise = rng != null ? rng.Next(0, 5) : 0;
                int tie = (x.Key.GetHashCode() & 0x7fffffff) % 100;
                int s = job * 1000 + trust + lean * 2 + noise + tie / 50;
                if (s > bestScore)
                {
                    bestScore = s;
                    best = x;
                }
            }
            return best;
        }
    }
}
