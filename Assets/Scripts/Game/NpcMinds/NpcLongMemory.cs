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
            NpcSelfCorrect.Describe(sb, p);
            NpcOwnWordKeep.Describe(sb, p, today);
            NpcOwnWordDeed.Describe(sb, p);
            NpcReward.Describe(sb, p);
            if (lines.Count == 0)
                return;
            sb.Append("Open promises between you:\n");
            foreach (string l in lines)
                sb.Append("- ").Append(l).Append('\n');
            // Reason: a herbalist who had said she would bring the herbs told the player "don't forget about those herbs"
            // and then blamed them for coming without - whose task a promise is must be said, not left to the chat lines.
            sb.Append("A promise marked \"You promised\" is YOUR task: never ask the player to do it, never remind them of it as theirs, never blame them for it. ")
              .Append("A promise marked \"The player promised\" is theirs. If they say you mixed this up, check this list and own it.\n");
        }

        public static void Rules(StringBuilder sb)
        {
            sb.Append("promise: when the player promises you something (\"I will bring you...\", \"I will pay you back\") set by \"player\"; ")
              .Append("when YOU say you will bring, fetch, make, pay or do something for them later, ALWAYS set by \"me\"; text = the promise in a few words, days = when it should be done. Else leave text empty.\n");
            sb.Append("promise_done: leave this empty when the player only says they did the task. A claim is not the deed. ")
              .Append("Never thank them, never say the task is finished or broken, and never say you are giving the reward, until a game note says the deed happened. ")
              .Append("When it has, say the reward is on the list for them to take. You do not put it in their hands yourself.\n");
        }

        /// <summary>New and fulfilled promises from the reply.</summary>
        public static void Apply(NpcProfile p, NpcReply r)
        {
            if (!string.IsNullOrEmpty(r.PromiseText) && (r.PromiseBy == "player" || r.PromiseBy == "me"))
                AddPromise(p, r.PromiseBy == "me" ? "npc" : "player", r.PromiseText, r.PromiseDays);
            // Reason: the AI often says "I'll bring the herbs" and leaves the promise field empty; her own words are the record.
            else
                NpcOwnWord.Note(p, r);
            // Reason: only a real deed (KeptByDeed) earns the reward; the AI saying "kept" just closes the promise.
            // Reason: the player's word neither finishes nor breaks a task. Only a deed does (KeptByDeed, a finished step).
            if (!string.IsNullOrEmpty(r.PromiseDone))
                NpcReward.Heard(p, r);
        }

        public static void AddPromise(NpcProfile p, string by, string text, int days)
        {
            string clipped = NpcProfileStore.Clip(text, 120);
            foreach (NpcPromise pr in p.Promises)
                if (!pr.Done && string.Equals(pr.Text, clipped, System.StringComparison.OrdinalIgnoreCase))
                    return;
            // Reason: the same promise in other words ("I'll try to bring you clover" / "bring a handful of clover") was listed twice.
            if (NpcOwnWord.Known(p, clipped, by))
                return;
            int today = NpcProfileStore.CurrentDay();
            p.Promises.Add(new NpcPromise { By = by, Text = clipped, Day = today, DueDay = today + Mathf.Clamp(days <= 0 ? DefaultDays : days, 1, 60) });
            p.Promises.RemoveAll(x => x.Done && today - x.DueDay > 30);
            while (p.Promises.Count > MaxOpen)
                p.Promises.RemoveAt(0);
            NpcProfileStore.AddMemory(p, by == "npc" ? "I promised the stranger: " + clipped + "." : "The stranger promised me: " + clipped + ".");
            if (by == "npc")
                NpcReward.FromPromise(p, clipped);
        }

        /// <summary>A real deed (an item really handed over) keeps the open promise it matches.</summary>
        public static void KeptByDeed(NpcProfile p, string what)
        {
            if (Best(p, what) != null)
            {
                Resolve(p, what, true);
                NpcReward.Earn(p, what);
            }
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
                NpcTreatment.Note(p, NpcTreatment.KeptWord, 12, "kept their word to you: " + match.Text);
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
            NpcTreatment.Note(p, NpcTreatment.BrokeWord, -12, "broke their promise to you: " + pr.Text);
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
                    // Reason: the person's own promise has no deed that closes it; long past its day it stops being repeated.
                    // It is broken only after a meeting in which it could have been kept, else it lapses (NpcOwnWordKeep).
                    else if (!pr.Done && pr.By == "npc")
                    {
                        NpcOwnWordDeed.Day(p, pr, today);
                        NpcOwnWordKeep.Due(p, pr, today);
                    }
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
