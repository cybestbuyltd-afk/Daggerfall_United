// NPC Minds - a person's own word to the player has an end, and they learn from it.
// KEPT: only by something that really happened - a plan of theirs about it ended well, or the game really moved the
// promised thing (an item, gold) into the player's hands. Never by the AI saying so.
// BROKEN: the day came and went, the player met them again, and nothing was done.
// LAPSED: the player never came back for it, or called the plan off - nobody is blamed.
// What they take from it: a memory and a lesson in their own name, how reliable they are (the same number other
// townspeople weigh before making a contract with them), a little honesty, how they see themself, and what the next
// prompts tell them - to own a broken word and to promise only what they can begin.
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcOwnWordKeep
    {
        public const string Kept = "kept", Broken = "broken", Lapsed = "lapsed";
        const int Grace = 1, LapseDays = 14, ShowBrokenDays = 30, ShowKeptDays = 7, KeptReliable = 4, BrokenReliable = -6;
        const string OfMyWord = "a person of my word";
        static bool testing; // Reason: the self-check must not write into the player's notebook.

        // Words that say nothing about WHAT was promised - they never tie a promise to a plan or a thing.
        static readonly HashSet<string> Empty = new HashSet<string>
        {
            "bring", "bringing", "fetch", "make", "brew", "prepare", "bake", "cook", "deliver", "gather", "mend", "repair", "lend",
            "have", "ready", "some", "with", "your", "that", "this", "them", "they", "then", "will", "from", "here", "there",
            "stranger", "player", "tomorrow", "tonight", "today", "soon", "when", "what", "need", "want", "back", "more", "just",
        };
        static readonly string[] GoldWords = { "gold", "coin", "septim", "pay", "lend", "loan", "wage", "reward" };

        /// <summary>The game really moved a thing (or "gold") from this person to the player: a promise about it is kept.</summary>
        public static void Gave(NpcProfile p, string what)
        {
            if (p == null || string.IsNullOrEmpty(what) || p.Promises == null)
                return;
            NpcPromise pr = Match(p, what, what == "gold");
            if (pr != null)
                Keep(p, pr);
        }

        /// <summary>A plan of theirs ended: done keeps the word it was about; called off by the player lets it lapse.</summary>
        public static void PlanEnded(ActivePlan plan, bool success, bool calledOff)
        {
            NpcProfile p = plan != null ? NpcProfileStore.FindByKey(plan.OwnerKey) : null;
            if (p == null || p.Promises == null || (!success && !calledOff))
                return;
            NpcPromise pr = Match(p, plan.Goal + " " + plan.Situation, false);
            if (pr == null)
                return;
            if (success)
                Keep(p, pr);
            else
                Lapse(p, pr, "The stranger called it off, so my word about it is void: " + pr.Text + ".");
        }

        /// <summary>Once a day, for one open promise of theirs.</summary>
        public static void Due(NpcProfile p, NpcPromise pr, int today)
        {
            if (p == null || pr == null || pr.Done || pr.By != "npc" || today <= pr.DueDay + Grace)
                return;
            // Reason: a thing promised to the player can only be handed to the player. Somebody the player never came
            // back to did not break their word; they are blamed only after a meeting in which they could have kept it.
            if (p.LastMetDay > pr.Day && p.Status != "dead")
                Break(p, pr, today);
            else if (today > pr.DueDay + LapseDays)
                Lapse(p, pr, "The stranger never came back for what I promised: " + pr.Text + ".");
        }

        static void Keep(NpcProfile p, NpcPromise pr)
        {
            Close(pr, Kept);
            LifeState l = NpcSimStore.Life(p);
            NpcProfileStore.AddMemory(p, "I kept my word to the stranger: " + pr.Text + ".");
            NpcSimStore.Lesson(l, "I did what I said I would (" + NpcProfileStore.Clip(pr.Text, 60) + ") - a kept word makes the next one easier to believe.");
            Reliable(l, KeptReliable);
            NpcTraits.Shape(p, "honesty", 1, null);
            NpcFeelings.Feel(p, 8, 0, 0, 0, 0, "I kept my word");
            Image(p, 5);
            if (!testing) NpcNotes.Add("Promise kept", p.Name, p.Name + " kept their word to you: " + pr.Text + ".");
            NpcProfileStore.MarkDirty();
            NpcSimStore.MarkDirty();
        }

        static void Break(NpcProfile p, NpcPromise pr, int today)
        {
            Close(pr, Broken);
            LifeState l = NpcSimStore.Life(p);
            NpcProfileStore.AddMemory(p, "I did not keep my word to the stranger: " + pr.Text + ".");
            NpcSimStore.Lesson(l, "I gave my word (" + NpcProfileStore.Clip(pr.Text, 60) + ") and did not keep it - promise only what I can begin the same day.");
            Reliable(l, BrokenReliable);
            NpcTraits.Shape(p, "honesty", -2, null);
            NpcFeelings.Feel(p, -6, 0, 0, 10, 0, "I broke my word");
            Image(p, -8);
            if (!testing) NpcNotes.Add("Promise broken", p.Name, p.Name + " did not keep their word to you: " + pr.Text + ".");
            NpcProfileStore.MarkDirty();
            NpcSimStore.MarkDirty();
        }

        static void Lapse(NpcProfile p, NpcPromise pr, string memory)
        {
            Close(pr, Lapsed);
            NpcProfileStore.AddMemory(p, memory);
            NpcProfileStore.MarkDirty();
        }

        static void Close(NpcPromise pr, string outcome)
        {
            pr.Done = true;
            pr.Outcome = outcome;
            pr.DoneDay = NpcProfileStore.CurrentDay();
        }

        static void Reliable(LifeState l, int delta)
        {
            // Reason: zero or less means "never rated" (see NpcContract) - they start from the middle.
            l.Reliable = Mathf.Clamp((l.Reliable > 0 ? l.Reliable : 50) + delta, 1, 100);
        }

        /// <summary>Somebody who sees themself as "a person of my word" holds that more or less strongly.</summary>
        static void Image(NpcProfile p, int delta)
        {
            int cur = NpcSelfImage.Strength(p, OfMyWord);
            if (cur > 0)
                NpcSelfImage.Set(p, OfMyWord, Mathf.Clamp(cur + delta, 1, 100));
        }

        /// <summary>How many times they broke their word to the player in the last weeks.</summary>
        public static int BrokenLately(NpcProfile p, int today)
        {
            int n = 0;
            if (p != null && p.Promises != null)
                foreach (NpcPromise pr in p.Promises)
                    if (pr.By == "npc" && pr.Outcome == Broken && today - pr.DoneDay <= ShowBrokenDays)
                        n++;
            return n;
        }

        /// <summary>Prompt lines: their own word kept or broken lately (true records), and what follows from it.</summary>
        public static void Describe(StringBuilder sb, NpcProfile p, int today)
        {
            if (p.Promises == null)
                return;
            int broken = 0;
            foreach (NpcPromise pr in p.Promises)
            {
                if (pr.By != "npc" || !pr.Done)
                    continue;
                int ago = today - pr.DoneDay;
                if (pr.Outcome == Broken && ago <= ShowBrokenDays)
                {
                    broken++;
                    sb.Append("You did NOT keep your word to the player: ").Append(pr.Text).Append(" (").Append(Ago(ago))
                      .Append("). That is true. Own it and say you are sorry when you next speak of it; never claim you did it and never blame them.\n");
                }
                else if (pr.Outcome == Kept && ago <= ShowKeptDays)
                    sb.Append("You kept your word to the player: ").Append(pr.Text).Append(" (").Append(Ago(ago)).Append("). That is true and it is DONE: it is already in their hands and you owe it no more. Never offer it, promise it or hand it over again as if it were still owed.\n");
            }
            // Reason: this is what they took from it - the next promise is made more carefully, in their own voice.
            if (broken > 0)
                sb.Append("Because you broke your word, you now promise only what you can begin today (put it in plan or hand it over now). ")
                  .Append("If you cannot, say honestly that you will not promise it.\n");
        }

        static string Ago(int days)
        {
            return days <= 0 ? "today" : days == 1 ? "yesterday" : days + " days ago";
        }

        /// <summary>The open promise of theirs that shares the most telling words with the text, or null.</summary>
        static NpcPromise Match(NpcProfile p, string text, bool gold)
        {
            HashSet<string> words = Telling(text);
            NpcPromise best = null;
            int bestScore = 0;
            foreach (NpcPromise pr in p.Promises)
            {
                if (pr.Done || pr.By != "npc")
                    continue;
                int score = 0;
                if (gold)
                {
                    string t = pr.Text.ToLowerInvariant();
                    foreach (string g in GoldWords)
                        if (t.Contains(g)) { score = 1; break; }
                }
                else
                    foreach (string w in Telling(pr.Text + " " + pr.Ready))
                        if (words.Contains(w))
                            score++;
                if (score > bestScore)
                {
                    best = pr;
                    bestScore = score;
                }
            }
            return best;
        }

        /// <summary>The words of a text that name a thing or a place ("herbs" and "herb" are one word).</summary>
        static HashSet<string> Telling(string text)
        {
            var set = new HashSet<string>();
            foreach (string raw in (text ?? "").ToLowerInvariant().Split(' ', ',', '.', ';', ':', '!', '?', '(', ')', '\'', '"', '-'))
            {
                if (raw.Length < 4 || Empty.Contains(raw))
                    continue;
                set.Add(raw.EndsWith("s") && raw.Length > 4 ? raw.Substring(0, raw.Length - 1) : raw);
            }
            return set;
        }

        /// <summary>
        /// Test help ("-talkshot"), on the person talked to: one promise kept by a real handover, one broken after a
        /// meeting, one lapsed because nobody came back. Everything it changes is put back. Returns what happened.
        /// </summary>
        public static string Test()
        {
            NpcProfile p = NpcSession.Current != null ? NpcSession.Current.Profile : null;
            if (p == null)
                return "nobody";
            LifeState l = NpcSimStore.Life(p);
            int today = NpcProfileStore.CurrentDay();
            var promises = new List<NpcPromise>(p.Promises);
            var memories = new List<string>(p.Memories);
            var records = new List<MemoryRecord>(p.MemoryRecords);
            testing = true;
            var lessons = new List<string>(l.Lessons);
            var image = new List<string>(l.SelfImage ?? new List<string>());
            int reliable = l.Reliable, honesty = l.Honesty, joy = p.Joy, sad = p.Sadness, met = p.LastMetDay;
            var sb = new StringBuilder();
            try
            {
                p.Promises.Clear();
                l.Reliable = 50;
                var a = new NpcPromise { By = "npc", Text = "bring some clover tomorrow", Day = today, DueDay = today + 3 };
                var b = new NpcPromise { By = "npc", Text = "make you a salve", Day = today - 6, DueDay = today - 3 };
                var c = new NpcPromise { By = "npc", Text = "mend your cloak", Day = today - 20, DueDay = today - 17 };
                p.Promises.Add(a); p.Promises.Add(b); p.Promises.Add(c);
                Gave(p, "Clover");
                sb.Append("handover of Clover -> ").Append(a.Outcome).Append(", reliable ").Append(l.Reliable);
                p.LastMetDay = today - 30;
                Due(p, b, today);
                sb.Append("; overdue, not met since -> ").Append(b.Done ? b.Outcome : "still open");
                Due(p, c, today);
                sb.Append("; long overdue, not met since -> ").Append(c.Outcome);
                p.LastMetDay = today;
                Due(p, b, today);
                sb.Append("; overdue, met again -> ").Append(b.Outcome).Append(", reliable ").Append(l.Reliable)
                  .Append(", broken lately ").Append(BrokenLately(p, today));
                sb.Append("; newest lesson: ").Append(l.Lessons.Count > 0 ? l.Lessons[l.Lessons.Count - 1] : "(none)");
                var prompt = new StringBuilder();
                Describe(prompt, p, today);
                sb.Append(" | prompt: ").Append(prompt.ToString().Replace('\n', ' '));
            }
            finally
            {
                p.Promises.Clear(); p.Promises.AddRange(promises);
                testing = false;
                p.Memories.Clear(); p.Memories.AddRange(memories);
                p.MemoryRecords.Clear(); p.MemoryRecords.AddRange(records);
                l.Lessons.Clear(); l.Lessons.AddRange(lessons);
                l.SelfImage = image;
                l.Reliable = reliable; l.Honesty = honesty; p.Joy = joy; p.Sadness = sad; p.LastMetDay = met;
            }
            return sb.ToString();
        }
    }
}
