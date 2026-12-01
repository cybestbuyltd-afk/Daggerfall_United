// NPC Minds - skills on an expedition (D21). What a person knows of finding the way and of fighting is set against
// the dungeon (NpcExpedition.Resolve), and every expedition they come back from is practice at both. Nothing is
// learned from a trip that was not made, and the dead learn nothing.
using UnityEngine;

namespace NpcMinds
{
    public static class NpcSkillTrail
    {
        public const string Delving = "Delving", Monsters = "Monster fighting";
        /// <summary>From this level (skilled) at fighting or finding the way, the wilds call even those of another trade.</summary>
        public const int DrawLevel = 45;
        const int Back = 40, Rich = 70;     // the thresholds NpcExpedition.Resolve reads the roll with

        /// <summary>True when what they taught themselves makes them want to go (NpcExpedition.Wants).</summary>
        public static bool Drawn(NpcProfile p)
        {
            return NpcEconomy.On && p != null &&
                   (NpcSkills.Level(p, "fight") >= DrawLevel || NpcSkills.Level(p, "explore") >= DrawLevel);
        }

        // Reason: knowing the way helps on every trip; fighting only when something stood in the way (the roll's -15).
        static int Way(NpcProfile p)
        {
            return NpcSkills.Level(p, "explore") / 8;
        }

        static int Arms(NpcProfile p, bool met)
        {
            return met ? NpcSkills.Level(p, "fight") / 5 : 0;
        }

        /// <summary>What their skills add to the expedition's roll (0 for a plain hand, at most 12 + 20).</summary>
        public static int Odds(NpcProfile p, bool met)
        {
            return !NpcEconomy.On || p == null ? 0 : Way(p) + Arms(p, met);
        }

        static int Tier(int roll)
        {
            return roll >= Rich ? 2 : roll >= Back ? 1 : 0;
        }

        /// <summary>They are back (NpcExpedition.Resolve, before the place is cleared). roll = with their skills,
        /// plain = the same trip without them. The trip is practice; when the skill made the difference they know it.</summary>
        public static void Came(NpcProfile p, string place, string encounter, int roll, int plain)
        {
            if (!NpcEconomy.On || p == null || p.Status == "dead" || p.Occupation == "child" || NpcPlayerCouncil.IsPlayerKey(p.Key))
                return;
            bool met = !string.IsNullOrEmpty(encounter), back = roll >= Back, rich = roll >= Rich;
            int way = Way(p), arms = Arms(p, met);
            LifeState l = NpcSimStore.Life(p);
            // Reason: an adventurer's or guard's own trade is the skill that is practised - make sure it is in the book.
            NpcSkills.Trade(p, l);
            NpcSkills.Did(p, "explore", Delving, "finding the way through " + place, back ? 8 : 4, back);
            // Reason: a fight is only counted where the report tells of one - something met on the trail, monsters
            // slain for the loot, or the wound they crawled home with. A tired, quiet trip was no fight.
            if (met || rich || !back)
                NpcSkills.Did(p, "fight", Monsters, met ? "meeting " + encounter : "the monsters of " + place, rich ? 8 : back ? 5 : 3, back);
            if (Tier(roll) <= Tier(plain))
                return;
            string know = arms > way ? "how to fight" : "my way in such places";
            NpcProfileStore.AddMemory(p, rich ? "Knowing " + know + " is what won me the loot of " + place + "."
                                              : "Knowing " + know + " is what got me out of " + place + " unhurt.");
            // #region agent log
            NpcHandover.Dbg("H271", "skill carried the expedition", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"place\":" + NpcHandover.Q(place) +
                ",\"roll\":" + roll + ",\"plain\":" + plain + ",\"way\":" + way + ",\"arms\":" + arms + "}");
            // #endregion
        }
    }
}
