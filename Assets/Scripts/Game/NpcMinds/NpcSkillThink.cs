// NPC Minds - self-improvement (D21, spec 31): about once a week a person thinks over the skill they used most. They
// count how often it really went well since last time; if it failed them they change their way of doing it and look
// for someone better to learn from, if it went well and they have grown capable they find a way of their own. And
// what is not used goes rusty.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcSkillThink
    {
        const int EveryDays = 7, MinUses = 3, RustAfterDays = 30;

        // The ways a hand arrives at with experience, per domain (taken in turn each time they change their way).
        static readonly Dictionary<string, string[]> Better = new Dictionary<string, string[]>
        {
            { "grow", new[] { "Turn the soil a spade deeper and sow a week later than the neighbours.", "Sow in rows, thin early, and rest one strip each season.", "Feed the ground in autumn, not in spring." } },
            { "gather", new[] { "Go out at first light, before others have been over the ground.", "Keep to three good places and let each rest in turn.", "Carry less and sort it where it is found." } },
            { "craft", new[] { "Make the hard part first, while the hands are fresh.", "Lay every tool out in the order it is used.", "Test each piece before the next is begun." } },
            { "build", new[] { "Check every course with the line before the next is laid.", "Stack the stuff where it will be used, not where the cart stops.", "Leave green timber a season before it bears weight." } },
            { "trade", new[] { "Never name the price first.", "Sell the slow goods beside the quick ones.", "Remember what each buyer took last time, and ask after it." } },
            { "heal", new[] { "Wash the hands and the wound in boiled water before anything else.", "Look in on them at night; the turn comes at night.", "Give less, and watch longer, before giving more." } },
            { "fight", new[] { "Keep moving to their weak side.", "Breathe out on the stroke and never hold the breath.", "End it quickly or step away; a long fight goes to the fresher arm." } },
            { "speak", new[] { "Ask one more question before answering.", "Use their own words back to them.", "Stop when the point is made." } },
            { "teach", new[] { "Give them one thing at a time.", "Let them show it back before moving on.", "Praise the part done right, then mend one fault." } },
            { "lore", new[] { "Check a thing in two places before believing it.", "Write it down the same day.", "Sort what is known from what is only said." } },
            { "explore", new[] { "Turn back at noon, whatever lies ahead.", "Climb to look before going down into a valley.", "Ask the herders; they know the ground." } },
        };

        // Reason: hunting and fishing bring in food like farming does (the same domain, the same effect), but nobody
        // hunts by turning the soil - these skills have ways of their own.
        static readonly Dictionary<string, string[]> BetterFor = new Dictionary<string, string[]>
        {
            { "hunting", new[] { "Hunt into the wind, and wait longer than seems needful.", "Learn where they drink and be there before the light.", "Take the old and the lame and leave the breeders." } },
            { "fishing", new[] { "Fish the turn of the tide and the hour before rain.", "Mend the nets the same evening; a small tear loses the catch.", "Change the bait before changing the water." } },
            { "cooking", new[] { "Salt early, and let it rest before it is served.", "Buy what is in season and cook that.", "Use the bones and the scraps; the broth is half the meal." } },
            { "alchemy", new[] { "Change one thing at a time, and write down each try.", "Gather the herbs dry, never in the heat of the day.", "Make it weak first, then stronger." } },
            { "smithing", new[] { "Work it hotter and strike fewer, surer blows.", "Quench slowly; a hasty quench cracks the work.", "Finish each piece cold on the stone." } },
            { "armouring", new[] { "Work it hotter and strike fewer, surer blows.", "Fit it to the wearer before the last rivet.", "Finish each piece cold on the stone." } },
            { "mining", new[] { "Listen to the rock before every shift.", "Sort the ore at the face and carry out only what pays.", "Keep two ways out of every working." } },
            { "sneaking", new[] { "Watch a place a full day before going near it.", "Step on the edges of the stair, never the middle.", "Leave things as they were found." } },
        };

        /// <summary>Adds "think my skills over" when a week has passed and one skill was used enough to judge.</summary>
        public static void Options(List<SkillOption> all, NpcProfile p, LifeState l, int day)
        {
            if (l.LastThinkDay >= 0 && day - l.LastThinkDay < EveryDays)
                return;
            LearnedSkill s = Subject(l);
            if (s == null)
                return;
            bool failing = (s.Wins - s.WinsAt) * 2 < s.Uses - s.UsesAt;
            all.Add(new SkillOption { Kind = "think", Skill = s, Score = 28 + l.Patience / 4 + (failing ? 30 : 0) });
        }

        /// <summary>The skill they used most since they last thought things over (at least three times).</summary>
        public static LearnedSkill Subject(LifeState l)
        {
            LearnedSkill best = null;
            foreach (LearnedSkill s in NpcSkills.Of(l))
                if (!s.Told && s.Uses - s.UsesAt >= MinUses && (best == null || s.Uses - s.UsesAt > best.Uses - best.UsesAt))
                    best = s;
            return best;
        }

        /// <summary>They think it over: a note is kept with the skill, the way may change, a better hand may be sought.</summary>
        public static bool Think(NpcProfile p, LifeState l, LearnedSkill s, List<NpcProfile> folk, int day)
        {
            if (s == null)
                return false;
            int uses = s.Uses - s.UsesAt, wins = s.Wins - s.WinsAt;
            if (uses < MinUses)
                return false;
            bool failing = wins * 2 < uses;
            string was = s.How, note;
            if (failing)
            {
                // Reason: they learn from the mistake - the way changes, and correcting it is itself practice.
                s.How = NextWay(s);
                note = "It came to nothing " + (uses - wins) + " times of " + uses + ", so I changed my way: " + s.How;
                NpcSkills.Gain(p, l, s, 10, true);
                LearnedSkill theirs;
                NpcProfile better = NpcSkillUrge.Teacher(p, folk, s.Domain, out theirs);
                if (better != null && theirs.Level >= s.Level + 15)
                    l.WantSkill = theirs.Name;
            }
            else if (s.Level >= 25 && NpcSkillWays.Plain(s))
            {
                s.How = NextWay(s);
                note = "It went well " + wins + " times of " + uses + ", and I have found a way of my own: " + s.How;
                NpcSkills.Gain(p, l, s, 4, true);
            }
            else
                note = "It went well " + wins + " times of " + uses + "; I keep to my way.";
            // Reason: the count starts over, so next week's thought is about next week's work (Gain above counted one use).
            s.UsesAt = s.Uses;
            s.WinsAt = s.Wins;
            l.LastThinkDay = day;
            NpcSkills.Note(s, note);
            NpcProfileStore.AddMemory(p, "I thought over my " + s.Name + ". " + note);
            // #region agent log
            NpcHandover.Dbg("H267", "skill thought over", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"skill\":" + NpcHandover.Q(s.Name) + ",\"uses\":" + uses + ",\"wins\":" + wins +
                ",\"changed\":" + NpcHandover.B(was != s.How) + ",\"wants\":" + NpcHandover.Q(l.WantSkill) + "}");
            // #endregion
            return true;
        }

        static string NextWay(LearnedSkill s)
        {
            string[] ways;
            if (!BetterFor.TryGetValue(s.Id ?? "", out ways) && !Better.TryGetValue(s.Domain, out ways))
                return s.How;
            int i = Array.IndexOf(ways, s.How);
            // Reason: an invented or taught way is kept as the start; from the tables they move one step on.
            return i < 0 ? (s.Made ? s.How : ways[0]) : ways[(i + 1) % ways.Length];
        }

        /// <summary>A side skill not used for a month fades a little each day, but never below half of its best.</summary>
        public static void Rust(NpcProfile p, LifeState l, int day)
        {
            foreach (LearnedSkill s in NpcSkills.Of(l))
            {
                if (s.Trade || s.Told || s.LastDay < 0 || day - s.LastDay <= RustAfterDays || s.Level <= s.Peak / 2)
                    continue;
                int rank = NpcSkillBook.Rank(s.Level);
                s.Xp = Mathf.Max(NpcSkillBook.XpFor(s.Peak / 2), s.Xp - Mathf.Max(1, s.Xp / 100));
                s.Level = NpcSkillBook.LevelOf(s.Xp);
                if (NpcSkillBook.Rank(s.Level) < rank)
                    NpcProfileStore.AddMemory(p, "I have not used my " + s.Name + " in a long while; I am rustier at it than I was.");
            }
        }
    }
}
