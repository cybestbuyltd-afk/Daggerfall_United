// NPC Minds - F-fight-odds: street fight chance tipped by TiesRich fear.
using UnityEngine;

namespace NpcMinds
{
    /// <summary>F-fight-odds: how often a named foe is confronted (heal + SocietyDrama.Fights).</summary>
    public static class NpcFightOdds
    {
        /// <summary>Base 2% plus fear/1000 so feared enemies are fought more often.</summary>
        public static double Chance(NpcProfile a, NpcProfile foe)
        {
            if (a == null || foe == null) return 0.02;
            int aff, trust, respect, fear, fam, oblig;
            NpcTiesRich.Get(a, foe, out aff, out trust, out respect, out fear, out fam, out oblig);
            // Reason: F-fight-odds — cold fear makes a street clash likelier than a lukewarm grudge.
            double c = 0.02 + fear * 0.001;
            if (c < 0.01) c = 0.01;
            if (c > 0.15) c = 0.15;
            return c;
        }
    }
}
