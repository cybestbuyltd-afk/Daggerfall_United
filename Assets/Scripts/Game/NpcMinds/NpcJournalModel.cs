// NPC Minds - the journal's data shape: one entry per quest, plan, lead, person, council matter or event, filled only
// from what the game and the simulation really hold (nothing invented: unknown fields stay empty and show as unknown).
using System.Collections.Generic;
using DaggerfallWorkshop.Game.Questing;

namespace NpcMinds
{
    public enum JCat { Overview, Quests, Plans, Leads, People, City, Events, History }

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
                default: return "Nothing here yet.";
            }
        }
    }

    public static class NpcJournalText
    {
        public static readonly string[] CatNames = { "Overview", "Quests", "Plans & Errands", "Dungeon Leads", "People", "City & Council", "Events & Reports", "History" };

        public static readonly string[] CatBlurbs =
        {
            "Everything at a glance, and what needs you now.",
            "Main quests, guild work and jobs from townsfolk.",
            "What you agreed to do with people, and promises.",
            "Places people told you about. Reported, until you go.",
            "Everyone you have met, and how they stand with you.",
            "Councils, proposals, votes and public works.",
            "What happened in the towns you know.",
            "Finished, failed and abandoned entries.",
        };

        /// <summary>Filter names per category: the same three modes, named for what they hold.</summary>
        public static string[] Filters(JCat c)
        {
            switch (c)
            {
                case JCat.People: return new[] { "Known", "Gone", "All" };
                case JCat.City: return new[] { "Open", "Decided", "All" };
                case JCat.Events: return new[] { "Recent", "Older", "All" };
                case JCat.History: return new[] { "All", "Completed", "Failed & cancelled" };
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
            string full = NpcTownJournal.Date(day, true);
            int ago = today - day;
            if (ago == 0) return "Today - " + full;
            if (ago == 1) return "Yesterday - " + full;
            if (ago > 1) return ago + " days ago - " + full;
            return full;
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
