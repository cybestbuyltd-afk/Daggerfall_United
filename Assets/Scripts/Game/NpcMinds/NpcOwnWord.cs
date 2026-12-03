// NPC Minds - a person's own word. When somebody says in their reply that THEY will bring, fetch, make or pay
// something later and the AI left the promise field empty, the game writes the promise down from the spoken words,
// under their name. The next prompts then list it as "You promised the player: ...", so the person does not later
// hand their own task to the player ("don't forget about those herbs") or blame them for it.
// Truth: only words the person really said are recorded; nothing is invented and nothing counts as done by it.
using System.Text.RegularExpressions;

namespace NpcMinds
{
    public static class NpcOwnWord
    {
        const int MaxText = 90, Days = 3;

        // Reason: only deeds that leave something owed (a thing brought, made, paid) - "I'll tell you", "I'll see you
        // then", "I'll make sure", "I'll pay attention" are talk, not a promise worth keeping on the list.
        static readonly Regex Will = new Regex(
            @"\bI(?:'ll|\s+will|\s+shall|\s+am\s+going\s+to|'m\s+going\s+to|'m\s+gonna|\s+promise\s+to|'m|\s+am)\s+(?:be\s+sure\s+to\s+|gladly\s+|surely\s+|certainly\s+)?" +
            @"((?:bring(?:ing)?|fetch(?:ing)?|make(?!\s+(?:sure|certain|do|it\s+up|time|my\s+way))|brew|prepare|bake|cook|deliver|gather|have\s+(?:it|them|that|those|the\s+\w+|your\s+\w+)\s+ready|mend|repair|lend|pay(?!\s+(?:attention|heed|mind|no)))\b[^.!?;\u2014\n]*)",
            RegexOptions.IgnoreCase);
        static readonly Regex Lead = new Regex(@"^(bringing|fetching)\b", RegexOptions.IgnoreCase);

        /// <summary>Writes the promise the person spoke in this reply, if any. Called when the AI named no promise itself.</summary>
        public static void Note(NpcProfile p, NpcReply r)
        {
            // Reason: a child promises nothing binding. A deed also put in a plan is still their word - the plan's
            // end keeps it (NpcOwnWordKeep.PlanEnded).
            if (p == null || r == null || !r.FromAi || string.IsNullOrEmpty(r.Say) || NpcLifeStage.IsChild(p))
                return;
            string text = Spoken(r.Say);
            if (text.Length == 0 || Known(p, text) || HandsNow(r))
                return;
            NpcLongMemory.AddPromise(p, "npc", text, Days);
        }

        static readonly Regex Now = new Regex(@"\b(here\s+you\s+go|here\s+(it|they)\s+(is|are)|here('s|\s+is|\s+are)\b|take\s+(this|these|it|them))", RegexOptions.IgnoreCase);

        /// <summary>The reply does the deed in the same breath ("I'll give you 5 gold - here") - nothing is left owed.</summary>
        static bool HandsNow(NpcReply r)
        {
            return r.GiftGold > 0 || r.Action == "gift" || r.Action == "give_item" || Now.IsMatch(r.Say ?? "");
        }

        /// <summary>The promise in the spoken line ("bring some herbs to the gathering"), or "".</summary>
        public static string Spoken(string say)
        {
            string line = (say ?? "").Replace('\u2019', '\'');
            Match m = Will.Match(line);
            if (!m.Success)
                return "";
            // Reason: "Shall I bring the herbs?" style lines end in a question - an offer, not a promise.
            int end = m.Index + m.Length;
            if (end < line.Length && line[end] == '?')
                return "";
            string text = m.Groups[1].Value.Trim().TrimEnd(',', ' ');
            // Reason: "I'm bringing herbs" is listed as "bring herbs", like the other promises.
            text = Lead.Replace(text, x => x.Value.ToLowerInvariant().StartsWith("b") ? "bring" : "fetch");
            // Reason: a bare verb ("I'll bring") names nothing that could be kept.
            if (text.IndexOf(' ') < 0)
                return "";
            return NpcProfileStore.Clip(text, MaxText);
        }

        /// <summary>An open promise of that side already says this (shares two longer words, or its only one).</summary>
        public static bool Known(NpcProfile p, string text, string by = "npc")
        {
            string[] words = text.ToLowerInvariant().Split(' ', ',');
            foreach (NpcPromise pr in p.Promises)
            {
                if (pr.Done || pr.By != by)
                    continue;
                string t = pr.Text.ToLowerInvariant();
                int shared = 0, longer = 0;
                foreach (string w in words)
                {
                    if (w.Length <= 3)
                        continue;
                    longer++;
                    if (t.Contains(w))
                        shared++;
                }
                if (shared >= 2 || (longer <= 2 && shared >= 1))
                    return true;
            }
            return false;
        }

        /// <summary>Test help ("-talkshot"): opinion, open promises and the newest memory of the person talked to.</summary>
        public static string State()
        {
            NpcProfile p = NpcSession.Current != null ? NpcSession.Current.Profile : null;
            if (p == null)
                return "nobody";
            var sb = new System.Text.StringBuilder();
            sb.Append("opinion ").Append(p.Disposition).Append("; promises:");
            foreach (NpcPromise pr in p.Promises)
                if (!pr.Done)
                    sb.Append(" [").Append(pr.By).Append(": ").Append(pr.Text).Append("]");
            sb.Append("; newest memory: ").Append(p.Memories.Count > 0 ? p.Memories[p.Memories.Count - 1] : "(none)");
            return sb.ToString();
        }

        /// <summary>Test help ("-talkshot"): a spoken promise goes through the real reply path; returns what the next prompt will say.</summary>
        public static string TestKeep(string say)
        {
            NpcProfile p = NpcSession.Current != null ? NpcSession.Current.Profile : null;
            if (p == null)
                return "nobody";
            NpcLongMemory.Apply(p, new NpcReply { FromAi = true, Say = say });
            var sb = new System.Text.StringBuilder();
            NpcLongMemory.Describe(sb, p);
            string all = sb.ToString();
            int at = all.IndexOf("Open promises");
            return State() + " | prompt: " + (at >= 0 ? all.Substring(at).Replace('\n', ' ') : "(no promise lines)");
        }

        /// <summary>Test help ("-talkshot"): how some spoken lines are read.</summary>
        public static string Test()
        {
            string[] lines =
            {
                "Aye, I'll bring some herbs to share at the gathering tonight.",
                "I'm bringing herbs as a gesture of goodwill.",
                "I will make you a salve by tomorrow.",
                "Tell me how many and I'll have them ready for you tomorrow.",
                "I'll make sure everyone hears of it.",
                "I'll see you at 18:00 then!",
                "Shall I say I'll bring the herbs?",
                "And don't forget about those herbs!",
            };
            var sb = new System.Text.StringBuilder();
            foreach (string line in lines)
            {
                string t = Spoken(line);
                sb.Append("\n  ").Append(t.Length > 0 ? "PROMISE [" + t + "]" : "no promise").Append(": ").Append(line);
            }
            return sb.ToString();
        }
    }
}
