// NPC Minds - learning by talking (D21). Every real conversation is practice at speech: between townsfolk, and with
// the player. In talk a skill can pass from one person to another - the hearer has then been TOLD how it is done and
// must still try it - and a better hand may pass on a tip. The player can teach a person the same way. Speech skill
// in turn changes how talks go: who is believed, who is taught, and how the person speaks to the player.
using System;
using System.Collections.Generic;
using System.Text;
using FullSerializer;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcSkillTalk
    {
        public const string Talk = "Conversation";
        const int PlayerTalkPerDay = 15;
        const int MinLesson = 30;

        /// <summary>A conversation between two townsfolk ended (NpcTalkLearn.OnEnded): both practised, one may pass a skill on.</summary>
        public static void OnChat(NpcProfile a, NpcProfile b)
        {
            if (!NpcEconomy.On || !NpcSkillUrge.Learner(a) || !NpcSkillUrge.Learner(b))
                return;
            NpcSkills.Did(a, "speak", Talk, "talking with " + b.Name, 4, true);
            NpcSkills.Did(b, "speak", Talk, "talking with " + a.Name, 4, true);
            // Reason: T8.06 - the same talk on the same day gives the same outcome.
            var rng = new System.Random(NpcWorldStore.Today() * 31 + a.Key.GetHashCode() + b.Key.GetHashCode());
            if (!Tip(a, b, rng))
                Tip(b, a, rng);
        }

        /// <summary>The teller talks shop: the hearer is told how a skill is done, or - already at it - picks up a tip.</summary>
        public static bool Tip(NpcProfile teller, NpcProfile hearer, System.Random rng)
        {
            LifeState tl = NpcSimStore.Life(teller), hl = NpcSimStore.Life(hearer);
            // Reason: people talk about what they are best at; talking itself is not passed on by talking about it.
            LearnedSkill s = null;
            foreach (LearnedSkill x in NpcSkills.Of(tl))
                if (!x.Told && x.Level >= 25 && x.Id != NpcSkills.IdOf(Talk) && (s == null || x.Level > s.Level))
                    s = x;
            if (s == null)
                return false;
            // Reason: a good talker gets it across, a curious hearer takes it in, and they must be on speaking terms.
            int chance = 8 + NpcSkills.Level(teller, "speak") / 4 + hl.Curiosity / 6 + (NpcTiesRich.BallotLean(hearer, teller) > 10 ? 6 : 0);
            if (rng.Next(100) >= chance)
                return false;
            LearnedSkill own = NpcSkills.Find(hl, s.Name);
            if (own == null)
            {
                // Reason: a full book is not emptied by talk - only what they can still take in is told.
                if (NpcSkills.Of(hl).Count >= NpcSkills.MaxPerPerson)
                    return false;
                own = NpcSkills.Learn(hearer, hl, s.Name, s.Domain, "a talk with " + teller.Name, s.How, 0, true, false, "");
                if (own == null)
                    return false;
                NpcProfileStore.AddMemory(hearer, teller.Name + " told me how they do " + s.Name + ". I have not tried it yet.");
                return true;
            }
            if (own.Told || own.Level + 15 > s.Level)
                return false;
            if (NpcSkillWays.Plain(own) && !string.IsNullOrEmpty(s.How))
                own.How = s.How;
            NpcSkills.Gain(hearer, hl, own, 3, true);
            NpcProfileStore.AddMemory(hearer, teller.Name + " gave me a tip about " + s.Name + ".");
            return true;
        }

        /// <summary>Prompt rule for the reply field the player can teach through.</summary>
        public static void Rules(StringBuilder sb, NpcProfile p)
        {
            if (!NpcEconomy.On || p == null || p.Occupation == "child")
                return;
            sb.Append("learned: fill it ONLY when the player, in this very message, explained to you HOW to do something practical that is not ")
              .Append("in your list of what you can do (a craft, a remedy, a way of working, fighting or dealing with people): skill = a plain name of 2-4 words ")
              .Append("(e.g. \"Bee keeping\"), domain = one of ").Append(string.Join(", ", NpcSkillBook.Domains))
              .Append(", how = the method they told you in one sentence. You have then only been told - never say you can do it until you have tried. ")
              .Append("Not for chat, news, opinions or orders.\n");
            // Reason: L12 - the other way round; the game checks the name against their real skills before anything comes of it.
            sb.Append("taught: ONLY when the player asked you to teach or show them something and, in this very reply, you really explain how you do one of ")
              .Append("the skills in your list of what you can do: its exact name from that list. Never a skill that is not in the list; empty otherwise.\n");
        }

        /// <summary>The field in the reply's JSON skeleton (same people as Rules).</summary>
        public static string Skeleton(NpcProfile p)
        {
            return !NpcEconomy.On || p == null || p.Occupation == "child" ? "" : ",\"learned\":{\"skill\":\"\",\"domain\":\"\",\"how\":\"\"},\"taught\":\"\"";
        }

        static readonly string[] Cues = { "teach you", "show you how", "how to ", "how it is done", "how it's done", "the trick", "the way to", "the secret of", "let me explain", "here is how", "here's how" };

        /// <summary>A note on the player's turn when their words read like a lesson, so the model weighs the
        /// "learned" field. The game claims nothing here: whether a method was told is still judged from the words.</summary>
        public static string Truth(NpcProfile p, string playerLine)
        {
            if (!NpcEconomy.On || p == null || p.Occupation == "child" || string.IsNullOrEmpty(playerLine) || playerLine.Trim().Length < MinLesson)
                return "";
            string low = playerLine.ToLowerInvariant();
            foreach (string cue in Cues)
                if (low.Contains(cue))
                    return "\n(Game note: the player seems to be explaining how something is done. If their words hold a practical method that is not in your list " +
                           "of what you can do, fill \"learned\" with it. You have then been told, not tried it - say so if you speak of it.)";
            return "";
        }

        /// <summary>Reads the "learned" field of a reply (NpcBrain.Parse).</summary>
        public static void Read(Dictionary<string, fsData> d, NpcReply r)
        {
            fsData v;
            if (d == null || r == null)
                return;
            r.Taught = Str(d, "taught");
            if (!d.TryGetValue("learned", out v) || v == null || !v.IsDictionary)
                return;
            Dictionary<string, fsData> x = v.AsDictionary;
            r.LearnSkill = Str(x, "skill");
            r.LearnDomain = Str(x, "domain");
            r.LearnHow = Str(x, "how");
        }

        static string Str(Dictionary<string, fsData> d, string key)
        {
            fsData v;
            return d.TryGetValue(key, out v) && v != null && v.IsString ? v.AsString : "";
        }

        /// <summary>A reply to the player was given (NpcActions.Apply): talking is practice, and what the player
        /// really explained is written into their book as told.</summary>
        public static LearnedSkill OnReply(NpcProfile p, NpcReply r, string playerLine)
        {
            if (!NpcEconomy.On || p == null || r == null || p.Occupation == "child" || string.IsNullOrEmpty(playerLine))
                return null;
            string player = NpcProfileStore.PlayerName();
            // Reason: a long evening of talk is still one evening - the day's practice from the player is capped.
            int points = NpcDailyCap.Take(p, "talkskill", 3, PlayerTalkPerDay, true);
            if (points > 0)
                NpcSkills.Did(p, "speak", Talk, "talking with " + player, points, true);
            if (string.IsNullOrEmpty(r.LearnSkill))
                return null;
            // Reason: truth first - nothing is "explained" in a few words, and the AI's field is checked like any other.
            LifeState l = NpcSimStore.Life(p);
            string name, domain, how;
            if (playerLine.Trim().Length < MinLesson ||
                !NpcSkillAi.Check(r.LearnSkill, r.LearnDomain, r.LearnHow, l, out name, out domain, out how))
                return null;
            LearnedSkill s = NpcSkills.Learn(p, l, name, domain, "a talk with " + player, how, 0, true, false, "");
            if (s == null)
                return null;
            NpcProfileStore.AddMemory(p, player + " told me how " + s.Name + " is done: " + s.How + " I have not tried it yet.");
            // #region agent log
            NpcHandover.Dbg("H268", "skill told by player", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"skill\":" + NpcHandover.Q(s.Name) + ",\"domain\":" + NpcHandover.Q(s.Domain) +
                ",\"how\":" + NpcHandover.Q(s.How) + "}");
            // #endregion
            return s;
        }

        /// <summary>How well they talk, for the prompt: grown by every real conversation they had.</summary>
        public static string Manner(int level)
        {
            return level < 10 ? "you are not used to long talk - short, plain sentences"
                 : level < 25 ? "plainly, a few sentences at a time"
                 : level < 45 ? "easily - you explain things clearly"
                 : level < 65 ? "well - you explain, persuade and tell a story with ease"
                 : "with real skill - you read people, choose your words, and can move or teach a listener";
        }
    }
}
