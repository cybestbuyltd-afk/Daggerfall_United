// NPC Minds - the story book. Every day of play becomes a chapter of the player's own book, written from what really
// happened (town journals, deeds, plans, crimes) - by the AI as prose, or as a plain chronicle without it.
// Read it from the journal (J > "Your story book").
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public class BookChapter
    {
        public int Day;
        public string Title = "";
        public string Text = "";
        public bool FromAi;
        public int Events;            // how many events it was written from; rewritten when more happened that day
    }

    public static class NpcStoryBook
    {
        const int MaxEvents = 70, Backfill = 6;

        static readonly Queue<int> pending = new Queue<int>();
        static bool writing;
        static float nextTry;

        public static List<BookChapter> Chapters
        {
            get
            {
                WorldState w = NpcWorldStore.World;
                if (w.Book == null) w.Book = new List<BookChapter>();
                return w.Book;
            }
        }

        /// <summary>On a new day: queue the finished days that have no (complete) chapter yet.</summary>
        public static void Daily(int today)
        {
            WorldState w = NpcWorldStore.World;
            int from = Mathf.Max(w.BookDay + 1, today - Backfill);
            for (int d = from; d < today; d++)
                Queue(d);
            w.BookDay = today - 1;
        }

        /// <summary>Asks for this day's chapter to be written, or rewritten when more happened since.</summary>
        public static void Queue(int day)
        {
            BookChapter old = Chapters.Find(c => c.Day == day);
            int count = Events(day).Count;
            if (count == 0 || (old != null && old.Events >= count) || pending.Contains(day))
                return;
            pending.Enqueue(day);
        }

        public static bool Busy { get { return writing || pending.Count > 0; } }

        public static void Tick()
        {
            if (writing || pending.Count == 0 || Time.realtimeSinceStartup < nextTry)
                return;
            nextTry = Time.realtimeSinceStartup + 3f;
            int day = pending.Dequeue();
            List<string> events = Events(day);
            if (events.Count == 0)
                return;
            NpcMindsSettings s = NpcMindsConfig.Settings;
            if (!s.AiEnabled || !NpcMindsConfig.HasKey || NpcMindsMod.Instance == null)
            {
                Store(day, events, OfflineTitle(day), Chronicle(events), false);
                return;
            }
            writing = true;
            var messages = new List<string[]> { new[] { "system", Prompt(day, events) }, new[] { "user", "(Write the chapter now.)" } };
            NpcMindsMod.Instance.StartCoroutine(LlmClient.SendBackground(messages,
                text =>
                {
                    writing = false;
                    string title, body;
                    if (Split(text, out title, out body))
                        Store(day, events, title, body, true);
                    else
                        Store(day, events, OfflineTitle(day), Chronicle(events), false);
                },
                err =>
                {
                    writing = false;
                    Debug.LogWarning("NPC Minds story book: " + err);
                    Store(day, events, OfflineTitle(day), Chronicle(events), false);
                }));
        }

        public static void Reset()
        {
            pending.Clear();
            writing = false;
        }

        /// <summary>
        /// Everything that happened on this day, in order: the story log (journals, deeds, talks, travel, notes).
        /// Days from before the log existed fall back to the town journals and deeds.
        /// </summary>
        public static List<string> Events(int day)
        {
            var list = new List<string>();
            if (NpcStoryLog.Has(day))
            {
                List<LogEntry> log = NpcStoryLog.For(day);
                // Reason: on a very busy day, what the player lived through beats what towns did while they were away.
                if (log.Count > MaxEvents)
                    log.RemoveAll(e => e.Minute < 0 && e.Kind == "town");
                foreach (LogEntry e in log)
                    if (list.Count < MaxEvents)
                        list.Add(NpcProfileStore.Clip(NpcDays.Untagged(NpcStoryLog.StoryLine(e)), 420));
                return list;
            }
            WorldState w = NpcWorldStore.World;
            foreach (TownState t in w.Towns)
                foreach (string e in t.Journal)
                    if (NpcTownJournal.Day(e) == day && list.Count < MaxEvents)
                        list.Add("[" + t.Town + "] " + NpcProfileStore.Clip(NpcTownJournal.Text(e), 220));
            string prefix = "Day " + day + ": ";
            foreach (string d in w.Deeds)
                if (d.StartsWith(prefix) && list.Count < MaxEvents)
                    list.Add("[deed] The stranger " + NpcProfileStore.Clip(d.Substring(prefix.Length), 200));
            return list;
        }

        static string Prompt(int day, List<string> events)
        {
            var sb = new StringBuilder();
            string hero = NpcProfileStore.PlayerName();
            sb.Append("You are the chronicler of ").Append(hero).Append(", a stranger travelling the Iliac Bay (Daggerfall, 3E 405). ")
              .Append("Write the chapter of their story book for day ").Append(NpcDays.Number(day)).Append(" of their journey (")
              .Append(NpcTownJournal.Date(day, true)).Append(") from the events below. ")
              .Append("Third person, past tense, like a fantasy novel: vivid, with feeling, weather and tension, but TRUE to the events - ")
              .Append("never invent outcomes, deaths or names that are not listed. Tell EVERY event below, in the order given, so the ")
              .Append("book is the full record of the journey. [Town] lines happened in that town (a name and a colon is what that person ")
              .Append("said or planned); [deed] is what the stranger did; [talk] is a conversation - \"You\" is the stranger, quote a few ")
              .Append("of the real words; [travel] is a journey; [note] is a rumour, job, letter or secret they learned. ")
              .Append("200 to 420 words, in a few paragraphs.\n");
            BookChapter prev = Chapters.FindLast(c => c.Day < day);
            if (prev != null)
                sb.Append("The previous chapter was \"").Append(prev.Title).Append("\": ").Append(NpcProfileStore.Clip(prev.Text, 300)).Append('\n');
            sb.Append("Events of the day:\n");
            foreach (string e in events)
                sb.Append("- ").Append(e).Append('\n');
            // Reason: every title came back as "Chapter of the Wandering Stranger: Day 363" - a number, not a name.
            sb.Append("Reply with the chapter title alone on the first line - a short name for what happened, without the day ")
              .Append("number or the word chapter - then a blank line, then the chapter.");
            return sb.ToString();
        }

        static bool Split(string text, out string title, out string body)
        {
            title = body = "";
            string t = (text ?? "").Trim().Replace("\r", "");
            int nl = t.IndexOf('\n');
            if (nl <= 0)
                return false;
            title = t.Substring(0, nl).Trim().Trim('#', '*', '"', ' ');
            if (title.StartsWith("Title:")) title = title.Substring(6).Trim();
            body = t.Substring(nl).Trim();
            return title.Length > 0 && title.Length <= 80 && body.Length >= 60;
        }

        static string OfflineTitle(int day)
        {
            return "The " + NpcJournalText.Ordinal(NpcDays.Number(day)) + " day";
        }

        /// <summary>A plain chronicle of the day, town by town, without AI.</summary>
        static string Chronicle(List<string> events)
        {
            var sb = new StringBuilder();
            string town = null;
            foreach (string e in events)
            {
                int close = e.IndexOf("] ");
                string where = close > 0 ? e.Substring(1, close - 1) : "";
                string what = close > 0 ? e.Substring(close + 2) : e;
                bool own = where == "deed" || where == "talk" || where == "travel" || where == "note";
                if (own && where != "deed")
                {
                    sb.Append(sb.Length > 0 ? "\n\n" : "").Append(what.EndsWith(".") || what.EndsWith("\"") ? what : what + ".");
                    town = null;
                    continue;
                }
                if (where != town && !own)
                {
                    sb.Append(sb.Length > 0 ? "\n\n" : "").Append("In ").Append(where).Append(": ");
                    town = where;
                }
                sb.Append(what.EndsWith(".") || what.EndsWith("!") ? what : what + ".").Append(' ');
            }
            return sb.ToString().Trim();
        }

        static void Store(int day, List<string> events, string title, string text, bool fromAi)
        {
            List<BookChapter> book = Chapters;
            BookChapter c = book.Find(x => x.Day == day);
            bool isNew = c == null;
            if (isNew)
            {
                c = new BookChapter { Day = day };
                book.Add(c);
                book.Sort((a, b) => a.Day.CompareTo(b.Day));
            }
            c.Title = NpcProfileStore.Clip(title, 80);
            c.Text = NpcProfileStore.Clip(text, 4000);
            c.FromAi = fromAi;
            c.Events = events.Count;
            NpcWorldStore.Save();
            NpcHud.Say((isNew ? "A new chapter was written in your story book: " : "Your story book was updated: ") + NpcDays.Label(day) + ", " + c.Title + " (J)", 4f);
        }
    }
}
