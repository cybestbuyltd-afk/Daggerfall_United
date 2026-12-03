// NPC Minds - what a person knows about themself. Asked what they have learned, whether they have changed, what
// they are good at, what they regret or whether their word can be trusted, they answer from their own record and
// nothing else: how their character moved since the day the game began to follow them, the skills in their book,
// what life taught them, what they tried and gave up, and the promises to the player they kept or broke.
// Truth: every line comes from a saved number or note; a record that holds nothing says so.
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace NpcMinds
{
    public static class NpcSelfKnow
    {
        const int Notable = 4, MaxLessons = 3, MaxSkills = 3;

        static readonly Regex Asks = new Regex(
            @"\b(what\s+(have|did)\s+you\s+learn\w*|learn\w*\s+(anything|something|lately|recently|from\s+(it|that|life))|(how\s+)?have\s+you\s+changed|are\s+you\s+different|" +
            @"what\s+are\s+you\s+(good|best|bad|worst|skilled)\s+at|your\s+(skills?|talents?|strengths?|weakness\w*|mistakes?|regrets?|faults?|failings?)|" +
            @"do\s+you\s+(regret|have\s+regrets)|proud\s+of|(biggest|worst|greatest)\s+(mistake|regret|failure)|know\s+yourself|" +
            @"trust\s+your\s+word|keep\s+your\s+(word|promises?)|are\s+you\s+reliable|what\s+kind\s+of\s+person\s+(are|have)\s+you)\b",
            RegexOptions.IgnoreCase);

        // The sides of a character in the order they are saved, and the words for more and less of each.
        static readonly string[] More =
        {
            "braver", "more careful", "more ambitious", "more open-handed", "more honest", "softer-hearted", "more patient",
            "more curious", "more at ease among people", "more loyal", "quicker to trust", "more dependable in what you promise",
        };
        static readonly string[] Less =
        {
            "more fearful", "more reckless", "more content with little", "tighter with what you have", "less honest", "harder-hearted",
            "shorter-tempered", "more set in your ways", "more withdrawn", "less bound to others", "slower to trust", "less dependable in what you promise",
        };

        static int[] Sides(LifeState l)
        {
            return new[]
            {
                l.Courage, l.Caution, l.Ambition, l.Generosity, l.Honesty, l.Empathy, l.Patience, l.Curiosity, l.Sociability, l.Loyalty,
                l.Trust < 0 ? 50 : l.Trust, l.Reliable > 0 ? l.Reliable : 50,
            };
        }

        /// <summary>The first time a person is followed, how they are now is written down - what later change is measured from.</summary>
        public static void Baseline(LifeState l)
        {
            if (l == null || !string.IsNullOrEmpty(l.Was) || l.Courage < 0)
                return;
            int[] s = Sides(l);
            var parts = new string[s.Length];
            for (int i = 0; i < s.Length; i++)
                parts[i] = s[i].ToString();
            l.Was = NpcWorldStore.Today() + "|" + string.Join(",", parts);
        }

        /// <summary>How they changed since the baseline, in words ("braver, slower to trust"); days = how long ago that was.</summary>
        public static List<string> Changes(LifeState l, out int days)
        {
            var words = new List<string>();
            days = 0;
            string[] f = (l.Was ?? "").Split('|');
            int day;
            if (f.Length < 2 || !int.TryParse(f[0], out day))
                return words;
            days = NpcWorldStore.Today() - day;
            string[] was = f[1].Split(',');
            int[] now = Sides(l);
            for (int i = 0; i < now.Length && i < was.Length; i++)
            {
                int w;
                if (!int.TryParse(was[i], out w))
                    continue;
                if (now[i] - w >= Notable) words.Add(More[i]);
                else if (w - now[i] >= Notable) words.Add(Less[i]);
            }
            return words;
        }

        /// <summary>Their record of themself as lines of plain fact (prompt and bio use the same ones).</summary>
        public static List<string> Record(NpcProfile p)
        {
            var rows = new List<string>();
            LifeState l = NpcSimStore.Life(p);
            int days;
            List<string> changed = Changes(l, out days);
            string since = days <= 0 ? "today" : days == 1 ? "yesterday" : days + " days ago";
            rows.Add(changed.Count > 0 ? "Since " + since + " you have become " + string.Join(", ", changed.ToArray()) + "."
                                       : "You are much the same person you were " + since + ".");
            List<LearnedSkill> skills = NpcSkillShow.Sorted(p);
            var good = new List<string>();
            for (int i = 0; i < skills.Count && good.Count < MaxSkills; i++)
                if (!skills[i].Told)
                    good.Add(skills[i].Name + " (level " + skills[i].Level + (skills[i].Level < skills[i].Peak ? ", was " + skills[i].Peak + " - out of practice" : "") + ")");
            rows.Add(good.Count > 0 ? "What you can do, from your skill book: " + string.Join(", ", good.ToArray()) + "." : "You have no skill worth the name yet.");
            var taught = new List<string>();
            for (int i = l.Lessons.Count - 1; i >= 0 && taught.Count < MaxLessons; i--)
            {
                // Reason: the list also holds tagged working rows ("day|office|rep|40"); a lesson is "day|text".
                string row = l.Lessons[i] ?? "";
                int bar = row.IndexOf('|');
                if (bar > 0 && row.IndexOf('|', bar + 1) < 0)
                    taught.Add(row.Substring(bar + 1).TrimEnd('.'));
            }
            if (taught.Count > 0)
                rows.Add("What life taught you, newest first: " + string.Join("; ", taught.ToArray()) + ".");
            var gaveUp = new List<string>();
            foreach (ActionTemplate h in NpcHabits.Of(p))
                if (h.Avoided() && gaveUp.Count < 2)
                    gaveUp.Add(h.Goal);
            if (gaveUp.Count > 0)
                rows.Add("What you tried and gave up as not working: " + string.Join("; ", gaveUp.ToArray()) + ".");
            int kept = 0, broken = 0;
            string lastBroken = "";
            if (p.Promises != null)
                foreach (NpcPromise pr in p.Promises)
                {
                    if (pr.By != "npc") continue;
                    if (pr.Outcome == NpcOwnWordKeep.Kept) kept++;
                    else if (pr.Outcome == NpcOwnWordKeep.Broken) { broken++; lastBroken = pr.Text; }
                }
            if (kept + broken > 0)
                rows.Add("Your word to the player so far: kept " + kept + ", broken " + broken + (broken > 0 ? " (" + lastBroken + ")" : "") + ".");
            return rows;
        }

        /// <summary>Prompt truth for a question about themself: the record, and only the record.</summary>
        public static string Truth(NpcProfile p, string playerLine)
        {
            if (p == null || string.IsNullOrEmpty(playerLine) || !Asks.IsMatch(playerLine) || NpcLifeStage.IsChild(p))
                return "";
            return "\n(The truth the game knows - your own record of yourself: " + string.Join(" ", Record(p).ToArray()) +
                   " Answer about yourself from this record only, in your own voice and not as a list. " +
                   "What it does not hold, you cannot think of - say so instead of making up a skill, a lesson, a change or a regret. " + NpcBrain.GameTag + ")";
        }

        /// <summary>Rows for the Bio page.</summary>
        public static void BioRows(NpcProfile p, List<string> rows)
        {
            if (p == null || NpcLifeStage.IsChild(p))
                return;
            rows.Add("");
            rows.Add("What they know of themself:");
            foreach (string r in Record(p))
                rows.Add("- " + r.Replace("you have become", "they have become").Replace("You are much the same person you were", "Much the same person as")
                                 .Replace("What you can do", "Can do").Replace("What life taught you", "Life taught them")
                                 .Replace("What you tried and gave up", "Tried and gave up").Replace("Your word to the player", "Their word to you")
                                 .Replace("You have no skill", "Has no skill"));
        }

        /// <summary>Test help ("-talkshot"): the record of the person talked to, then again after a made-up earlier self. Put back after.</summary>
        public static string Test()
        {
            NpcProfile p = NpcSession.Current != null ? NpcSession.Current.Profile : null;
            if (p == null)
                return "nobody";
            LifeState l = NpcSimStore.Life(p);
            string was = l.Was;
            var sb = new StringBuilder();
            sb.Append("as saved: ").Append(string.Join(" ", Record(p).ToArray()));
            try
            {
                int[] s = Sides(l);
                s[0] -= 8; s[10] += 6; s[6] -= 3;
                var parts = new string[s.Length];
                for (int i = 0; i < s.Length; i++)
                    parts[i] = s[i].ToString();
                l.Was = (NpcWorldStore.Today() - 12) + "|" + string.Join(",", parts);
                int days;
                sb.Append(" | against an earlier self 12 days back (courage 8 lower, trust 6 higher, patience 3 lower): ")
                  .Append(string.Join(", ", Changes(l, out days).ToArray())).Append(" (").Append(days).Append(" days)");
                sb.Append(" | asked 'what have you learned?': ").Append(Truth(p, "What have you learned lately?").Length > 0 ? "record given" : "nothing given");
                sb.Append(" | asked 'where is the inn?': ").Append(Truth(p, "Where is the inn?").Length > 0 ? "record given" : "nothing given");
            }
            finally
            {
                l.Was = was;
            }
            return sb.ToString();
        }
    }
}
