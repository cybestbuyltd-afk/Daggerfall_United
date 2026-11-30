// NPC Minds - F-trip-family: family visit prefers Loyalty+homesick days, not foreach order.
using System.Collections.Generic;

namespace NpcMinds
{
    /// <summary>F-trip-family: which homesick newcomer leaves first for Origin family.</summary>
    public static class NpcTripFamilyPick
    {
        /// <summary>Among free adults with Origin away >7 days; Loyalty and days beat list order.</summary>
        public static NpcProfile Among(List<NpcProfile> folk, int day)
        {
            if (folk == null)
                return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (!Eligible(p, day))
                    continue;
                // Reason: F-trip-family — foreach Leave returned on first Origin roll and ignored Loyalty.
                int score = Score(p, day);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = p;
                }
            }
            return best;
        }

        /// <summary>Loyalty*2 + days since arrival (capped) so loyal homesick win.</summary>
        public static int Score(NpcProfile p, int day)
        {
            if (p == null)
                return int.MinValue;
            LifeState l = NpcSimStore.Life(p);
            int away = day - p.ArrivedDay;
            if (away > 40)
                away = 40;
            return l.Loyalty * 2 + away;
        }

        /// <summary>Same free-adult gates as Trips.Day before family Leave, plus Origin homesick.</summary>
        public static bool Eligible(NpcProfile p, int day)
        {
            if (p == null || !SocietySim.CanAct(p) || p.Protected || NpcRomance.IsBonded(p))
                return false;
            if (NpcPlan.Of(p.Key) != null || (p.Key != null && p.Key.Contains("|visitor|")))
                return false;
            if (string.IsNullOrEmpty(p.Origin))
                return false;
            LifeState l = NpcSimStore.Life(p);
            if (l.TripKind != null && l.TripKind.Length > 0)
                return false;
            if (day - p.ArrivedDay <= 7)
                return false;
            return true;
        }
    }
}
