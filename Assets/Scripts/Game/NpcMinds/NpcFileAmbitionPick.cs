// NPC Minds - F-file-ambition: council filings prefer Ambition, not folk list order.
using System.Collections.Generic;

namespace NpcMinds
{
    /// <summary>F-file-ambition: which eligible adults file first into Candidates.</summary>
    public static class NpcFileAmbitionPick
    {
        /// <summary>Eligible filers ranked by Ambition*2+Skill (highest first).</summary>
        public static List<NpcProfile> Rank(List<NpcProfile> folk, TownSim ts)
        {
            var list = new List<NpcProfile>();
            if (folk == null || ts == null)
                return list;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (!Eligible(p, ts))
                    continue;
                list.Add(p);
            }
            // Reason: F-file-ambition — insertion sort so C# 5 needs no LINQ; Ambition beats list order.
            for (int i = 1; i < list.Count; i++)
            {
                NpcProfile key = list[i];
                int keyScore = Score(key);
                int j = i - 1;
                while (j >= 0 && Score(list[j]) < keyScore)
                {
                    list[j + 1] = list[j];
                    j--;
                }
                list[j + 1] = key;
            }
            return list;
        }

        /// <summary>Ambition*2 + Skill so hungry skilled townsfolk head the slate.</summary>
        public static int Score(NpcProfile p)
        {
            if (p == null)
                return int.MinValue;
            return NpcSimStore.Life(p).Ambition * 2 + p.Skill;
        }

        /// <summary>Same gates MaybeNpcFile used before File.</summary>
        public static bool Eligible(NpcProfile p, TownSim ts)
        {
            if (p == null || ts == null || !NpcCandidacy.Eligible(p, ts))
                return false;
            if (NpcPlayerCouncil.IsPlayerKey(p.Key))
                return false;
            if (ts.Council != null && ts.Council.Contains(p.Key))
                return false;
            if (NpcCandidacy.HasFiled(ts, p.Key))
                return false;
            LifeState l = NpcSimStore.Life(p);
            return l != null && l.Ambition >= 55;
        }
    }
}
