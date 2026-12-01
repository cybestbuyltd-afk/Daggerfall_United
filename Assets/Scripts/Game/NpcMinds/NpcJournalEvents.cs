// NPC Minds - journal sources for what happened: every town journal line (with its hour and topic), town crises and
// the town talk about what the player claimed, plus the History of finished quests, plan results and ended stories.
// An event's page also lists what else happened in that town that day and the other events of the people it names.
using System;
using System.Collections.Generic;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Utility;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using FullSerializer;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace NpcMinds
{
    public static class NpcJournalEvents
    {
        const int RecentDays = 7;
        // Reason: R9 - distant towns flooded Events (327 "active"); keep only a short window there.
        const int DistantDays = 2;
        const int SameDayShown = 40, AboutShown = 8, NamedShown = 3;
        const string ResultPrefix = "Plan result: ";

        // Reason: "went to the watch about the bandits the stranger spoke of" - the visit happened, the bandits are only told of.
        static readonly string[] Hearsay = { "spoke of", " claimed", "rumour", "rumor", " told of", "warned the watch", "warned that", "word that", "say that", "says that" };

        public static void AddEvents(List<JEntry> all)
        {
            int today = NpcProfileStore.CurrentDay();
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            foreach (TownState t in NpcWorldStore.World.Towns)
            {
                List<NpcProfile> folk = NpcProfileStore.AllInTown(t.Region, t.Town);
                // Reason: only the town the player stands in can guide them to a plot, so only its works are looked up.
                bool here = IsHere(t.Region, t.Town);
                List<Project> works = here ? NpcSimStore.Town(t.Region, t.Town).Projects : new List<Project>();
                var seen = new Dictionary<string, int>();
                var firsts = new Dictionary<string, JEntry>();
                for (int i = 0; i < t.Journal.Count; i++)
                {
                    string line = t.Journal[i];
                    if (!NpcTownJournal.Talked(line) || line.Contains("This journal records what happens here"))
                        continue;
                    // Reason: older worlds wrote the same line many times a day ("went to the city watch about the
                    // bandits" eight times over) - it is one event, shown once with how often it was recorded.
                    JEntry again;
                    if (firsts.TryGetValue(line, out again))
                    {
                        again.Times++;
                        continue;
                    }
                    string stored = NpcTownJournal.Text(line);
                    string text = NpcJournalText.Clean(stored);
                    int day = NpcTownJournal.Day(line);
                    string id = EventId(t, line, seen);
                    KeepPin("event:" + t.Region + ":" + t.Town + ":" + i, id);
                    var e = new JEntry { Id = id, Cat = JCat.Events, Title = text }.At(t.Region, t.Town);
                    e.EventDay = day;
                    e.Minute = NpcJournalDays.HourOf(t.Town, day, stored);
                    e.Topic = NpcJournalTopics.Of(stored);
                    NpcJournalData.Link("line", NpcJournalData.LineKey(t.Town, day, stored), id);
                    e.AtSite(works.Find(p => !string.IsNullOrEmpty(p.Name) && p.Name.Length > 4 && text.Contains(p.Name)));
                    // Reason: distant routine travel/deed lines pad Events without changing truth.
                    e.Open = StillOpen(here, day, today) && (here || !IsRoutineLine(text));
                    foreach (NpcProfile p in folk)
                        if (!string.IsNullOrEmpty(p.Name) && text.Contains(p.Name))
                        {
                            e.Person(p.Name);
                            if (e.PersonKey.Length == 0)
                                e.PersonKey = p.Key;
                        }
                    e.Source = "The town journal of " + t.Town;
                    // Reason: a line kept "(told by X)" is someone's word, not the town's record - it showed as "Happened".
                    string teller = NpcTruth.Teller(text);
                    bool told = teller.Length > 0 || IsHearsay(text);
                    e.Status = told ? JStatus.Reported : JStatus.Confirmed;
                    e.StatusText = teller.Length > 0 ? "Reported by " + teller : told ? "Reported threat" : "Happened";
                    e.Confirm = teller.Length > 0 ? "Only " + teller + " has said so; nothing in " + t.Town + " confirms it"
                        : told ? "What was done is recorded; what they spoke of is not yet independently confirmed" : "Recorded as it happened in " + t.Town;
                    e.Description = text;
                    e.Summary = NpcJournalText.When(day);
                    e.Fact("About", NpcJournalTopics.Names[e.Topic]);
                    e.Fact("Evidence", teller.Length > 0 ? "Only the word of " + teller : told ? "Only the word of those who told it" : "The town's own record");
                    if (e.Minute < 0)
                        e.Fact("Hour", "Not recorded - it happened while you were away");
                    e.More = Related;
                    firsts[line] = e;
                    all.Add(e);
                }
                foreach (JEntry e in firsts.Values)
                    if (e.Times > 1)
                        e.Fact("Recorded", e.Times + " times that day");
                foreach (TalkTopic topic in t.Talk)
                    all.Add(Talk(t, topic, today));
            }
            foreach (Crisis c in NpcWorldStore.World.Crises)
                all.Add(FromCrisis(c));
        }

        static int DayOf(JEntry e) { return e.EventDay >= 0 ? e.EventDay : e.Received; }

        /// <summary>
        /// What belongs with an event, gathered when its page is opened: the rest of that day in that town, the other
        /// events of each person it names, and the day's and the council's pages.
        /// </summary>
        static void Related(JEntry e)
        {
            int day = DayOf(e);
            List<JEntry> events = NpcJournalData.All.FindAll(x => x.Cat == JCat.Events && x.Id != e.Id);
            List<JEntry> same = events.FindAll(x => x.Town == e.Town && DayOf(x) == day);
            if (same.Count > 0)
            {
                same.Sort((a, b) => a.Minute != b.Minute ? a.Minute.CompareTo(b.Minute) : a.Seq.CompareTo(b.Seq));
                int n = Math.Min(same.Count, SameDayShown);
                JSection s = e.Section("The same day in " + e.Town, same.Count + (same.Count == 1 ? " other thing" : " other things") + " happened there that day" +
                    (n < same.Count ? "; the first " + n + " are listed - the day's page has them all." : "."));
                for (int i = 0; i < n; i++)
                    s.Add(NpcJournalText.Hour(same[i].Minute), same[i].Title, same[i].Id);
            }
            for (int p = 0; p < e.People.Count && p < NamedShown; p++)
            {
                string name = e.People[p];
                List<JEntry> theirs = events.FindAll(x => x.People.Contains(name));
                if (theirs.Count == 0)
                    continue;
                // Reason: what happened to them just before and after says most about this event - nearest days first.
                theirs.Sort((a, b) => Math.Abs(DayOf(a) - day) != Math.Abs(DayOf(b) - day) ? Math.Abs(DayOf(a) - day).CompareTo(Math.Abs(DayOf(b) - day)) : DayOf(b).CompareTo(DayOf(a)));
                int n = Math.Min(theirs.Count, AboutShown);
                JSection s = e.Section("More about " + name, theirs.Count + (theirs.Count == 1 ? " other event names" : " other events name") + " them" +
                    (n < theirs.Count ? "; the " + n + " nearest in time are listed." : "."));
                for (int i = 0; i < n; i++)
                    s.Add(NpcDays.Label(DayOf(theirs[i])), theirs[i].Title, theirs[i].Id);
            }
            SeeAlso(e, day);
        }

        static void SeeAlso(JEntry e, int day)
        {
            JSection also = e.Section("See also");
            if (day >= 0)
                also.Add("The day", NpcJournalText.DayName(day), NpcJournalData.IdOf("day", day.ToString()));
            if (e.MapPlace.Length > 0)
                also.Add("The town", "Council of " + e.MapPlace, NpcJournalData.IdOf("town", e.MapRegion + "|" + e.MapPlace));
            also.Lines.RemoveAll(l => l.Link.Length == 0);
            if (also.Lines.Count == 0)
                e.Sections.Remove(also);
        }

        /// <summary>
        /// The id of a town journal line: its day and a hash of its words, plus a count for repeats that day.
        /// Reason: the id was the line's place in the list, so once old lines were trimmed a pinned entry
        /// pointed at another event.
        /// </summary>
        public static string EventId(TownState t, string line, Dictionary<string, int> seen)
        {
            uint h = 2166136261;
            foreach (char c in line)
                h = (h ^ c) * 16777619;
            string id = "event:" + t.Region + ":" + t.Town + ":" + NpcTownJournal.Day(line) + ":" + h.ToString("x8");
            int n;
            seen.TryGetValue(id, out n);
            seen[id] = n + 1;
            return n == 0 ? id : id + "#" + n;
        }

        /// <summary>A pin saved under the old place-in-list id moves to the stable id (once, on the first look).</summary>
        static void KeepPin(string oldId, string id)
        {
            List<string> tracked = NpcWorldStore.World.JournalTracked;
            int at = tracked.IndexOf(oldId);
            if (at < 0)
                return;
            tracked[at] = id;
            // #region agent log
            NpcHandover.Dbg("H184", "pin moved to stable id", "{\"old\":" + NpcHandover.Q(oldId) + ",\"id\":" + NpcHandover.Q(id) + "}");
            // #endregion
        }

        public static bool IsHearsay(string text)
        {
            string low = text.ToLowerInvariant();
            foreach (string h in Hearsay)
                if (low.Contains(h))
                    return true;
            return false;
        }

        /// <summary>Player stands in this town right now.</summary>
        static bool IsHere(string region, string town)
        {
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            return gps != null && gps.CurrentLocation.Loaded && town == gps.CurrentLocation.Name && region == gps.CurrentRegionName;
        }

        /// <summary>Recent in the town you are in; short window elsewhere so Other towns do not flood the tab.</summary>
        static bool StillOpen(bool here, int day, int today)
        {
            return today - day <= (here ? RecentDays : DistantDays);
        }

        // Reason: real trip lines use "set off for" / "selling their wares" / "went home", not only the four old stems.
        static bool IsRoutineLine(string text)
        {
            if (string.IsNullOrEmpty(text))
                return false;
            string low = text.ToLowerInvariant();
            return low.IndexOf(" set out to ") >= 0 || low.IndexOf(" set out for ") >= 0 ||
                   low.IndexOf(" set off for ") >= 0 || low.IndexOf(" left for ") >= 0 ||
                   low.IndexOf(" packed up ") >= 0 || low.IndexOf(" went home to ") >= 0 ||
                   low.IndexOf(" came back from ") >= 0 || low.IndexOf("selling their wares") >= 0 ||
                   low.IndexOf("sold their wares") >= 0 || low.IndexOf("apprenticed to ") >= 0;
        }

        static JEntry Talk(TownState t, TalkTopic topic, int today)
        {
            var e = new JEntry { Id = "talk:" + t.Region + ":" + t.Town + ":" + topic.Id, Cat = JCat.Events }.At(t.Region, t.Town);
            e.Title = "Town talk: " + NpcJournalText.Cap(topic.Claim);
            e.Received = topic.Day;
            e.Open = StillOpen(IsHere(t.Region, t.Town), Math.Max(topic.Day, topic.LastRoundDay), today);
            e.Status = JStatus.Reported;
            e.StatusText = "Talk";
            e.Source = "You told " + (string.IsNullOrEmpty(topic.Source) ? "someone" : topic.Source);
            e.Confirm = "Your own claim - the town talks it over; nothing confirms it";
            e.Person(topic.Source);
            e.Description = "What you told people in " + t.Town + ", and what they made of it.";
            e.Fact("Discussed", topic.Rounds + (topic.Rounds == 1 ? " time" : " times"));
            foreach (string v in topic.Views)
            {
                string[] f = v.Split('|');
                if (f.Length < 3)
                    continue;
                e.Person(f[0]);
                e.Note(-1, f[0] + " (" + (f[1] == "believe" ? "believes it" : f[1] == "doubt" ? "doubts it" : "unsure") + "): " + f[2]);
            }
            e.Summary = e.Confirm;
            e.Topic = 5;
            e.More = x => SeeAlso(x, DayOf(x));
            return e;
        }

        static JEntry FromCrisis(Crisis c)
        {
            string kind = c.Kind == NpcCrisis.Raid ? "Raid" : NpcJournalText.Cap(c.Kind);
            var e = new JEntry { Id = "crisis:" + c.Region + ":" + c.Town + ":" + c.Kind + ":" + c.StartDay, Cat = JCat.Events, Title = kind + " in " + c.Town }.At(c.Region, c.Town);
            e.EventDay = c.StartDay;
            e.Open = !c.Over;
            e.Status = c.Over ? JStatus.Done : JStatus.Urgent;
            e.StatusText = c.Over ? "Over" : "Happening now";
            e.Source = "The town of " + c.Town;
            e.Confirm = "Confirmed - it is happening in the town";
            e.Description = kind + " struck " + c.Town + " on " + NpcTownJournal.Date(c.StartDay, true) + (string.IsNullOrEmpty(c.Victim) ? "." : ". " + c.Victim + " was hit worst.");
            e.Person(c.Victim);
            e.Fact("Outcome", c.Over ? "Over" + (c.EndDay > 0 ? " on " + NpcTownJournal.Date(c.EndDay, true) : "") : "Still going on");
            if (!c.Over)
                e.Attention = kind + " in " + c.Town;
            e.Summary = e.StatusText;
            e.Topic = 3;
            e.More = Related;
            return e;
        }

        public static void AddHistory(List<JEntry> all)
        {
            List<LogEntry> notes = NpcStoryLog.OfKind("note");
            for (int i = notes.Count - 1; i >= 0; i--)
            {
                LogEntry n = notes[i];
                if (!n.Text.StartsWith(ResultPrefix))
                    continue;
                string body = n.Text.Substring(ResultPrefix.Length);
                int cut = body.IndexOf(". ", StringComparison.Ordinal);
                var e = new JEntry { Id = "result:" + n.Day + ":" + i, Cat = JCat.History, Open = false, Title = NpcJournalText.Cap(cut > 0 ? body.Substring(0, cut) : body) };
                string outcome = cut > 0 ? body.Substring(cut + 2) : "";
                e.EventDay = n.Day;
                e.Location = n.Place;
                int comma = n.Place.IndexOf(", ", StringComparison.Ordinal);
                e.Person(comma > 0 ? n.Place.Substring(0, comma) : "");
                e.Source = "A plan you made with " + (comma > 0 ? n.Place.Substring(0, comma) : "someone");
                e.Confirm = "Recorded when the plan ended";
                // Reason: NpcPlanOutcome titles every result "Plan failed: ", "Plan called off: ", "Errand done: " or
                // "Plan complete: ". Older saves wrote a called-off plan as "Plan failed: ... You gave up on it."
                bool failed = body.StartsWith("Plan failed: ");
                e.Status = body.StartsWith("Plan called off: ") || (failed && body.Contains("You gave up on it.")) ? JStatus.Cancelled :
                           failed ? JStatus.Failed : JStatus.Done;
                e.Description = outcome.Length > 0 ? outcome : "The record keeps no more than this.";
                e.Fact("Outcome", e.Description);
                e.Summary = NpcJournalText.When(n.Day);
                all.Add(e);
            }
            foreach (SagaState s in NpcWorldStore.World.Sagas)
            {
                if (!s.Ended)
                    continue;
                string[] last = s.Chapters.Count > 0 ? s.Chapters[s.Chapters.Count - 1].Split('|') : new string[0];
                var e = new JEntry { Id = "saga:" + s.Title, Cat = JCat.History, Open = false, Title = "Story: " + NpcJournalText.Story(s.Title), Location = s.Town, Status = JStatus.Done, StatusText = "Ended" };
                int day;
                if (last.Length > 0 && int.TryParse(last[0], out day))
                    e.EventDay = day;
                e.Person(s.GiverName);
                e.Source = "Your story with " + s.GiverName;
                e.Confirm = "Written as you lived it";
                e.Description = s.Premise;
                e.Fact("Outcome", last.Length > 2 ? last[2] : "Not recorded");
                foreach (string c in s.Chapters)
                {
                    string[] f = c.Split('|');
                    int d;
                    int.TryParse(f[0], out d);
                    if (f.Length > 2)
                        e.Note(d, f[1] + ": " + f[2]);
                }
                e.Summary = last.Length > 1 ? last[1] : s.Premise;
                all.Add(e);
            }
            AddFinishedQuests(all);
        }

        static void AddFinishedQuests(List<JEntry> all)
        {
            if (GameManager.Instance.PlayerEntity == null || GameManager.Instance.PlayerEntity.Notebook == null)
                return;
            string won = TextManager.Instance.GetLocalizedText("completedQuest");
            string ended = TextManager.Instance.GetLocalizedText("endedQuest");
            List<TextFile.Token[]> done = GameManager.Instance.PlayerEntity.Notebook.GetFinishedQuests();
            for (int i = done.Count - 1; i >= 0; i--)
            {
                TextFile.Token[] tk = done[i];
                if (tk == null || tk.Length == 0)
                    continue;
                string head = tk[0].text ?? "";
                // Reason: a long quest spills onto a second notebook entry that has no header of its own.
                bool headed = tk[0].formatting == TextFile.Formatting.TextHighlight;
                var rest = new TextFile.Token[Math.Max(0, tk.Length - (headed ? 1 : 0))];
                Array.Copy(tk, headed ? 1 : 0, rest, 0, rest.Length);
                var e = new JEntry { Id = "finished:" + i, Cat = JCat.History, Open = false, Title = headed ? head.Trim() : "Quest (continued)" };
                e.Source = "Daggerfall quest log";
                e.Confirm = "Kept by the game";
                bool success = headed && !string.IsNullOrEmpty(won) && head.Contains(won);
                bool failed = headed && !string.IsNullOrEmpty(ended) && head.Contains(ended);
                e.Status = success ? JStatus.Done : failed ? JStatus.Failed : JStatus.Info;
                e.StatusText = success ? "Completed" : failed ? "Ended" : "Finished";
                e.Description = NpcJournalQuests.Tokens(rest);
                e.Fact("Outcome", success ? "Completed" : failed ? "Ended without success" : "The log does not say");
                e.Summary = e.StatusText;
                all.Add(e);
            }
        }
    }
}
