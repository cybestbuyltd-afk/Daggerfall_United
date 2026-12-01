// NPC Minds - the journal's "Day by Day" chapter: one entry for every day of the journey, holding all that was
// recorded on it - the story-book chapter, the player's deeds, conversations, journeys and notes, and every town's
// happenings with the hour. Read from the story log, the town journals and the story book; nothing is made up, and
// a day with no record gets no page (except today).
using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using FullSerializer;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static class NpcJournalDays
    {
        // Reason: one busy day can hold thousands of town lines (a long absence caught up at once). A day's page
        // lists them all while they are few; beyond that it lists the towns the player was in and, for the others,
        // how much happened there - each such line opens that town's events of that day.
        const int ListAllBelow = 60, TownLinesShown = 40;

        class TownLine
        {
            public string Town = "", Text = "", Key = "";
            public int Minute = -1, Times = 1;
        }

        static Dictionary<int, List<LogEntry>> log = new Dictionary<int, List<LogEntry>>();
        static Dictionary<int, List<TownLine>> lines = new Dictionary<int, List<TownLine>>();
        static Dictionary<string, int> hours = new Dictionary<string, int>();
        static Dictionary<string, List<LogEntry>> talks = new Dictionary<string, List<LogEntry>>();

        /// <summary>Reads the story log once for this look at the journal: by day, and the hour of each town line.</summary>
        public static void Index(List<JEntry> all)
        {
            log = new Dictionary<int, List<LogEntry>>();
            lines = new Dictionary<int, List<TownLine>>();
            hours = new Dictionary<string, int>();
            talks = new Dictionary<string, List<LogEntry>>();
            var inJournal = new Dictionary<string, TownLine>();
            foreach (TownState t in NpcWorldStore.World.Towns)
                foreach (string line in t.Journal)
                {
                    if (!NpcTownJournal.Talked(line) || line.Contains("This journal records what happens here"))
                        continue;
                    int day = NpcTownJournal.Day(line);
                    string text = NpcTownJournal.Text(line);
                    string key = NpcJournalData.LineKey(t.Town, day, text);
                    // Reason: a line the record holds several times that day is one happening (see NpcJournalEvents).
                    TownLine again;
                    if (inJournal.TryGetValue(key, out again))
                    {
                        again.Times++;
                        continue;
                    }
                    var l = new TownLine { Town = t.Town, Text = text, Key = key };
                    inJournal[key] = l;
                    Of(lines, day).Add(l);
                }
            foreach (LogEntry e in NpcStoryLog.OfKind(null))
            {
                if (e.Kind != "town")
                {
                    Of(log, e.Day).Add(e);
                    string who = e.Kind == "talk" ? TalkedWith(e.Text) : "";
                    if (who.Length > 0)
                    {
                        if (!talks.ContainsKey(who))
                            talks[who] = new List<LogEntry>();
                        talks[who].Add(e);
                    }
                    continue;
                }
                string key = NpcJournalData.LineKey(e.Place, e.Day, e.Text);
                if (e.Minute >= 0 && !hours.ContainsKey(key))
                    hours[key] = e.Minute;
                // Reason: a town's journal keeps only its newest lines; the story log may still hold an older one.
                if (!inJournal.ContainsKey(key) && NpcTownJournal.Talked(e.Text) && !e.Text.Contains("This journal records what happens here"))
                {
                    var l = new TownLine { Town = e.Place, Text = e.Text, Key = key };
                    inJournal[key] = l;
                    Of(lines, e.Day).Add(l);
                }
            }
            foreach (KeyValuePair<int, List<TownLine>> d in lines)
                foreach (TownLine l in d.Value)
                    if (!hours.TryGetValue(l.Key, out l.Minute))
                        l.Minute = -1;
        }

        static List<T> Of<T>(Dictionary<int, List<T>> map, int day)
        {
            List<T> list;
            if (!map.TryGetValue(day, out list))
            {
                list = new List<T>();
                map[day] = list;
            }
            return list;
        }

        /// <summary>The minute of the day a town line was recorded at; -1 when it happened while the player was away.</summary>
        public static int HourOf(string town, int day, string text)
        {
            int m;
            return hours.TryGetValue(NpcJournalData.LineKey(town, day, text), out m) ? m : -1;
        }

        /// <summary>What the player did, said and noted on a day (not the towns' own lines).</summary>
        public static List<LogEntry> Log(int day)
        {
            List<LogEntry> list;
            return log.TryGetValue(day, out list) ? list : new List<LogEntry>();
        }

        /// <summary>Every conversation with a person the story log still holds, oldest first.</summary>
        public static List<LogEntry> TalksWith(string name)
        {
            List<LogEntry> list;
            return !string.IsNullOrEmpty(name) && talks.TryGetValue(name, out list) ? list : new List<LogEntry>();
        }

        public static void AddDays(List<JEntry> all)
        {
            int today = NpcProfileStore.CurrentDay();
            var days = new SortedDictionary<int, BookChapter>();
            foreach (int d in log.Keys) days[d] = null;
            foreach (int d in lines.Keys) days[d] = null;
            foreach (BookChapter c in NpcStoryBook.Chapters)
                if (c != null && !string.IsNullOrEmpty(c.Text))
                    days[c.Day] = c;
            if (!days.ContainsKey(today))
                days[today] = null;
            foreach (KeyValuePair<int, BookChapter> d in days)
                if (d.Key >= 0 && d.Key <= today)
                    all.Add(Day(d.Key, d.Value, today));
        }

        static JEntry Day(int day, BookChapter chapter, int today)
        {
            List<LogEntry> mine = Log(day);
            List<TownLine> town;
            if (!lines.TryGetValue(day, out town))
                town = new List<TownLine>();
            int deeds = 0, talks = 0, trips = 0, notes = 0;
            var places = new List<string>();
            var e = new JEntry { Id = "day:" + day, Cat = JCat.Days, Title = NpcJournalText.DayName(day), EventDay = day };
            foreach (LogEntry l in mine)
            {
                if (l.Kind == "deed") deeds++;
                else if (l.Kind == "talk") talks++;
                else if (l.Kind == "travel") trips++;
                else notes++;
                if ((l.Kind == "talk" || l.Kind == "travel") && l.Place.Length > 0 && !places.Contains(l.Place))
                    places.Add(l.Place);
                if (l.Kind == "talk")
                    e.Person(TalkedWith(l.Text));
            }
            var towns = new List<string>();
            foreach (TownLine l in town)
                if (!towns.Contains(l.Town))
                    towns.Add(l.Town);
            towns.Sort(string.CompareOrdinal);
            bool acted = deeds + talks + trips + notes > 0;
            e.Open = acted;
            e.Status = day == today ? JStatus.Active : chapter != null ? JStatus.Done : JStatus.Info;
            e.StatusText = day == today ? "Today" : chapter != null ? "Chapter written" : "Recorded";
            e.Source = "The story log, the town journals and your story book";
            e.Confirm = "Recorded as it happened";
            var parts = new List<string>();
            if (deeds > 0) parts.Add(Count(deeds, "deed"));
            if (talks > 0) parts.Add(Count(talks, "talk"));
            if (trips > 0) parts.Add(Count(trips, "journey"));
            if (notes > 0) parts.Add(Count(notes, "note"));
            if (town.Count > 0) parts.Add(Count(town.Count, "town event"));
            e.Summary = parts.Count > 0 ? string.Join("  \u00B7  ", parts.ToArray()) : chapter != null ? "The story chapter only" : "Nothing recorded yet";
            e.Description = (day == today ? "Today, the " : "The ") + NpcJournalText.Ordinal(NpcDays.Number(day)) + " day of your journey: " + NpcTownJournal.Date(day, true) + ". " +
                (acted ? "Your own part in it" + (places.Count > 0 ? " was recorded in " + string.Join(", ", places.ToArray()) : " is recorded below") + "."
                       : "Nothing of your own doing was recorded on it.") +
                (town.Count > 0 ? " " + Count(town.Count, "thing") + " happened in the towns you know." : "");
            e.Fact("Your deeds", deeds > 0 ? deeds.ToString() : "None recorded");
            e.Fact("Conversations", talks > 0 ? talks.ToString() : "None recorded");
            if (trips > 0) e.Fact("Journeys", trips.ToString());
            if (notes > 0) e.Fact("Notes and results", notes.ToString());
            e.Fact("Town events", town.Count > 0 ? town.Count + " in " + string.Join(", ", towns.ToArray()) : "None recorded");
            e.Fact("Story chapter", chapter != null ? "\u201C" + NpcDays.Title(chapter) + "\u201D" + (chapter.FromAi ? "" : " (plain chronicle)")
                                    : day == today ? "Written when the day is over" : "Not written");
            NpcJournalData.Link("day", day.ToString(), e.Id);
            // Reason: the player's own towns that day are listed in full on its page - where they talked or arrived,
            // and for today the town they stand in.
            if (day == today)
            {
                DaggerfallWorkshop.PlayerGPS gps = DaggerfallWorkshop.Game.GameManager.Instance.PlayerGPS;
                if (gps != null && gps.CurrentLocation.Loaded && !places.Contains(gps.CurrentLocation.Name))
                    places.Add(gps.CurrentLocation.Name);
            }
            e.More = x => Fill(x, day, chapter, mine, town, towns, places);
            return e;
        }

        static string Count(int n, string what)
        {
            return n + " " + (n == 1 ? what : what.EndsWith("y") ? what.Substring(0, what.Length - 1) + "ies" : what + "s");
        }

        /// <summary>"You talked with Anna Smith (baker). ..." - the name.</summary>
        public static string TalkedWith(string text)
        {
            const string head = "You talked with ";
            if (!text.StartsWith(head, StringComparison.Ordinal))
                return "";
            int end = text.IndexOfAny(new[] { '(', '.' }, head.Length);
            return (end > 0 ? text.Substring(head.Length, end - head.Length) : text.Substring(head.Length)).Trim();
        }

        /// <summary>The long parts of a day, gathered when its page is opened.</summary>
        static void Fill(JEntry e, int day, BookChapter chapter, List<LogEntry> mine, List<TownLine> town, List<string> towns, List<string> places)
        {
            if (chapter != null)
            {
                JSection story = e.Section("The story of this day", "\u201C" + NpcDays.Title(chapter) + "\u201D" + (chapter.FromAi ? "" : " - a plain chronicle of the records"));
                story.Add("", NpcDays.Untagged(NpcDays.Prose(chapter)));
            }
            Part(e, mine, "deed", "What you did", "");
            Part(e, mine, "talk", "Your conversations", "The last lines said, as they were said.");
            Part(e, mine, "travel", "Where you went", "");
            Part(e, mine, "note", "Notes and results", "");
            var elsewhere = new List<string>();
            foreach (string name in towns)
            {
                List<TownLine> here = town.FindAll(l => l.Town == name);
                if (town.Count > ListAllBelow && !places.Contains(name))
                {
                    elsewhere.Add(name);
                    continue;
                }
                // Reason: lines without an hour happened while the player was away - they come first, as the day's background.
                here = here.OrderBy(l => l.Minute).ToList();
                int n = Math.Min(here.Count, TownLinesShown);
                JSection s = e.Section("In " + name, Count(here.Count, "thing") + " recorded" + (here.Exists(l => l.Minute < 0) ? " (no hour = it happened while you were away)" : "") +
                    (n < here.Count ? "; the last " + n + " are listed." : "."));
                for (int i = here.Count - n; i < here.Count; i++)
                    s.Add(NpcJournalText.Hour(here[i].Minute), NpcJournalText.Clean(here[i].Text) + (here[i].Times > 1 ? "  (\u00D7" + here[i].Times + ")" : ""), NpcJournalData.IdOf("line", here[i].Key));
                if (n < here.Count)
                    s.Add("", "All " + here.Count + " events of this day in " + name, NpcJournalWindow.EventsLink + name + "|" + day);
            }
            if (elsewhere.Count > 0)
            {
                JSection s = e.Section("In the other towns you know", "Too much happened to list here. Each line opens that town's events of this day.");
                foreach (string name in elsewhere)
                    s.Add(name, Count(town.FindAll(l => l.Town == name).Count, "thing") + " recorded", NpcJournalWindow.EventsLink + name + "|" + day);
            }
            if (e.Sections.Count == 0)
                e.Section("Nothing recorded", day == NpcProfileStore.CurrentDay() ? "Nothing has happened yet today. What you do and what the towns you know live through is written here as it happens."
                                                                              : "No record of this day was kept.");
        }

        static void Part(JEntry e, List<LogEntry> mine, string kind, string title, string note)
        {
            List<LogEntry> rows = mine.FindAll(l => kind == "note" ? l.Kind != "deed" && l.Kind != "talk" && l.Kind != "travel" : l.Kind == kind);
            if (rows.Count == 0)
                return;
            // Reason: the log is in the order things were written, which a reload can shuffle - the page reads by the hour.
            rows = rows.OrderBy(l => l.Minute).ToList();
            JSection s = e.Section(title, note);
            foreach (LogEntry l in rows)
            {
                // "was accused of murder" is the stranger's deed - said to the player it is "You were accused"
                string text = kind != "deed" ? l.Text : "You " + (l.Text.StartsWith("was ") ? "were " + l.Text.Substring(4) : l.Text.StartsWith("is ") ? "are " + l.Text.Substring(3) : l.Text);
                string link = kind == "talk" ? NpcJournalData.IdOf("person", TalkedWith(l.Text)) : "";
                s.Add(NpcJournalText.Hour(l.Minute), NpcJournalText.Clean(text) + (kind != "talk" && l.Place.Length > 0 && !text.Contains(l.Place) ? "  (" + l.Place + ")" : ""), link);
            }
        }
    }
}
