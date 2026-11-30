// NPC Minds - long memory: after a real conversation the NPC writes, in their own words, what they
// remember of their whole history with the player (so weeks-old talks are not lost when chat lines
// roll off), and promises made by either side are tracked - kept ones build trust, broken ones hurt.
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcLongMemory
    {
        const int MinChatForStory = 4, StoryMax = 700, MaxOpen = 6, DefaultDays = 7, GraceDays = 1;
        const int KeptOpinion = 12, BrokenOpinion = -10;

        static bool summarizing;

        public static void Reset()
        {
            summarizing = false;
        }

        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            if (!string.IsNullOrEmpty(p.Story))
                sb.Append("What you remember of your whole history with the player (your own words): ").Append(p.Story).Append('\n');

            int today = NpcProfileStore.CurrentDay();
            var lines = new List<string>();
            foreach (NpcPromise pr in p.Promises)
            {
                if (pr.Done)
                    continue;
                string when = pr.DueDay < today ? "overdue by " + (today - pr.DueDay) + " day(s)"
                            : pr.DueDay == today ? "due today" : "due in " + (pr.DueDay - today) + " day(s)";
                lines.Add((pr.By == "npc" ? "You promised the player: " : "The player promised you: ") + pr.Text + " (" + when + ")");
            }
            if (lines.Count == 0)
                return;
            sb.Append("Open promises between you:\n");
            foreach (string l in lines)
                sb.Append("- ").Append(l).Append('\n');
        }

        public static void Rules(StringBuilder sb)
        {
            sb.Append("promise: when the player promises you something (\"I will bring you...\", \"I will pay you back\") set by \"player\"; ")
              .Append("when you promise them something set by \"me\"; text = the promise in a few words, days = when it should be done. Else leave text empty.\n");
            sb.Append("promise_done: when the player shows they kept a promise (or admits failing it), text = which one, kept = true/false. ")
              .Append("An item is only handed over when the game says so in \"(The truth the game knows: ...)\"; if it says nothing changed hands, ")
              .Append("the promise is NOT kept - never thank them for it.\n");
        }

        /// <summary>New and fulfilled promises from the reply.</summary>
        public static void Apply(NpcProfile p, NpcReply r)
        {
            if (!string.IsNullOrEmpty(r.PromiseText) && (r.PromiseBy == "player" || r.PromiseBy == "me"))
                AddPromise(p, r.PromiseBy == "me" ? "npc" : "player", r.PromiseText, r.PromiseDays);
            // Reason: only a real deed (KeptByDeed) earns the reward; the AI saying "kept" just closes the promise.
            if (!string.IsNullOrEmpty(r.PromiseDone))
            {
                if (r.PromiseKept)
                    Close(p, r.PromiseDone);
                else
                    Resolve(p, r.PromiseDone, false);
            }
        }

        static void AddPromise(NpcProfile p, string by, string text, int days)
        {
            string clipped = NpcProfileStore.Clip(text, 120);
            foreach (NpcPromise pr in p.Promises)
                if (!pr.Done && string.Equals(pr.Text, clipped, System.StringComparison.OrdinalIgnoreCase))
                    return;
            int today = NpcProfileStore.CurrentDay();
            p.Promises.Add(new NpcPromise { By = by, Text = clipped, Day = today, DueDay = today + Mathf.Clamp(days <= 0 ? DefaultDays : days, 1, 60) });
            p.Promises.RemoveAll(x => x.Done && today - x.DueDay > 30);
            while (p.Promises.Count > MaxOpen)
                p.Promises.RemoveAt(0);
            NpcProfileStore.AddMemory(p, by == "npc" ? "I promised the stranger: " + clipped + "." : "The stranger promised me: " + clipped + ".");
        }

        /// <summary>A real deed (an item really handed over) keeps the open promise it matches.</summary>
        public static void KeptByDeed(NpcProfile p, string what)
        {
            if (Best(p, what) != null)
                Resolve(p, what, true);
        }

        static void Resolve(NpcProfile p, string text, bool kept)
        {
            NpcPromise match = Best(p, text);
            if (match == null)
                return;
            match.Done = true;
            TownState town = NpcWorldStore.Town(p.Region, p.Town);
            if (kept)
            {
                p.Disposition = Mathf.Clamp(p.Disposition + KeptOpinion, -100, 100);
                NpcProfileStore.AddMemory(p, "The stranger kept their word: " + match.Text + ".");
                NpcWorldStore.AddGossip(town, p.Name + " says the stranger keeps their word.", 2);
                NpcFeelings.Feel(p, 15, 0, 0, 0, 0, "the stranger kept a promise");
            }
            else
            {
                Broken(p, match, town);
            }
        }

        static void Close(NpcProfile p, string text)
        {
            NpcPromise match = Best(p, text);
            if (match == null)
                return;
            match.Done = true;
            NpcProfileStore.AddMemory(p, "The stranger says they did what they promised: " + match.Text + ".");
        }

        static void Broken(NpcProfile p, NpcPromise pr, TownState town)
        {
            pr.Done = true;
            p.Disposition = Mathf.Clamp(p.Disposition + BrokenOpinion, -100, 100);
            NpcProfileStore.AddMemory(p, "The stranger broke their promise: " + pr.Text + ".");
            NpcWorldStore.AddGossip(town, p.Name + " complains the stranger's promises are worth nothing.", -3);
            NpcFeelings.Feel(p, 0, 12, 0, 8, 0, "the stranger broke a promise");
        }

        /// <summary>The open player promise sharing the most words with the text, or null if none shares a word.</summary>
        static NpcPromise Best(NpcProfile p, string text)
        {
            string[] words = text.ToLowerInvariant().Split(' ', ',', '.');
            NpcPromise best = null;
            int bestScore = 0;
            foreach (NpcPromise pr in p.Promises)
            {
                if (pr.Done || pr.By != "player")
                    continue;
                string t = pr.Text.ToLowerInvariant();
                int score = 0;
                foreach (string w in words)
                    if (w.Length > 3 && t.Contains(w))
                        score++;
                if (score > bestScore)
                {
                    best = pr;
                    bestScore = score;
                }
            }
            return best;
        }

        /// <summary>Once a day, for everyone: promises left overdue past a day of grace count as broken.</summary>
        public static void Daily(int today)
        {
            foreach (NpcProfile p in NpcProfileStore.All())
            {
                foreach (NpcPromise pr in p.Promises)
                {
                    if (!pr.Done && pr.By == "player" && today > pr.DueDay + GraceDays && p.Status != "dead")
                        Broken(p, pr, NpcWorldStore.Town(p.Region, p.Town));
                }
            }
        }

        /// <summary>After a talk: the NPC rewrites their memory of the player in a few sentences (background AI call).</summary>
        public static void Summarize(NpcProfile p)
        {
            NpcMindsSettings s = NpcMindsConfig.Settings;
            if (summarizing || p == null || p.Chat.Count < MinChatForStory || !s.AiEnabled || !NpcMindsConfig.HasKey || NpcMindsMod.Instance == null)
                return;
            summarizing = true;
            var sb = new StringBuilder();
            sb.Append("You are ").Append(p.Name).Append(", ").Append(p.Personality).Append(", in ").Append(p.Town)
              .Append(" (The Elder Scrolls II: Daggerfall). Rewrite your private memory of the stranger you keep meeting. ")
              .Append("Keep everything important from your old memory and add what happened now: what they did and said, promises, ")
              .Append("how they made you feel, how your opinion changed. First person, plain prose, at most 90 words. No JSON, no lists.\n")
              // Reason: Edworyan wrote he met the player at the Temple and took a vial though neither ever went - talk alone invented it.
              .Append("Truth: only write what really happened. Notes and completed deeds are facts. An invitation or plan to meet is only a plan - ")
              .Append("say you agreed to meet, never that you already met there, went somewhere, or received an item unless a note says so ")
              .Append("(e.g. \"The stranger kept our meeting\", \"I did it:\"). Drop any old memory that invents a meeting or gift that never happened.\n\n");
            sb.Append("Your old memory: ").Append(string.IsNullOrEmpty(p.Story) ? "(none yet)" : p.Story).Append("\n");
            sb.Append("Your opinion of them now: ").Append(p.Disposition).Append(" (-100..100).\n");
            WorldState w = NpcWorldStore.World;
            if (w.DateKey == p.Key && !w.DateMet)
                sb.Append("You agreed to meet them at ").Append(w.DatePlace).Append(" but that meeting has NOT happened yet.\n");
            sb.Append("Your notes:\n");
            foreach (string m in p.Memories)
                sb.Append("- ").Append(m).Append('\n');
            sb.Append("The latest conversation:\n");
            foreach (string c in p.Chat)
                sb.Append(c).Append('\n');

            var messages = new List<string[]>
            {
                new[] { "system", sb.ToString() },
                new[] { "user", "(Write your updated memory now.)" },
            };
            string key = p.Key;
            NpcMindsMod.Instance.StartCoroutine(LlmClient.SendBackground(messages,
                text =>
                {
                    summarizing = false;
                    NpcProfile target = NpcProfileStore.FindByKey(key);
                    string story = (text ?? "").Trim().Trim('"', '`');
                    if (target == null || story.Length < 20 || story[0] == (char)123)
                        return;
                    target.Story = NpcProfileStore.Clip(story.Replace('\n', ' '), StoryMax);
                    NpcProfileStore.MarkDirty();
                },
                err =>
                {
                    summarizing = false;
                    Debug.LogWarning("NPC Minds memory summary: " + err);
                }));
        }
    }
}
