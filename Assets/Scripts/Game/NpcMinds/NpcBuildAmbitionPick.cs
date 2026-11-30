// NPC Minds - F-build-ambition: permit asks prefer Ambition+Xp, not folk list order.
using System.Collections.Generic;

namespace NpcMinds
{
    /// <summary>F-build-ambition: which settled adult gets the one Ambitions permit roll.</summary>
    public static class NpcBuildAmbitionPick
    {
        /// <summary>Eligible builders ranked by Ambition*2+Xp+WorkDays (highest first).</summary>
        public static List<NpcProfile> Rank(List<NpcProfile> folk, TownSim ts)
        {
            var list = new List<NpcProfile>();
            if (folk == null)
                return list;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (!Eligible(p, ts))
                    continue;
                list.Add(p);
            }
            // Reason: F-build-ambition — insertion sort so C# 5 needs no LINQ; Ambition beats list order.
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

        /// <summary>Ambition*2 + Xp + WorkDays so hungry skilled settlers ask first.</summary>
        public static int Score(NpcProfile p)
        {
            if (p == null)
                return int.MinValue;
            LifeState l = NpcSimStore.Life(p);
            return l.Ambition * 2 + l.Xp + l.WorkDays;
        }

        public static bool Eligible(NpcProfile p, TownSim ts)
        {
            if (p == null || ts == null || !SocietySim.CanAct(p) || p.Protected || NpcRomance.IsBonded(p))
                return false;
            if (ts.Projects != null && ts.Projects.Exists(x => x != null && x.OwnerKey == p.Key && x.Status != "refused"))
                return false;
            LifeState l = NpcSimStore.Life(p);
            return l.Ambition >= 60 && l.Xp >= 10 && l.WorkDays >= 3;
        }
    }
}
