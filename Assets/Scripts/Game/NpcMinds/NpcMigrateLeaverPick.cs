// NPC Minds - F-migrate-leaver: daily leave tries urgent folk first, not list order.
using System.Collections.Generic;

namespace NpcMinds
{
    /// <summary>F-migrate-leaver: which resident rolls Leave before the one-a-day return.</summary>
    public static class NpcMigrateLeaverPick
    {
        /// <summary>Eligible leavers ranked by urgency (highest first).</summary>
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
            // Reason: F-migrate-leaver — insertion sort so C# 5 needs no LINQ; urgency beats list order.
            for (int i = 1; i < list.Count; i++)
            {
                NpcProfile key = list[i];
                int keyScore = Score(key, ts);
                int j = i - 1;
                while (j >= 0 && Score(list[j], ts) < keyScore)
                {
                    list[j + 1] = list[j];
                    j--;
                }
                list[j + 1] = key;
            }
            return list;
        }

        /// <summary>Hunger/idle/fear/ambition push leave; loyalty/caution hold back.</summary>
        public static int Score(NpcProfile p, TownSim ts)
        {
            if (p == null)
                return int.MinValue;
            LifeState l = NpcSimStore.Life(p);
            int score = l.Hunger + l.IdleDays * 8 + p.Fear / 2 + l.Ambition / 2 + l.Curiosity / 3;
            score -= l.Loyalty / 2 + l.Caution / 3;
            if (l.Home == "homeless" || l.Home == "rough")
                score += 40;
            if (ts != null && (NpcProperty.RoadBlocked(ts) || ts.ShortDays >= 3))
                score += 30;
            return score;
        }

        public static bool Eligible(NpcProfile p, TownSim ts)
        {
            if (p == null || !SocietySim.CanAct(p) || p.Protected || NpcRomance.IsBonded(p))
                return false;
            if (p.Key != null && p.Key.Contains("|visitor|"))
                return false;
            return NpcMigration.CanLeave(p, ts);
        }
    }
}
