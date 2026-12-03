// NPC Minds - the journal's data shape: one entry per quest, plan, lead, person, council matter or event, filled only
// from what the game and the simulation really hold (nothing invented: unknown fields stay empty and show as unknown).
using System.Collections.Generic;
using DaggerfallWorkshop.Game.Questing;

namespace NpcMinds
{
    // Reason: Days sits before History so the book reads from what is open, through what happened, to what is over.
    public enum JCat { Overview, Quests, Plans, Leads, People, City, Events, Days, History, Townsfolk }

    public enum JStatus { Active, Urgent, Waiting, Reported, Confirmed, Disputed, Done, Failed, Cancelled, Info }

    public enum JStep { Todo, Now, Done, Failed }

    public class JObjective
    {
        public string Text = "";
        public JStep State;
    }

    public class JUpdate
    {
        public int Day = -1;                              // -1 = the record has no day
        public string Text = "";
    }

    /// <summary>One line of a section: an hour, a date or a name on the left, the text beside it.</summary>
    public class JLine
    {
        public string Label = "";                         // "" = the text takes the whole width
        public string Text = "";
        public string Link = "";                          // id of the entry it opens ("" = plain text)
    }

    /// <summary>A named part of an entry; an entry with many of them runs over as many pages as it needs.</summary>
    public class JSection
    {
        public string Title = "";
        public string Note = "";                          // a small line under the heading
        public List<JLine> Lines = new List<JLine>();

        public JSection Add(string label, string text, string link = "")
        {
            if (!string.IsNullOrEmpty(text))
                Lines.Add(new JLine { Label = label ?? "", Text = text, Link = link ?? "" });
            return this;
        }
    }

    public class JEntry
    {
        public string Id = "";                            // stable across refreshes, so selection survives
        public JCat Cat;
        public JStatus Status;
        public string StatusText = "";                    // a truer word than the status name ("Passed", "Dead"); "" = the name
        public bool Open = true;                          // active (not finished, failed or gone)
        public string Title = "";
        public string Summary = "";                       // one line for the list
        public string Description = "";
        public List<string> People = new List<string>();
        public string Location = "";
        public string Source = "";                        // who or what it came from
        public string Confirm = "";                       // how sure it is: "Reported by X - not yet confirmed" / "Recorded"
        public int Received = -1, EventDay = -1;          // in-game days; -1 = not recorded
        public List<JObjective> Objectives = new List<JObjective>();
        public string ObjectivesNote = "";                // why there are no checkable objectives
        public List<JUpdate> Updates = new List<JUpdate>();
        public List<KeyValuePair<string, string>> Facts = new List<KeyValuePair<string, string>>();
        public string Attention = "";                     // why it needs the player now ("" = it does not)
        public string Search = "";                        // lower-case text the search box matches
        public string Town = "";                          // the town it belongs to, for the town filter ("" = none)
        public string Group = "";                         // a heading the chapter list keeps this row under ("" = none)
        public int Topic = -1;                            // NpcJournalTopics index of an event (-1 = none)
        public int Minute = -1;                           // minute of the day it happened (-1 = not recorded)
        public int Times = 1;                             // how often the record holds this very line that day (older worlds repeat some)
        public int Seq;                                   // its place among all entries (later = recorded later); settles equal times
        public List<JSection> Sections = new List<JSection>();
        // Reason: the long parts (a person's whole history, a day hour by hour) are gathered only when the entry
        // is opened - gathering them for thousands of entries would make the journal slow to open.
        public System.Action<JEntry> More;

        // What the actions can work on (only the ones set make their buttons usable)
        public ActivePlan Plan;
        public SagaState Saga;
        public Mystery Case;
        public Quest Quest;
        public string PersonKey = "";
        public string MapRegion = "", MapPlace = "";      // a real place the travel map can find
        public int BuildingKey;                           // a real building in MapPlace (0 = none known)
        public string BuildingName = "";
        public int SiteX, SiteY;                          // the plot of town works it is about (world units, 0 = none)

        /// <summary>Points the entry at the plot of a works project, once one has been chosen for it.</summary>
        public JEntry AtSite(Project pr)
        {
            if (pr != null && (pr.SiteX != 0 || pr.SiteY != 0))
            {
                SiteX = pr.SiteX;
                SiteY = pr.SiteY;
                BuildingName = pr.Name ?? "";
            }
            return this;
        }

        /// <summary>Sets a town as the place, so "Show location" can open the travel map on it (when it is discovered).</summary>
        public JEntry At(string region, string town)
        {
            region = region ?? "";
            town = town ?? "";
            Location = town + (region.Length > 0 && town.Length > 0 ? ", " : "") + region;
            Town = town;
            if (region.Length > 0 && town.Length > 0)
            {
                MapRegion = region;
                MapPlace = town;
            }
            return this;
        }

        public void Fact(string label, string value)
        {
            if (!string.IsNullOrEmpty(value))
                Facts.Add(new KeyValuePair<string, string>(label, value));
        }

        public void Step(string text, JStep state)
        {
            if (!string.IsNullOrEmpty(text))
                Objectives.Add(new JObjective { Text = text, State = state });
        }

        public void Note(int day, string text)
        {
            if (!string.IsNullOrEmpty(text))
                Updates.Add(new JUpdate { Day = day, Text = text });
        }

        public JSection Section(string title, string note = "")
        {
            var s = new JSection { Title = title, Note = note ?? "" };
            Sections.Add(s);
            return s;
        }

        public void Person(string name)
        {
            if (!string.IsNullOrEmpty(name) && !People.Contains(name))
                People.Add(name);
        }
    }

    /// <summary>What an empty list says: why it is empty and how it fills.</summary>
    public static class NpcJournalEmpty
    {
        public static string Text(JCat c, int filter)
        {
            if (c == JCat.History)
                return filter == 0 ? "Nothing has ended yet. Finished, failed and abandoned quests, plans and leads are kept here."
                                   : "No entry of this kind has ended yet. Choose All to see the rest.";
            if (filter == 1)
                return "Nothing here has ended yet. Choose All to see everything.";
            if (filter == 2)
                return "Nothing has been recorded here yet.";
            switch (c)
            {
                case JCat.Quests: return "No quests are running. Guilds, temples and townsfolk with work for you will give you one.";
                case JCat.Plans: return "No plans or promises. Agree on something with a townsperson, or ask them to do something for you.";
                case JCat.Leads: return "No open leads. People who know of a dungeon may tell you about it when you ask.";
                case JCat.People: return "You have not met anyone yet. Talk to people to get to know them.";
                case JCat.City: return "No town you know keeps a council yet. Spend some days in a town to see how it is run.";
                case JCat.Events: return "Nothing happened in the last few days in the towns you know. Choose All for older events.";
                case JCat.Days: return "Nothing has been recorded yet. Every day you play gets a page here.";
                case JCat.Townsfolk: return "You are not in a town. This page lists everyone living in the town you are standing in.";
                default: return "Nothing here yet.";
            }
        }
    }

    public static class NpcJournalText
    {
        public static readonly string[] CatNames = { "Overview", "Quests", "Plans & Errands", "Dungeon Leads", "People", "City & Council", "Events & Reports", "Day by Day", "History", "Townsfolk" };

        public static readonly string[] CatBlurbs =
        {
            "Everything at a glance, and what needs you now.",
            "Main quests, guild work and jobs from townsfolk.",
            "What you agreed to do with people, and promises.",
            "Places people told you about. Reported, until you go.",
            "Everyone you have met, and how they stand with you.",
            "Councils, proposals, votes and public works.",
            "Every single happening in the towns you know.",
            "Each day of your journey: all that happened, hour by hour.",
            "Finished, failed and abandoned entries.",
            "Everyone living in the town you are in, families together.",
        };

        /// <summary>Filter names per category: the same three modes, named for what they hold.</summary>
        public static string[] Filters(JCat c)
        {
            switch (c)
            {
                case JCat.People: return new[] { "Known", "Gone", "All" };
                case JCat.City: return new[] { "Open", "Decided", "All" };
                case JCat.Events: return new[] { "Recent", "Older", "All" };
                case JCat.Days: return new[] { "All days", "Days you acted", "With a chapter" };
                case JCat.History: return new[] { "All", "Completed", "Failed & cancelled" };
                case JCat.Townsfolk: return new[] { "Everyone", "Children", "Grown" };
                default: return new[] { "Active", "Completed", "All" };
            }
        }

        public static string Label(JEntry e)
        {
            return string.IsNullOrEmpty(e.StatusText) ? Label(e.Status) : e.StatusText;
        }

        public static string Label(JStatus s)
        {
            switch (s)
            {
                case JStatus.Urgent: return "Urgent";
                case JStatus.Waiting: return "Waiting";
                case JStatus.Reported: return "Reported";
                case JStatus.Disputed: return "Disputed";
                case JStatus.Confirmed: return "Confirmed";
                case JStatus.Done: return "Completed";
                case JStatus.Failed: return "Failed";
                case JStatus.Cancelled: return "Cancelled";
                case JStatus.Info: return "Record";
                default: return "Active";
            }
        }

        /// <summary>"Today", "Yesterday" or "N days ago", from the in-game calendar, with the full date beside it.</summary>
        public static string When(int day)
        {
            if (day < 0)
                return "Not recorded";
            int today = NpcProfileStore.CurrentDay();
            // Reason: the day of the journey first ("Day 3"), then the calendar date - one tells how long ago, the other when.
            string full = NpcDays.Full(day);
            int ago = today - day;
            if (ago == 0) return "Today - " + full;
            if (ago == 1) return "Yesterday - " + full;
            if (ago > 1) return ago + " days ago - " + full;
            return full;
        }

        /// <summary>The short form for lists: "Today", "Yesterday" or "Day 12 - 15 Morning Star".</summary>
        public static string WhenShort(int day)
        {
            if (day < 0)
                return "";
            int ago = NpcProfileStore.CurrentDay() - day;
            return ago == 0 ? "Today" : ago == 1 ? "Yesterday" : NpcDays.Label(day) + " \u00B7 " + NpcDays.Date(day);
        }

        /// <summary>"Day 12 - Fredas the 15th of Morning Star" (the year is left to the full date).</summary>
        public static string DayName(int day)
        {
            string date = NpcTownJournal.Date(day, true);
            int year = date.LastIndexOf(", 3E", System.StringComparison.Ordinal);
            return NpcDays.Label(day) + "  \u00B7  " + (year > 0 ? date.Substring(0, year) : date);
        }

        /// <summary>"14:05", or "" when the hour was not recorded (it happened while the player was away).</summary>
        public static string Hour(int minute)
        {
            return minute < 0 ? "" : (minute / 60).ToString("00") + ":" + (minute % 60).ToString("00");
        }

        static readonly System.Text.RegularExpressions.Regex NestedTalk = new System.Text.RegularExpressions.Regex(
            @"^(.+ (?:talk|joined a talk) at the [^:]+? about) Day \d+: (.+?)\.?$");

        /// <summary>
        /// A stored line as the player reads it: said to them ("you", not "the stranger"), without clock-day tags.
        /// Reason: older worlds hold talk lines that quote a tagged, cut-off line ("...talk at the tavern about
        /// Day 363: Chrystyssa Hawkhouse and Elyzorya Buckingham talk at the street about w.").
        /// </summary>
        public static string Clean(string text)
        {
            if (string.IsNullOrEmpty(text))
                return "";
            System.Text.RegularExpressions.Match m = NestedTalk.Match(text);
            if (m.Success)
                text = m.Groups[1].Value + " the news: \u201C" + m.Groups[2].Value.TrimEnd('.', ' ') + "...\u201D";
            // Reason: "A knight fighting for the stranger is fighting..." became "for you are fighting" - after a
            // preposition the stranger is the object, and the verb belongs to someone else.
            text = AfterPreposition.Replace(text, "$1 you");
            // Reason: older worlds wrote a belief by its key ("believes X is a can_recover").
            if (text.IndexOf(" is a can_recover", System.StringComparison.Ordinal) >= 0)
                text = text.Replace(" is a can_recover", " can recover");
            if (text.IndexOf(" is a beyond_help", System.StringComparison.Ordinal) >= 0)
                text = text.Replace(" is a beyond_help", " is beyond help");
            return NpcTownJournal.ToYou(NpcDays.Untagged(text));
        }

        /// <summary>
        /// A living story's title as shown. Reason: in older worlds the AI gave the skeleton's own hint back as the
        /// title ("story title (keep the same once set)"); that is no name.
        /// </summary>
        public static string Story(string title)
        {
            return string.IsNullOrEmpty(title) || title.IndexOf("keep the same", System.StringComparison.OrdinalIgnoreCase) >= 0 ? "An unnamed story" : title;
        }

        static readonly System.Text.RegularExpressions.Regex AfterPreposition = new System.Text.RegularExpressions.Regex(
            @"\b(for|with|to|of|by|from|about|at|against|beside|near|on|after|behind|towards|toward) the stranger\b(?!['\u2019])");

        static readonly System.Text.RegularExpressions.Regex DayTag = new System.Text.RegularExpressions.Regex(
            @"^Day (\d{1,7}): (.+)$", System.Text.RegularExpressions.RegexOptions.Singleline);

        /// <summary>
        /// Splits a stored line that begins with its clock day ("Day 364: ...") into the day and the text.
        /// day = -1 and the text unchanged when it carries no such tag.
        /// </summary>
        public static string Dated(string text, out int day)
        {
            day = -1;
            System.Text.RegularExpressions.Match m = DayTag.Match(text ?? "");
            int d;
            if (!m.Success || !int.TryParse(m.Groups[1].Value, out d) || d < NpcDays.ClassicStartDay || d > NpcProfileStore.CurrentDay() + 400)
                return text ?? "";
            day = d;
            return m.Groups[2].Value;
        }

        static readonly string[] Ordinals = { "first", "second", "third", "fourth", "fifth", "sixth", "seventh", "eighth", "ninth", "tenth" };

        /// <summary>"first" .. "tenth", then "11th", "22nd".</summary>
        public static string Ordinal(int n)
        {
            if (n >= 1 && n <= Ordinals.Length)
                return Ordinals[n - 1];
            int ten = n % 100, one = n % 10;
            return n + (ten >= 11 && ten <= 13 ? "th" : one == 1 ? "st" : one == 2 ? "nd" : one == 3 ? "rd" : "th");
        }

        public static string Cap(string s)
        {
            return string.IsNullOrEmpty(s) ? "" : char.ToUpper(s[0]) + s.Substring(1);
        }

        public static string First(string name)
        {
            return string.IsNullOrEmpty(name) ? "them" : name.Split(' ')[0];
        }
    }
}
