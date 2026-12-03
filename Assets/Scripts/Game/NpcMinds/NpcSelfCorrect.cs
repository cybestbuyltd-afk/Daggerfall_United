// NPC Minds - a person corrects themself.
//  1. When the game had to stop something they said ("here, take the potion" with no potion in their goods), the
//     person is told so before their next line and takes it back in their own words, instead of only a grey game
//     note doing it for them. It is remembered as a slip; after two they learn to check before they speak.
//  2. When the player says they got something wrong ("you said YOU would bring it, not me"), they are sent back to
//     their own record - the promise list, their memories, the last lines word for word - and either own the mistake
//     or calmly say what the record holds. A disagreement about who said what costs no opinion and no temper.
// Truth: a take-back is asked for only after a real correction by the game; nothing is confessed that was not said.
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace NpcMinds
{
    public static class NpcSelfCorrect
    {
        const int LearnAt = 2, RememberDays = 30;

        static readonly Regex NoSuchThing = new Regex(@"\(Nothing changed hands - [^()]*? (?:has|holds?) no ([^()]*?)\.\)");
        static readonly Regex NoGold = new Regex(@"\([^()]*? hands you nothing after all\.\)");
        static readonly Regex Disputes = new Regex(
            @"\b(that'?s\s+not\s+(true|right|so|what)|that\s+is\s+not\s+(true|right|so|what)|you('re|\s+are)\s+(wrong|mistaken|lying|confused)|you\s+lie\b|" +
            @"(but\s+)?you\s+(said|told\s+me|promised|agreed)|i\s+(never|didn'?t|did\s+not)\s+(say|said|promise|agree)|not\s+me\b|you\s+mixed|" +
            @"you\s+(got|have|had)\s+(it|that)\s+wrong|what\s+are\s+you\s+talking\s+about|you\s+never\s+(said|told|promised|gave))",
            RegexOptions.IgnoreCase);

        // What the game stopped, by person, until their next line.
        static readonly Dictionary<string, string> pending = new Dictionary<string, string>();
        static string disputeKey;

        public static void Reset()
        {
            pending.Clear();
            disputeKey = null;
        }

        /// <summary>Drops a slip the test recorded, so it is not taken back in the next real line.</summary>
        public static void Forget(NpcProfile p)
        {
            if (p != null)
                pending.Remove(p.Key);
        }

        /// <summary>The game's notes of the turn just applied pass through here (unchanged): a stopped handover is a slip.</summary>
        public static string Seen(string notes)
        {
            NpcProfile p = NpcSession.Current != null ? NpcSession.Current.Profile : null;
            if (p == null || string.IsNullOrEmpty(notes) || NpcLifeStage.IsChild(p))
                return notes;
            Match thing = NoSuchThing.Match(notes);
            string what = thing.Success ? thing.Groups[1].Value : NoGold.IsMatch(notes) ? "gold" : null;
            if (what != null)
                Slip(p, what);
            return notes;
        }

        /// <summary>A sentence the record does not back. Said once per wording until their next line.</summary>
        public static void Cut(NpcProfile p, string sentence)
        {
            if (p == null || string.IsNullOrEmpty(sentence) || NpcLifeStage.IsChild(p))
                return;
            string said = NpcProfileStore.Clip(sentence.Trim(), 90);
            string prev;
            pending.TryGetValue(p.Key, out prev);
            if (prev != null && prev.IndexOf(said) >= 0)
                return;
            pending[p.Key] = (string.IsNullOrEmpty(prev) ? "" : prev + " Also: ") +
                "this was not true and must not be said: \"" + said + "\"";
            LifeState l = NpcSimStore.Life(p);
            int today = NpcWorldStore.Today();
            l.Slips = today - l.SlipDay > RememberDays ? 1 : l.Slips + 1;
            l.SlipDay = today;
            NpcProfileStore.AddMemory(p, "I was about to say something untrue, and did not let it stand.");
            if (l.Slips == LearnAt)
                NpcSimStore.Lesson(l, "I say a thing happened only when it is in my memory or in what really happened.");
            NpcProfileStore.MarkDirty();
            NpcSimStore.MarkDirty();
        }

        static void Slip(NpcProfile p, string what)
        {
            pending[p.Key] = what == "gold"
                ? "you spoke as if you were giving the player gold, but no gold changed hands"
                : "you spoke as if you were handing the player " + what + ", but you have none - nothing changed hands";
            LifeState l = NpcSimStore.Life(p);
            int today = NpcWorldStore.Today();
            // Reason: slips long past are forgotten; only a run of them makes a habit worth unlearning.
            l.Slips = today - l.SlipDay > RememberDays ? 1 : l.Slips + 1;
            l.SlipDay = today;
            NpcProfileStore.AddMemory(p, "I told the stranger I was handing them " + what + ", but I had none to give.");
            if (l.Slips == LearnAt)
                NpcSimStore.Lesson(l, "Twice I said I gave what I did not have - I say I hand something over only when it is in my hands.");
            NpcProfileStore.MarkDirty();
            NpcSimStore.MarkDirty();
        }

        /// <summary>Prompt truth before their next line: take back what the game stopped; go by the record when disputed.</summary>
        public static string Truth(NpcProfile p, string playerLine)
        {
            disputeKey = null;
            if (p == null || NpcLifeStage.IsChild(p))
                return "";
            var sb = new StringBuilder();
            string slip;
            if (pending.TryGetValue(p.Key, out slip))
            {
                pending.Remove(p.Key);
                bool aloud = slip.IndexOf("nothing changed hands") >= 0 || slip.IndexOf("no gold changed") >= 0;
                sb.Append("\n(The truth the game knows: in your last line ").Append(slip).Append(". ");
                sb.Append(aloud
                    ? "Begin this reply by taking that back in your own words - one short, plain sentence, no excuses - then go on. "
                    : "Do not say any of that. If you already spoke it aloud, take it back in one short sentence; otherwise leave it unsaid and go on. ");
                sb.Append(NpcBrain.GameTag).Append(")");
            }
            if (!string.IsNullOrEmpty(playerLine) && Disputes.IsMatch(playerLine))
            {
                disputeKey = p.Key;
                sb.Append("\n(The truth the game knows: the player says you got something wrong, or disputes who said or promised what. ")
                  .Append("Before you answer, check your record: the list of open promises (\"You promised\" is yours, \"The player promised\" is theirs), ")
                  .Append("your memories, and the last lines of this talk, which are word for word. ")
                  .Append("If the record agrees with them, own it plainly - say you were mistaken and what is true. ")
                  .Append("If the record shows otherwise, say calmly what it holds. If it holds nothing either way, say you may have misspoken. ")
                  .Append("A promise marked kept is finished: say it was already given, and do not say \"here it is\" or hand it over again. ")
                  .Append("Never accuse them of twisting your words or of lying over this, do not grow angry, and set disposition_change to 0. ")
                  .Append(NpcBrain.GameTag).Append(")");
            }
            return sb.ToString();
        }

        /// <summary>The opinion change of the reply: a dispute about who said what never lowers it.</summary>
        public static int Dispute(int change)
        {
            NpcProfile p = NpcSession.Current != null ? NpcSession.Current.Profile : null;
            return change < 0 && p != null && disputeKey == p.Key ? 0 : change;
        }

        /// <summary>Prompt lines: somebody who slipped before is careful about saying they hand something over.</summary>
        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            LifeState l = NpcSimStore.Life(p);
            if (l.Slips < 1 || NpcWorldStore.Today() - l.SlipDay > RememberDays)
                return;
            sb.Append(l.Slips >= LearnAt
                ? "You have learned to be careful: you said you gave the player things you did not have. Now you say you hand something over only when it is listed in your goods or purse; otherwise you say you must look first.\n"
                : "Once you told the player you were handing over something you did not have. Be sure a thing is in your goods before you say you give it.\n");
        }

        /// <summary>Test help ("-talkshot"): as if the game had just stopped a potion they said they handed over (a test window writes no save).</summary>
        public static string TestSlip()
        {
            NpcProfile p = NpcSession.Current != null ? NpcSession.Current.Profile : null;
            if (p == null)
                return "nobody";
            Seen("(Nothing changed hands - " + p.Name + " has no healing potion.)");
            return pending.ContainsKey(p.Key) ? "slip waiting, slips " + NpcSimStore.Life(p).Slips : "no slip";
        }

        /// <summary>Test help ("-talkshot"), on the person talked to; what it changes is put back. Returns what happened.</summary>
        public static string Test()
        {
            NpcProfile p = NpcSession.Current != null ? NpcSession.Current.Profile : null;
            if (p == null)
                return "nobody";
            LifeState l = NpcSimStore.Life(p);
            int slips = l.Slips, day = l.SlipDay;
            var memories = new List<string>(p.Memories);
            var records = new List<MemoryRecord>(p.MemoryRecords);
            var lessons = new List<string>(l.Lessons);
            var sb = new StringBuilder();
            try
            {
                l.Slips = 0;
                Seen("(You agreed to meet at the inn.)");
                sb.Append("a plain note -> ").Append(pending.ContainsKey(p.Key) ? "slip" : "no slip");
                Seen("(Nothing changed hands - " + p.Name + " has no healing potion.)");
                sb.Append("; a stopped handover -> slips ").Append(l.Slips);
                string first = Truth(p, "Thank you.");
                sb.Append("; next line is told: ").Append(first.Replace('\n', ' '));
                sb.Append("; and the line after: ").Append(Truth(p, "Thank you.").Length == 0 ? "nothing (said once)" : "told again");
                Seen("(" + p.Name + " hands you nothing after all.)");
                Truth(p, "");
                sb.Append("; a second slip -> slips ").Append(l.Slips).Append(", lesson: ")
                  .Append(l.Lessons.Count > 0 ? l.Lessons[l.Lessons.Count - 1] : "(none)");
                var d = new StringBuilder();
                Describe(d, p);
                sb.Append("; prompt: ").Append(d.ToString().Replace('\n', ' '));
                string dispute = Truth(p, "But you said you would bring the herbs, not me.");
                sb.Append("; a dispute -> ").Append(dispute.Length > 0 ? "sent to the record" : "nothing").Append(", opinion change -5 becomes ").Append(Dispute(-5));
                Truth(p, "Where is the inn?");
                sb.Append("; a plain question -> opinion change -5 stays ").Append(Dispute(-5));
            }
            finally
            {
                pending.Remove(p.Key);
                disputeKey = null;
                l.Slips = slips; l.SlipDay = day;
                p.Memories.Clear(); p.Memories.AddRange(memories);
                p.MemoryRecords.Clear(); p.MemoryRecords.AddRange(records);
                l.Lessons.Clear(); l.Lessons.AddRange(lessons);
            }
            return sb.ToString();
        }
    }
}
