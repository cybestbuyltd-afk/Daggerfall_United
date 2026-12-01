// NPC Minds - the people teach the player (D21, L12). Asked who in town is good at something, a person is given the
// town's skilled hands as the town knows them (the town journal notes it when someone grows skilled) and may name
// nobody else. Asked for a lesson, they are told what they could really show - skills of their own, practised, at
// least "capable" - and when the reply says they explained one ("taught"), the game checks it: the lesson is real
// practice at teaching for them, they remember it, and where the game has such a skill of the player's (trading,
// healing, speech, fighting, sneaking) the player has practised it a little. Once a day from each person.
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcSkillAsk
    {
        const int MinLevel = 25, KnownLevel = 45, MaxNamed = 8;

        static readonly Regex Who = new Regex(
            @"\b(who|anyone|anybody|someone|somebody|is\s+there)\b.{0,60}\b(teach|best|good\s+at|skilled|master|expert|knows?\s+how|learn\s+from|train)\b|\bwhere\s+(can|could|do|should)\s+i\s+learn\b",
            RegexOptions.IgnoreCase);
        static readonly Regex TeachMe = new Regex(
            @"\b(teach|train)\s+me\b|\bshow\s+me\s+how\b|\b(can|could|would|will)\s+you\s+(teach|train|show)\b|\b(a|any|some)\s+(lessons?|tips?|pointers?)\b|\bhow\s+do\s+you\s+do\s+(it|that|your)\b|\blearn\s+from\s+you\b",
            RegexOptions.IgnoreCase);

        /// <summary>The skills a person could really show somebody: their own, practised, capable or better - best first.</summary>
        public static List<LearnedSkill> CanShow(NpcProfile p)
        {
            var list = new List<LearnedSkill>();
            if (p == null || p.Occupation == "child")
                return list;
            foreach (LearnedSkill s in NpcSkillShow.Sorted(p))
                if (!s.Told && s.Level >= MinLevel)
                    list.Add(s);
            list.Sort((a, b) => b.Level.CompareTo(a.Level));
            return list;
        }

        /// <summary>Prompt note on the player's turn: who in town is known for a skill, or what this person could teach.</summary>
        public static string Truth(NpcProfile p, string line)
        {
            if (!NpcEconomy.On || p == null || p.Occupation == "child" || string.IsNullOrEmpty(line))
                return "";
            if (Who.IsMatch(line))
                return Known(p, line.ToLowerInvariant());
            if (!TeachMe.IsMatch(line))
                return "";
            List<LearnedSkill> mine = CanShow(p);
            if (mine.Count == 0)
                return "\n(The truth the game knows: you are not yet good enough at anything to teach it. Say so plainly if the stranger asks you for a lesson. " + NpcBrain.GameTag + ")";
            var sb = new StringBuilder("\n(The truth the game knows: what you could really show the stranger - ");
            for (int i = 0; i < mine.Count && i < 4; i++)
                sb.Append(i > 0 ? "; " : "").Append(mine[i].Name).Append(" (you are ").Append(NpcSkillBook.Word(mine[i].Level))
                  .Append(mine[i].How.Length > 0 ? "; your way: " + mine[i].How : "").Append(')');
            sb.Append(". Nothing else. If you are willing, explain your way of ONE of them in your own words and put its exact name in \"taught\"; ")
              .Append("if you are not willing, say so and leave \"taught\" empty. ").Append(NpcBrain.GameTag).Append(')');
            return sb.ToString();
        }

        /// <summary>True when the player's (lower-case) line speaks of this trade or skill: "smith" finds Smithing.</summary>
        static bool About(string low, string words)
        {
            foreach (string w in (words ?? "").ToLowerInvariant().Split(' '))
                if (w.Length >= 4 && low.Contains(w.Substring(0, 4)))
                    return true;
            return false;
        }

        /// <summary>The town's skilled hands, as the town knows them (the same people as on the council page); those
        /// whose trade or skill the player's line speaks of come first.</summary>
        static string Known(NpcProfile p, string low)
        {
            var hands = new List<KeyValuePair<NpcProfile, LearnedSkill>>();
            var asked = new List<NpcProfile>();
            foreach (NpcProfile o in NpcProfileStore.AllInTown(p.Region, p.Town))
            {
                if (o == null || o == p || o.Status == "dead" || o.Status == "exiled" || o.Occupation == "child" || NpcPlayerCouncil.IsPlayerKey(o.Key))
                    continue;
                List<LearnedSkill> theirs = CanShow(o);
                if (theirs.Count == 0 || theirs[0].Level < KnownLevel)
                    continue;
                hands.Add(new KeyValuePair<NpcProfile, LearnedSkill>(o, theirs[0]));
                if (About(low, o.Occupation) || About(low, theirs[0].Name))
                    asked.Add(o);
            }
            // Reason: a big town has more skilled hands than fit a prompt - the ones the question is about must be among them.
            hands.Sort((a, b) => asked.Contains(a.Key) != asked.Contains(b.Key) ? (asked.Contains(a.Key) ? -1 : 1)
                               : b.Value.Level != a.Value.Level ? b.Value.Level.CompareTo(a.Value.Level) : string.CompareOrdinal(a.Key.Name, b.Key.Name));
            var sb = new StringBuilder("\n(The truth the game knows: ");
            if (hands.Count == 0)
                sb.Append("nobody else in ").Append(p.Town).Append(" is known as especially good at anything yet");
            else
            {
                sb.Append("people of ").Append(p.Town).Append(" known for what they can do - ");
                for (int i = 0; i < hands.Count && i < MaxNamed; i++)
                    sb.Append(i > 0 ? "; " : "").Append(hands[i].Key.Name).Append(" (").Append(hands[i].Key.Occupation).Append("): ")
                      .Append(hands[i].Value.Name).Append(" - ").Append(NpcSkillBook.Word(hands[i].Value.Level));
            }
            sb.Append(". Name nobody else as skilled at anything; if none of them fits what the stranger asks, say you know of no one here.")
              .Append(NpcSkillHall.Told(p)).Append(' ').Append(NpcBrain.GameTag).Append(')');
            return sb.ToString();
        }

        /// <summary>After a reply (NpcActions.Apply): the lesson the reply says was given, if it can be true. Returns
        /// the line for the talk window, or "".</summary>
        public static string OnReply(NpcProfile p, NpcReply r, string playerLine)
        {
            if (!NpcEconomy.On || p == null || r == null || p.Occupation == "child" || string.IsNullOrEmpty(r.Taught) || string.IsNullOrEmpty(playerLine))
                return "";
            LifeState l = NpcSimStore.Life(p);
            LearnedSkill s = NpcSkills.Find(l, r.Taught);
            // Reason: truth first - nobody teaches what they were only told of or have barely begun.
            bool real = s != null && !s.Told && s.Level >= MinLevel;
            // Reason: one lesson a day from each person - a lesson is an hour of somebody's day, not a line of talk.
            bool given = real && NpcDailyCap.Take(p, "taughtplayer", 1, 1, true) > 0;
            string gain = "";
            if (given)
            {
                string player = NpcProfileStore.PlayerName();
                NpcSkills.Did(p, "teach", "Teaching", "showing " + player + " " + s.Name, 6, true);
                NpcProfileStore.AddMemory(p, "I showed " + player + " how I do " + s.Name + ".");
                DFCareer.Skills theirs = PlayerSkill(p, s);
                if (theirs != DFCareer.Skills.None && GameManager.Instance.PlayerEntity != null)
                {
                    // Reason: worth a few uses of the skill (2 from a capable hand, 7 from a master) - practice, not a level.
                    GameManager.Instance.PlayerEntity.TallySkill(theirs, (short)(2 + s.Level / 20));
                    gain = " You have practised " + DaggerfallUnity.Instance.TextProvider.GetSkillName(theirs) + " a little.";
                }
            }
            // #region agent log
            NpcHandover.Dbg("H275", "lesson for the player", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"taught\":" + NpcHandover.Q(r.Taught) + ",\"real\":" + NpcHandover.B(real) +
                ",\"given\":" + NpcHandover.B(given) + ",\"gain\":" + NpcHandover.Q(gain) + "}");
            // #endregion
            if (!given)
                return "";
            return "(" + p.Name + " showed you how they do " + s.Name + (s.How.Length > 0 ? ": \"" + s.How + "\"" : ".") + gain + ")";
        }

        /// <summary>The player's own skill a person's skill is about, or None where the game has no such skill.</summary>
        public static DFCareer.Skills PlayerSkill(NpcProfile p, LearnedSkill s)
        {
            string n = s.Id ?? "";
            switch (s.Domain)
            {
                case "trade": return DFCareer.Skills.Mercantile;
                case "heal": return DFCareer.Skills.Medical;
                case "speak":
                    string job = p.Occupation ?? "";
                    return job == "courtier" || job == "priest" || job == "scholar" || job == "banker" || job == "noble" ? DFCareer.Skills.Etiquette : DFCareer.Skills.Streetwise;
                case "fight":
                    if (n.Contains("brawl") || n.Contains("fist") || n.Contains("wrestl")) return DFCareer.Skills.HandToHand;
                    if (n.Contains("defen") || n.Contains("dodg")) return DFCareer.Skills.Dodging;
                    if (n.Contains("arch") || n.Contains("bow")) return DFCareer.Skills.Archery;
                    if (n.Contains("axe")) return DFCareer.Skills.Axe;
                    if (n.Contains("sword") || n.Contains("blade")) return DFCareer.Skills.LongBlade;
                    return DFCareer.Skills.CriticalStrike;
                case "explore":
                    return n.Contains("sneak") || n.Contains("stealth") ? DFCareer.Skills.Stealth : n.Contains("climb") ? DFCareer.Skills.Climbing : DFCareer.Skills.None;
            }
            return DFCareer.Skills.None;
        }
    }
}
