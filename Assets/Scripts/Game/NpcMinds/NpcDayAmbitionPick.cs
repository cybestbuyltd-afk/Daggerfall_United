// NPC Minds - F-day-ambition: EventBudget favors Ambition, not folk list order.
using System.Collections.Generic;

namespace NpcMinds
{
    /// <summary>F-day-ambition: which residents StepResident first under the shared day budget.</summary>
    public static class NpcDayAmbitionPick
    {
        /// <summary>Acting adults ranked by Ambition*2+Skill (highest first).</summary>
        public static List<NpcProfile> Rank(List<NpcProfile> folk)
        {
            var list = new List<NpcProfile>();
            if (folk == null)
                return list;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || !SocietySim.CanAct(p) || p.Occupation == "child")
                    continue;
                list.Add(p);
            }
            // Reason: F-day-ambition — insertion sort so C# 5 needs no LINQ; Ambition beats list order.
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

        /// <summary>Ambition*2 + Skill so hungry skilled adults claim EventBudget first.</summary>
        public static int Score(NpcProfile p)
        {
            if (p == null)
                return int.MinValue;
            return NpcSimStore.Life(p).Ambition * 2 + p.Skill;
        }
    }
}
