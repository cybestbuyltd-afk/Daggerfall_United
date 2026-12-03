// NPC Minds - a child is a child. No adult goal, no secret, no trade, and no invented parents.
// The words are still the child's, except where they would state a life the record does not have.
using System.Text.RegularExpressions;

namespace NpcMinds
{
    public static class NpcChildMind
    {
        static readonly Regex Invented = new Regex(
            @"\b(alone|by myself|take care of myself|my stall|my shop|for sale|a quest|work for you|mother|father|parents|mom|dad|orphaned|happened to (them|my))\b",
            RegexOptions.IgnoreCase);

        /// <summary>Clears the adult life a new profile is given at random. A child keeps an age and a home, and nothing else.</summary>
        public static void Settle(NpcProfile p)
        {
            if (p == null)
                return;
            bool dirty = p.Occupation != "child" || p.Role != "Child" || p.Secret != "" || p.Goal != "play and grow up at home" || p.Gold != 0 || p.HasShop;
            p.Role = "Child";
            p.Occupation = "child";
            p.Goal = "play and grow up at home";
            p.Secret = "";
            p.Gold = 0;
            p.Skill = 0;
            p.HasShop = false;
            string bio = p.Name + " is a child" + (p.Age >= 0 ? " of " + p.Age : "") + " who lives in " + (string.IsNullOrEmpty(p.Town) ? "this town" : p.Town) + ".";
            if (string.IsNullOrEmpty(p.Bio) || p.Bio.IndexOf(" is a child", System.StringComparison.OrdinalIgnoreCase) < 0)
            {
                p.Bio = bio;
                dirty = true;
            }
            if (dirty)
                NpcProfileStore.MarkDirty();
        }

        /// <summary>A child gives no quest, no goods, no gold and does not leave with the player.</summary>
        public static void Strip(NpcProfile p, NpcReply r)
        {
            if (p == null || r == null || !NpcLifeStage.IsChild(p))
                return;
            r.Action = "none";
            r.GiftGold = 0;
            r.Quest = null;
            r.Plan = null;
        }

        static readonly Regex Kin = new Regex(@"\b(mother|father|parents|mom|mum|mama|papa|dad)\b", RegexOptions.IgnoreCase);
        static readonly Regex Unknown = new Regex("don'?t know|do not know|never knew|no mother|no father|no parents", RegexOptions.IgnoreCase);
        // Reason: the same invented lives as before, without the words for parents (those are judged against the record).
        static readonly Regex Life = new Regex(@"\b(alone|by myself|take care of myself|my stall|my shop|for sale|a quest|work for you|orphaned|happened to (them|my))\b", RegexOptions.IgnoreCase);
        const int MaxChars = 220;

        /// <summary>
        /// Takes out of a child's answer only the sentences that state a life the record does not have (living
        /// alone, a stall, a quest, parents nobody recorded, not knowing parents who are recorded). The rest of
        /// what the child said stays. The record's own sentence is used only when nothing is left.
        /// Reason: the whole answer used to be swapped for "I live at home in ... with ..." whenever it ran past
        /// 160 characters or held one such word - a child with recorded parents could not even say "my mother".
        /// </summary>
        public static string Clamp(NpcProfile p, string say)
        {
            if (p == null || !NpcLifeStage.IsChild(p) || string.IsNullOrEmpty(say))
                return say;
            bool named = Parents(p).Length > 0;
            var kept = new System.Text.StringBuilder();
            bool aboutHome = false;
            foreach (string sentence in Regex.Split(say.Trim(), @"(?<=[.!?])\s+"))
            {
                if (sentence.Length == 0)
                    continue;
                bool kin = Kin.IsMatch(sentence);
                // Reason: parents on the record may be spoken of; only denying them, or naming some when none are recorded, is invented.
                bool invented = (kin && (!named || Unknown.IsMatch(sentence))) || Life.IsMatch(sentence);
                if (invented)
                {
                    aboutHome |= kin || Regex.IsMatch(sentence, @"\b(alone|by myself|take care of myself|orphaned)\b", RegexOptions.IgnoreCase);
                    continue;
                }
                // Reason: a child's answer stays short, but it is cut between sentences, not thrown away.
                if (kept.Length > 0 && kept.Length + 1 + sentence.Length > MaxChars)
                    break;
                if (kept.Length > 0)
                    kept.Append(' ');
                kept.Append(kept.Length == 0 ? NpcProfileStore.Clip(sentence, MaxChars) : sentence);
            }
            if (kept.Length > 0)
                return kept.ToString();
            return aboutHome ? HomeLine(p) : "I'm only a child. I don't know about that.";
        }

        /// <summary>Test help ("-talkshot"): what a child's answers become, for a child with and without recorded parents.</summary>
        public static string TestClamp()
        {
            var with = new NpcProfile { Name = "Test Child", Occupation = "child", Town = "Testtown", Relations = new System.Collections.Generic.List<string> { "parent: Anna Test" } };
            var none = new NpcProfile { Name = "Test Child", Occupation = "child", Town = "Testtown", Relations = new System.Collections.Generic.List<string>() };
            string[] says =
            {
                "I like the market. My mother buys bread there.",
                "I saw a big dog by the well today! It ran after the baker.",
                "I don't know my mother. I play by the well.",
                "I live alone and sell apples at my stall.",
            };
            var sb = new System.Text.StringBuilder();
            foreach (string say in says)
                sb.Append("\n  '").Append(say).Append("' -> parents on record: '").Append(Clamp(with, say)).Append("'; none: '").Append(Clamp(none, say)).Append("'");
            return sb.ToString();
        }

        static string HomeLine(NpcProfile p)
        {
            string town = string.IsNullOrEmpty(p.Town) ? "this town" : p.Town;
            string with = Parents(p);
            if (with.Length > 0)
                return "I live at home in " + town + " with " + with + ".";
            return "I live at home in " + town + ".";
        }

        /// <summary>The parents named on this child's record, joined for a spoken line. Empty when none are recorded.</summary>
        public static string Parents(NpcProfile p)
        {
            if (p == null || p.Relations == null)
                return "";
            string names = "";
            foreach (string r in p.Relations)
            {
                if (r == null || !r.StartsWith("parent: ", System.StringComparison.OrdinalIgnoreCase))
                    continue;
                string name = r.Substring(8).Trim();
                if (name.Length == 0)
                    continue;
                names = names.Length == 0 ? name : names + " and " + name;
            }
            return names;
        }
    }
}
