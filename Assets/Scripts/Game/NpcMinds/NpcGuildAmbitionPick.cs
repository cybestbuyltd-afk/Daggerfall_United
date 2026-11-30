// NPC Minds - F-guild-ambition: free members get tasks by Ambition, not foreach order.
using System.Collections.Generic;

namespace NpcMinds
{
    /// <summary>F-guild-ambition: which free guild member is offered a task first.</summary>
    public static class NpcGuildAmbitionPick
    {
        /// <summary>Free members (no need) ranked by Ambition*2+Skill.</summary>
        public static List<NpcProfile> Rank(List<NpcProfile> folk)
        {
            var list = new List<NpcProfile>();
            if (folk == null)
                return list;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (!Eligible(p))
                    continue;
                list.Add(p);
            }
            for (int a = 0; a < list.Count; a++)
            {
                for (int b = a + 1; b < list.Count; b++)
                {
                    if (Score(list[b]) > Score(list[a]))
                    {
                        NpcProfile tmp = list[a];
                        list[a] = list[b];
                        list[b] = tmp;
                    }
                }
            }
            return list;
        }

        /// <summary>Ambition*2 + Skill so hungry skilled members win first Assign rolls.</summary>
        public static int Score(NpcProfile p)
        {
            if (p == null)
                return int.MinValue;
            return NpcSimStore.Life(p).Ambition * 2 + p.Skill;
        }

        public static bool Eligible(NpcProfile p)
        {
            if (p == null || !NpcGuildLife.IsMember(p))
                return false;
            if (p.Status == "dead" || p.Status == "exiled")
                return false;
            if (NpcNeeds.Has(p))
                return false;
            return true;
        }
    }
}
