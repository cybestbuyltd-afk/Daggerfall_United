// NPC Minds - the playthrough's own day count. Day 1 is the day this game began; the game's clock (which every stored
// day uses, so that days can be compared and saves stay readable) counts from its own epoch, where a new character
// starts on day 363. Everything shown or told turns a clock day into "Day 3", "yesterday" or a real date here.
// Reason: a brand-new game read "Day 365" in the story book and in what people said - it looked like old data.
using System.Text;
using DaggerfallWorkshop;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using FullSerializer;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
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
    public static class NpcDays
    {
        // Reason: every new character starts at 13:30 on 4 Morning Star 3E 405 - minute 523530 of the game clock.
        public const int ClassicStartDay = 363;

        /// <summary>The clock day this playthrough began on (worlds from before this was kept began on the classic day).</summary>
        public static int First
        {
            get
            {
                int first = NpcWorldStore.World.FirstDay;
                return first >= 0 ? first : ClassicStartDay;
            }
        }

        /// <summary>A new game has started: today is its day one.</summary>
        public static void Begin()
        {
            WorldState w = NpcWorldStore.World;
            w.FirstDay = NpcProfileStore.CurrentDay();
            NpcWorldStore.MarkDirty();
            UnityEngine.Debug.Log("NPC Minds new game: a clean NPC world '" + (NpcProfileStore.WorldId ?? "") + "' for " +
                                  NpcProfileStore.PlayerName() + " - " + NpcProfileStore.All().Count + " people known, " +
                                  w.Towns.Count + " towns, " + w.StoryLog.Count + " things recorded. It is " + Full(w.FirstDay) + ".");
        }

        /// <summary>1 on the day the game began.</summary>
        public static int Number(int day)
        {
            return day - First + 1;
        }

        public static int Today
        {
            get { return Number(NpcProfileStore.CurrentDay()); }
        }

        /// <summary>"Day 3".</summary>
        public static string Label(int day)
        {
            return "Day " + Number(day);
        }

        /// <summary>"Day 3 - 6 Morning Star, 3E 405".</summary>
        public static string Full(int day)
        {
            if (day < 0)
                return "an unknown day";
            return Label(day) + " - " + NpcTownJournal.Date(day, true);
        }

        /// <summary>How people say a day: "today", "yesterday", "3 days ago", "in 2 days" - with the date for all but today.</summary>
        public static string Spoken(int day)
        {
            // Reason: -1 is "never" in the stores; it must not be told as a date thousands of days ago.
            if (day < 0)
                return "some time ago";
            int ago = NpcProfileStore.CurrentDay() - day;
            if (ago == 0)
                return "today";
            string date = " (" + Date(day) + ")";
            if (ago == 1) return "yesterday" + date;
            if (ago == -1) return "tomorrow" + date;
            return (ago > 0 ? ago + " days ago" : "in " + (-ago) + " days") + date;
        }

        /// <summary>"6 Morning Star".</summary>
        public static string Date(int day)
        {
            if (day < 0)
                return "an unknown day";
            var dt = new DaggerfallDateTime();
            dt.FromClassicDaggerfallTime((uint)(day * 1440));
            return (dt.Day + 1) + " " + dt.MonthName;
        }

        /// <summary>
        /// Stored lines begin with the clock day they happened on ("Day 364: ..."). For the player and for what
        /// people are told, that tag becomes "Yesterday: ..." - never a number that only the clock understands.
        /// </summary>
        public static string Told(string text)
        {
            return Rewrite(text, true);
        }

        /// <summary>The same line without its day tag, for places that show the date beside it.</summary>
        public static string Untagged(string text)
        {
            return Rewrite(text, false);
        }

        static string Rewrite(string text, bool spoken)
        {
            if (string.IsNullOrEmpty(text))
                return text;
            int at = text.IndexOf("Day ", System.StringComparison.Ordinal);
            if (at < 0)
                return text;
            int today = NpcProfileStore.CurrentDay();
            StringBuilder sb = null;
            int from = 0;
            while (at >= 0)
            {
                int digits = at + 4, end = digits;
                while (end < text.Length && end - digits < 7 && text[end] >= '0' && text[end] <= '9')
                    end++;
                int day;
                // Reason: only "Day N: " is a tag, and only a day the clock can hold: not "Day 3" in a sentence.
                bool tag = end > digits && end + 1 < text.Length && text[end] == ':' && text[end + 1] == ' ' &&
                           int.TryParse(text.Substring(digits, end - digits), out day) && day >= ClassicStartDay && day <= today + 400;
                if (tag)
                {
                    if (sb == null)
                        sb = new StringBuilder(text.Length + 16);
                    sb.Append(text, from, at - from);
                    if (spoken)
                    {
                        int.TryParse(text.Substring(digits, end - digits), out day);
                        string when = Spoken(day);
                        sb.Append(char.ToUpper(when[0])).Append(when, 1, when.Length - 1).Append(": ");
                    }
                    from = end + 2;
                }
                at = text.IndexOf("Day ", end, System.StringComparison.Ordinal);
            }
            if (sb == null)
                return text;
            sb.Append(text, from, text.Length - from);
            return sb.ToString();
        }

        /// <summary>
        /// A chapter title as shown. Reason: chapters written before days were counted from the game's start are
        /// titled with the clock day ("...: Day 363"); only that exact number is the chapter's own day.
        /// </summary>
        public static string Title(BookChapter c)
        {
            string title = c.Title ?? "";
            string clock = "Day " + c.Day;
            int at = title.IndexOf(clock, System.StringComparison.Ordinal);
            bool whole = at >= 0 && (at + clock.Length == title.Length || !char.IsDigit(title[at + clock.Length]));
            return whole ? title.Substring(0, at) + Label(c.Day) + title.Substring(at + clock.Length) : title;
        }

        /// <summary>
        /// A chapter's text as shown. Reason: chapters written before days were counted from the game's start speak
        /// of the clock day ("the dawn of day 499"); only that exact number is the chapter's own day.
        /// </summary>
        public static string Prose(BookChapter c)
        {
            string text = c.Text ?? "";
            if (Number(c.Day) == c.Day || text.IndexOf(c.Day.ToString(), System.StringComparison.Ordinal) < 0)
                return text;
            return System.Text.RegularExpressions.Regex.Replace(text, @"\b([Dd]ay) " + c.Day + @"\b", "$1 " + Number(c.Day));
        }
    }
}
