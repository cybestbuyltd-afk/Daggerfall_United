// NPC Minds - F-site-keeper: public works prefer Ambition+Skill keepers, not job-list order.
using System.Collections.Generic;

namespace NpcMinds
{
    /// <summary>F-site-keeper: which fitting adult gets WorkKey on a finished public build.</summary>
    public static class NpcSiteKeeperPick
    {
        /// <summary>Best keeper: idle, then free of shops, then any job fit — Ambition*2+Skill.</summary>
        public static NpcProfile Among(List<NpcProfile> folk, string[] jobs)
        {
            List<NpcProfile> idle = Rank(folk, jobs, true, false);
            if (idle.Count > 0)
                return idle[0];
            List<NpcProfile> free = Rank(folk, jobs, false, false);
            if (free.Count > 0)
                return free[0];
            List<NpcProfile> any = Rank(folk, jobs, false, true);
            return any.Count > 0 ? any[0] : null;
        }

        /// <summary>Fitting adults ranked by Ambition*2+Skill (highest first).</summary>
        public static List<NpcProfile> Rank(List<NpcProfile> folk, string[] jobs,
            bool idleOnly, bool allowShop)
        {
            var list = new List<NpcProfile>();
            if (folk == null || jobs == null)
                return list;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (!Eligible(p, jobs, idleOnly, allowShop))
                    continue;
                list.Add(p);
            }
            // Reason: F-site-keeper — insertion sort so C# 5 needs no LINQ; Ambition beats list order.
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

        /// <summary>Ambition*2 + Skill so hungry skilled hands win workplace seats.</summary>
        public static int Score(NpcProfile p)
        {
            if (p == null)
                return int.MinValue;
            return NpcSimStore.Life(p).Ambition * 2 + p.Skill;
        }

        public static bool Eligible(NpcProfile p, string[] jobs, bool idleOnly, bool allowShop)
        {
            if (p == null || !SocietySim.CanAct(p))
                return false;
            if ((p.Occupation ?? "") == "child")
                return false;
            if (!allowShop && p.HasShop)
                return false;
            if (!NpcSiteStaff.FitsJobList(p.Occupation, jobs))
                return false;
            if (idleOnly && p.WorkKey != 0)
                return false;
            return true;
        }
    }
}
