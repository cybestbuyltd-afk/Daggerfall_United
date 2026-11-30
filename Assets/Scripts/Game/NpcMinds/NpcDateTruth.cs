// NPC Minds - F-quest-aware / D17: meet_tavern / meet_home Truth beside the player's words (no amnesia).
using System;

namespace NpcMinds
{
    public static class NpcDateTruth
    {
        /// <summary>When this person arranged a meeting, inject it next to the player's line.</summary>
        public static string Truth(NpcProfile p, string playerLine)
        {
            if (p == null)
                return "";
            WorldState w = NpcWorldStore.World;
            if (w == null || w.DateKey != p.Key || string.IsNullOrEmpty(w.DatePlace))
                return "";
            // Reason: system Describe was ignored; Truth beside the player's words keeps the meet real.
            if (w.DateMet)
                return "\n(The truth the game knows: you ARE with the stranger at " + w.DatePlace +
                       " now, as you agreed. Do not act puzzled about why they are here or what meeting they mean. " +
                       NpcBrain.GameTag + ")";
            string when = NpcDates.HourText(w.DateAtMinute);
            return "\n(The truth the game knows: you agreed to meet the stranger at " + w.DatePlace +
                   " around " + when + ". Recognise follow-up about that meeting; do not act as if you never asked. " +
                   NpcBrain.GameTag + ")";
        }
    }
}
