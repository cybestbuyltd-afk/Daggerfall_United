// NPC Minds - F-trip-trader: day's trade leave prefers Ambition+goods, not foreach order.
using System.Collections.Generic;

namespace NpcMinds
{
    /// <summary>F-trip-trader: which free trader leaves first when only one trip slot fires.</summary>
    public static class NpcTripTraderPick
    {
        /// <summary>Among free traders with goods; Ambition and pack size beat list order.</summary>
        public static NpcProfile Among(List<NpcProfile> folk)
        {
            if (folk == null)
                return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (!Eligible(p))
                    continue;
                // Reason: F-trip-trader — foreach Leave returned on first match and ignored Ambition/goods.
                int score = Score(p);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = p;
                }
            }
            return best;
        }

        /// <summary>Ambition*2 + goods count (capped) so laden ambitious merchants win.</summary>
        public static int Score(NpcProfile p)
        {
            if (p == null)
                return int.MinValue;
            int goods = p.Goods != null ? p.Goods.Count : 0;
            if (goods > 8)
                goods = 8;
            return NpcSimStore.Life(p).Ambition * 2 + goods;
        }

        /// <summary>Same gates Trips.Day used before Leave for trade.</summary>
        public static bool Eligible(NpcProfile p)
        {
            if (p == null || !SocietySim.CanAct(p) || p.Protected || NpcRomance.IsBonded(p))
                return false;
            if (NpcPlan.Of(p.Key) != null || (p.Key != null && p.Key.Contains("|visitor|")))
                return false;
            LifeState l = NpcSimStore.Life(p);
            if (l.TripKind != null && l.TripKind.Length > 0)
                return false;
            if (!IsTrader(p) || p.Goods == null || p.Goods.Count < 3)
                return false;
            if (NpcLessonChoice.StaysHome(l))
                return false;
            return true;
        }

        static bool IsTrader(NpcProfile p)
        {
            string j = p.Occupation ?? "";
            return j == "merchant" || j == "herbalist" || j == "weaver" || j == "smith" ||
                   j == "farmer" || j == "fisher";
        }
    }
}
