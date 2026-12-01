// NPC Minds - the story log: everything that happens, in order and with the hour, at the moment it happens - town
// journals of every town, the player's deeds, conversations, travel, dungeons and notes. The story book is written
// from it, and "Today so far" (J) reads it live.
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace NpcMinds
{
    public class LogEntry
    {
        public int Day;
        public int Minute = -1;       // minute of the day, -1 = happened while the player was away (no hour)
        public string Kind = "";      // town | deed | talk | travel | note
        public string Place = "";
        public string Text = "";
    }

    public static class NpcStoryLog
    {
        // Reason: the journal's Day by Day chapter reads the hours, deeds and conversations from this log - 900 lines
        // held little more than a week of a busy game.
        const int MaxLog = 2400, TalkLines = 6;

        static List<string> Log
        {
            get
            {
                WorldState w = NpcWorldStore.World;
                if (w.StoryLog == null) w.StoryLog = new List<string>();
                return w.StoryLog;
            }
        }

        public static void Add(string kind, string place, string text)
        {
            if (string.IsNullOrEmpty(text))
                return;
            int minute = NpcWorldStore.SimDay >= 0 ? -1 : NpcProfileStore.CurrentMinute() % 1440;
            string entry = NpcWorldStore.Today() + "|" + minute + "|" + kind + "|" + Clean(place) + "|" + NpcProfileStore.Clip(Clean(text), 700);
            List<string> log = Log;
            if (log.Count > 0 && log[log.Count - 1] == entry)
                return;
            log.Add(entry);
            NpcProfileStore.TrimList(log, MaxLog);
            NpcWorldStore.MarkDirty();
        }

        /// <summary>Replaces today's latest deed (repeated kills are merged into one line).</summary>
        public static void ReplaceDeed(string was, string text)
        {
            List<string> log = Log;
            int today = NpcWorldStore.Today();
            for (int i = log.Count - 1; i >= 0 && i >= log.Count - 12; i--)
            {
                LogEntry e = Parse(log[i]);
                if (e != null && e.Kind == "deed" && (e.Day != today || e.Text != NpcProfileStore.Clip(Clean(was), 700)))
                    break;
                if (e != null && e.Day == today && e.Kind == "deed")
                {
                    log[i] = e.Day + "|" + e.Minute + "|deed||" + NpcProfileStore.Clip(Clean(text), 700);
                    NpcWorldStore.MarkDirty();
                    return;
                }
            }
            Add("deed", "", text);
        }

        /// <summary>One conversation, with the last few real lines said, so the story can quote it.</summary>
        public static void Talk(NpcProfile p, int exchanges)
        {
            if (p == null || p.Chat == null || p.Chat.Count == 0)
                return;
            int n = Mathf.Min(p.Chat.Count, Mathf.Clamp(exchanges * 2, 2, TalkLines));
            var sb = new StringBuilder("You talked with " + p.Name + (string.IsNullOrEmpty(p.Occupation) ? "" : " (" + p.Occupation + ")") + ".");
            for (int i = p.Chat.Count - n; i < p.Chat.Count; i++)
            {
                string c = p.Chat[i];
                int colon = c.IndexOf(": ");
                if (c.StartsWith("(") || colon <= 0)
                    continue;
                string who = c.Substring(0, colon) == "Player" ? "You" : c.Substring(0, colon).Split(' ')[0];
                sb.Append(' ').Append(who).Append(": \"").Append(NpcProfileStore.Clip(c.Substring(colon + 2), 160)).Append('"');
            }
            Add("talk", p.Town, sb.ToString());
        }

        /// <summary>Arriving in a new place (not every load or new day in the same town).</summary>
        public static void Arrived(string region, string town)
        {
            WorldState w = NpcWorldStore.World;
            if (string.IsNullOrEmpty(town) || w.StoryPlace == town)
                return;
            w.StoryPlace = town;
            Add("travel", town, "You arrived in " + town + (string.IsNullOrEmpty(region) ? "" : ", " + region) + ".");
        }

        public static List<LogEntry> For(int day)
        {
            var list = new List<LogEntry>();
            foreach (string s in Log)
            {
                LogEntry e = Parse(s);
                if (e != null && e.Day == day)
                    list.Add(e);
            }
            return list;
        }

        public static List<LogEntry> OfKind(string kind)
        {
            var list = new List<LogEntry>();
            foreach (string s in Log)
            {
                LogEntry e = Parse(s);
                if (e != null && (kind == null || e.Kind == kind))
                    list.Add(e);
            }
            return list;
        }

        public static bool Has(int day)
        {
            foreach (string s in Log)
                if (s.StartsWith(day + "|"))
                    return true;
            return false;
        }

        /// <summary>How the entry is given to the chronicler (and the offline chronicle).</summary>
        public static string StoryLine(LogEntry e)
        {
            switch (e.Kind)
            {
                case "town": return "[" + e.Place + "] " + e.Text;
                case "deed": return "[deed] The stranger " + e.Text;
                default: return "[" + e.Kind + "] " + e.Text;
            }
        }

        /// <summary>How the entry reads for the player: "15:30  Gothway Garden: ...".</summary>
        public static string ReadLine(LogEntry e)
        {
            string clock = e.Minute >= 0 ? (e.Minute / 60).ToString("00") + ":" + (e.Minute % 60).ToString("00") : "(away)";
            string what;
            switch (e.Kind)
            {
                case "town": what = e.Place + ": " + e.Text; break;
                case "deed": what = "Your deed: " + e.Text; break;
                case "note": what = "Note - " + e.Text; break;
                default: what = e.Text; break;
            }
            return "- " + clock + "  " + (what.EndsWith(".") || what.EndsWith("\"") || what.EndsWith("!") || what.EndsWith("?") ? what : what + ".");
        }

        /// <summary>Today's happenings, as pages for the reader.</summary>
        public static List<string> TodayPages(int day)
        {
            var pages = new List<string>
            {
                "Everything that happened today, as it happened. Tomorrow the chronicler turns it into a chapter of your story book.",
                ""
            };
            List<LogEntry> today = For(day);
            foreach (LogEntry e in today)
                pages.Add(ReadLine(e));
            if (today.Count == 0)
                pages.Add("Nothing has happened yet today.");
            return pages;
        }

        static LogEntry Parse(string s)
        {
            string[] p = s.Split(new[] { '|' }, 5);
            int day, minute;
            if (p.Length < 5 || !int.TryParse(p[0], out day) || !int.TryParse(p[1], out minute))
                return null;
            return new LogEntry { Day = day, Minute = minute, Kind = p[2], Place = p[3], Text = p[4] };
        }

        static string Clean(string s)
        {
            return (s ?? "").Replace('|', '/').Replace("\r", "").Replace('\n', ' ').Trim();
        }
    }
}
