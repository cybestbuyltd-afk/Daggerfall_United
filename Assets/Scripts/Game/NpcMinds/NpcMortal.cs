// NPC Minds - dying of sickness and wounds (Request M). Old age is a birthday's matter (NpcLifeStage); here a
// grave sickness or wound that nobody treats can end a life. A healer, a potion or caring kin are what saves one.
using System.Collections.Generic;

namespace NpcMinds
{
    public static class NpcMortal
    {
        // Reason: an ailment worsens on about one untreated day in eight; at its worst, a third of those days is the
        // last one - so most grave cases still mend, and a town with a healer and a purse loses almost nobody.
        const double GraveChance = 0.35, ElderMore = 0.25;

        /// <summary>The old take sickness harder: an illness begins one grade worse for them.</summary>
        public static int Frail(NpcProfile p, string kind, int severity)
        {
            return kind == "illness" && NpcLifeStage.IsElder(p) ? severity + 1 : severity;
        }

        /// <summary>
        /// Called by the daily sickness step when an untreated ailment worsens. True = it was already at its worst and
        /// the person died of it (never the game's story people and keepers, children, or those bound to the player).
        /// </summary>
        public static bool Worsened(NpcProfile p, TownState t, List<NpcProfile> folk, string kind, int severity, System.Random rng)
        {
            if (severity < 3 || !NpcLifeStage.Mortal(p))
                return false;
            if (rng.NextDouble() >= GraveChance + (NpcLifeStage.IsElder(p) ? ElderMore : 0))
                return false;
            NpcFamily.PassAway(p, t, folk, kind == "illness" ? "of a sickness nobody treated" : "of a wound nobody treated");
            return true;
        }
    }
}
