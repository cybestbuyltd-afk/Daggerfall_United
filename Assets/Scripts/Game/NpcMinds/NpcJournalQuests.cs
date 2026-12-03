// NPC Minds - journal sources for the player's own work: Daggerfall quests, the living story, the town mystery, plans
// with townsfolk, promises and dungeon leads - each read straight from the quest machine or the saved world.
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static class NpcJournalQuests
    {
        const int SoonMinutes = 24 * 60;

        public static void AddQuests(List<JEntry> all)
        {
            QuestMachine qm = QuestMachine.Instance;
            if (qm == null)
                return;
            foreach (ulong uid in qm.GetAllActiveQuests())
            {
                Quest q = qm.GetQuest(uid);
                if (q == null || q.QuestComplete)
                    continue;
                Quest.LogEntry[] log = q.GetLogMessages();
                QuestGiverLink link = NpcWorldStore.FindQuest(q.QuestName);
                // Reason: quests with no log and no giver are the game's hidden helpers, which the old journal never showed either.
                if ((log == null || log.Length == 0) && link == null)
                    continue;
                all.Add(FromQuest(q, log, link));
            }
        }

        static JEntry FromQuest(Quest q, Quest.LogEntry[] log, QuestGiverLink link)
        {
            var e = new JEntry { Id = "quest:" + q.UID, Cat = JCat.Quests, Quest = q };
            e.Title = NpcJournalText.Cap(link != null && !string.IsNullOrEmpty(link.Title) ? link.Title : string.IsNullOrEmpty(q.DisplayName) ? "Quest" : q.DisplayName);
            NpcProfile g = link != null ? NpcProfileStore.FindByKey(link.NpcKey) : null;
            string giver = g != null ? g.Name : Questor(q);
            if (g != null)
            {
                e.PersonKey = g.Key;
                e.Location = g.Town;
                e.Fact("Find them at", NpcJobs.FindAt(g));
            }
            e.Fact("Quest giver", giver.Length > 0 ? giver : "Not recorded");
            e.Person(giver);
            e.Source = giver.Length > 0 ? "Given by " + giver : "Daggerfall quest";
            e.Confirm = "Quest log - kept by the game";
            e.Received = (int)(q.QuestStartTime.ToClassicDaggerfallTime() / 1440);
            Message last = null;
            if (log != null)
                foreach (Quest.LogEntry l in log)
                {
                    Message m = q.GetMessage(l.messageID);
                    string text = Text(m);
                    if (text.Length == 0)
                        continue;
                    e.Note(-1, text);
                    last = m;
                }
            e.Description = e.Updates.Count > 0 ? e.Updates[e.Updates.Count - 1].Text : "Do what " + (giver.Length > 0 ? giver : "the giver") + " asked, then go back to them.";
            e.Summary = e.Description;
            e.ObjectivesNote = "Daggerfall quests keep no list of objectives. The latest quest-log entry says what to do next.";
            Deadline(e, q);
            e.Fact("Reward", "Not recorded - the quest log names it when the giver did.");
            Place place = LastPlace(last);
            if (place != null && !string.IsNullOrEmpty(place.SiteDetails.locationName))
            {
                e.MapRegion = place.SiteDetails.regionName;
                e.MapPlace = place.SiteDetails.locationName;
                e.Location = place.SiteDetails.locationName + ", " + place.SiteDetails.regionName;
                if (place.SiteDetails.siteType == SiteTypes.Building && place.SiteDetails.buildingKey != 0)
                {
                    e.BuildingKey = place.SiteDetails.buildingKey;
                    e.BuildingName = place.SiteDetails.buildingName ?? "";
                    if (e.BuildingName.Length > 0)
                        e.Location = e.BuildingName + ", " + e.Location;
                }
            }
            e.Status = e.Attention.Length > 0 ? JStatus.Urgent : JStatus.Active;
            return e;
        }

        static void Deadline(JEntry e, Quest q)
        {
            int least = int.MaxValue;
            QuestResource[] clocks = q.GetAllResources(typeof(Clock));
            if (clocks != null)
                foreach (QuestResource r in clocks)
                {
                    Clock c = r as Clock;
                    if (c != null && c.Enabled && !c.Finished && c.RemainingTimeInSeconds < least)
                        least = c.RemainingTimeInSeconds;
                }
            if (least == int.MaxValue)
            {
                e.Fact("Deadline", "None running");
                return;
            }
            int minutes = least / 60, days = minutes / 1440, hours = (minutes % 1440) / 60;
            int today = NpcProfileStore.CurrentDay();
            int dueDay = today + (NpcProfileStore.CurrentMinute() % 1440 + minutes) / 1440;
            e.Fact("Deadline", (days > 0 ? days + " days " : "") + hours + " hours left - by " + NpcTownJournal.Date(dueDay, true));
            if (minutes <= SoonMinutes)
                e.Attention = "Less than a day left";
        }

        static string Questor(Quest q)
        {
            QuestResource[] people = q.GetAllResources(typeof(Person));
            if (people != null)
                foreach (QuestResource r in people)
                {
                    Person p = r as Person;
                    if (p != null && p.IsQuestor && !string.IsNullOrEmpty(p.DisplayName))
                        return p.DisplayName;
                }
            return "";
        }

        public static Place LastPlace(Message m)
        {
            if (m == null)
                return null;
            QuestResource[] res = new QuestMacroHelper().GetMessageResources(m);
            Place last = null;
            if (res != null)
                foreach (QuestResource r in res)
                    if (r is Place)
                        last = (Place)r;
            return last;
        }

        public static string Text(Message m)
        {
            if (m == null)
                return "";
            return Tokens(m.GetTextTokens());
        }

        public static string Tokens(TextFile.Token[] tokens)
        {
            var sb = new StringBuilder();
            if (tokens != null)
                foreach (TextFile.Token tk in tokens)
                    if (!string.IsNullOrEmpty(tk.text))
                        sb.Append(sb.Length > 0 ? " " : "").Append(tk.text.Trim());
            return sb.ToString().Trim();
        }

        public static void AddStory(List<JEntry> all)
        {
            SagaState s = NpcSaga.Active;
            if (s == null)
                return;
            var e = new JEntry { Id = "saga:" + s.Title, Cat = JCat.Quests, Saga = s, Title = NpcJournalText.Story(s.Title), Location = s.Town, PersonKey = s.GiverKey };
            e.Description = s.Premise;
            e.Source = "Your story with " + s.GiverName;
            e.Confirm = "Written as you live it";
            e.Fact("Quest giver", s.GiverName);
            e.Person(s.GiverName);
            foreach (string c in s.Cast)
                e.Person(c);
            foreach (string c in s.Chapters)
            {
                string[] f = c.Split('|');
                int day;
                int.TryParse(f[0], out day);
                if (e.Received < 0 && f.Length > 1)
                    e.Received = day;
                e.Step(f.Length > 1 ? f[1] : c, JStep.Done);
                if (f.Length > 2)
                    e.Note(day, f[1] + ": " + f[2]);
            }
            string goal = s.Next != null ? "Talk to " + s.GiverName + " - they have the next part of the story." : s.Objective;
            e.Step(goal, JStep.Now);
            e.Summary = string.IsNullOrEmpty(goal) ? s.Premise : goal;
            e.Fact("Deadline", "None");
            e.Fact("Reward", "Not recorded");
            if (s.Next != null)
                e.Attention = s.GiverName + " has the next part";
            e.Status = JStatus.Active;
            all.Add(e);
        }

        public static void AddCase(List<JEntry> all)
        {
            Mystery m = NpcMystery.Case;
            if (m == null)
                return;
            var e = new JEntry { Id = "case:" + m.Town + ":" + m.StartDay, Cat = JCat.Quests, Case = m, Title = NpcMystery.Title(m), Location = m.Town };
            e.Received = m.StartDay;
            e.EventDay = m.StartDay;
            e.Source = "The town of " + m.Town;
            e.Confirm = "It really happened - who did it is yours to find";
            foreach (string key in m.Suspects)
            {
                NpcProfile p = NpcProfileStore.FindByKey(key);
                if (p != null)
                    e.Person(p.Name);
            }
            e.Description = "It happened in " + m.Town + " on " + NpcTownJournal.Date(m.StartDay, true) + ". Ask people what they saw, then accuse the one you think did it.";
            foreach (string f in m.Found)
                e.Step(f, JStep.Done);
            e.Step("Accuse the one who did it.", JStep.Now);
            e.Summary = m.Found.Count + " clue" + (m.Found.Count == 1 ? "" : "s") + " found so far.";
            e.Fact("Suspects", e.People.Count > 0 ? string.Join(", ", e.People.ToArray()) : "Not known yet");
            e.Status = JStatus.Active;
            all.Add(e);
        }

        public static void AddPlans(List<JEntry> all)
        {
            int now = NpcProfileStore.CurrentMinute();
            foreach (ActivePlan a in NpcPlan.All)
            {
                var e = new JEntry { Id = "plan:" + a.OwnerKey + ":" + a.Goal, Cat = a.Story ? JCat.Quests : JCat.Plans, Plan = a, PersonKey = a.OwnerKey };
                e.Title = NpcJournalText.Cap(a.Goal);
                e.At(a.Region, a.Town);
                PlanStep at = a.Waiting ? null : NpcPlan.Next(a);
                if (at != null && at.Building != 0)
                {
                    e.BuildingKey = at.Building;
                    e.BuildingName = at.Place ?? "";
                }
                e.Person(a.OwnerName);
                foreach (string ally in a.Allies)
                    e.Person(ally.Split('|')[0]);
                e.Source = a.Own ? a.OwnerName + "'s own deed" : a.Source == "player_asked" ? "You asked " + a.OwnerName : "Agreed with " + a.OwnerName;
                e.Confirm = "Agreed in conversation - progress is checked by the game";
                e.Description = !string.IsNullOrEmpty(a.Outcome) ? "If it works: " + a.Outcome.TrimEnd('.') + "." : "What you agreed with " + a.OwnerName + ".";
                PlanStep next = a.Waiting ? null : NpcPlan.Next(a);
                foreach (PlanStep s in a.Steps)
                    e.Step(NpcJournalText.Cap(NpcPlan.Describe(s)) + (s.Skipped ? " - could not be done" : ""),
                           s.Skipped ? JStep.Failed : s.Done ? JStep.Done : s == next ? JStep.Now : JStep.Todo);
                string nextText = a.Waiting ? "Waiting - it starts when the plan before it ends." : NpcPlanTrack.Objective(a);
                e.Summary = nextText;
                e.Fact("Participants", string.Join(", ", e.People.ToArray()));
                e.Fact("Next step", nextText);
                NpcProfile after = a.Waiting ? NpcProfileStore.FindByKey(a.AfterKey) : null;
                e.Fact("Depends on", a.Waiting ? "The plan with " + (after != null ? after.Name : "someone else") + " must end first" : "Nothing - it can go ahead");
                if (a.Progress != null)
                    foreach (string p in a.Progress)
                        e.Note(-1, p);
                e.Received = SetOutDay(a);
                e.Status = a.Waiting ? JStatus.Waiting : JStatus.Active;
                if (a.UntilMinute > 0 && !a.Waiting)
                {
                    int left = a.UntilMinute - now;
                    e.Fact("Deadline", left <= 0 ? "Time is up" : "About " + Mathf.Max(1, Mathf.RoundToInt(left / 60f)) + " hours left");
                    if (left <= 6 * 60)
                    {
                        e.Attention = left <= 0 ? "Time is up" : "Only hours left";
                        e.Status = JStatus.Urgent;
                    }
                }
                all.Add(e);
            }
        }

        /// <summary>The day the town journal recorded the plan setting out, or -1.</summary>
        static int SetOutDay(ActivePlan a)
        {
            TownState t = NpcWorldStore.World.Towns.Find(x => x.Town == a.Town && x.Region == a.Region);
            if (t == null)
                return -1;
            for (int i = t.Journal.Count - 1; i >= 0; i--)
                if (t.Journal[i].Contains(" set out: ") && t.Journal[i].Contains(a.OwnerName) &&
                    t.Journal[i].IndexOf(a.Goal, StringComparison.OrdinalIgnoreCase) >= 0)
                    return NpcTownJournal.Day(t.Journal[i]);
            return -1;
        }

        public static void AddPromises(List<JEntry> all)
        {
            int today = NpcProfileStore.CurrentDay();
            foreach (NpcProfile p in NpcProfileStore.All())
            {
                if (p.Promises == null || p.Promises.Count == 0 || p.Key.Contains("|past"))
                    continue;
                foreach (NpcPromise pr in p.Promises)
                {
                    bool mine = pr.By == "player";
                    var e = new JEntry { Id = "promise:" + p.Key + ":" + pr.Day + ":" + pr.Text, Cat = pr.Done ? JCat.History : JCat.Plans, PersonKey = p.Key, Location = p.Town };
                    e.Title = mine ? "You promised " + NpcJournalText.First(p.Name) + ": " + pr.Text : NpcJournalText.First(p.Name) + " promised you: " + pr.Text;
                    e.Person(p.Name);
                    e.Source = mine ? "Your word to " + p.Name : p.Name + "'s word to you";
                    e.Confirm = "Said in conversation";
                    e.Received = pr.Day;
                    e.Fact("Due", NpcTownJournal.Date(pr.DueDay, true));
                    e.Fact("Participants", mine ? "You, for " + p.Name : p.Name + ", for you");
                    if (pr.Done)
                    {
                        e.Open = false;
                        e.Status = JStatus.Info;
                        e.StatusText = pr.Outcome == NpcOwnWordKeep.Kept ? "Kept" : pr.Outcome == NpcOwnWordKeep.Broken ? "Broken" : pr.Outcome == NpcOwnWordKeep.Lapsed ? "Lapsed" : "Settled";
                        e.Description = pr.Outcome == NpcOwnWordKeep.Kept ? p.Name + " kept this promise." :
                                        pr.Outcome == NpcOwnWordKeep.Broken ? p.Name + " did not keep this promise." :
                                        pr.Outcome == NpcOwnWordKeep.Lapsed ? "This promise lapsed: it was called off, or nobody came back for it." :
                                        "This promise was settled. The record does not say whether it was kept.";
                        e.Summary = e.Description;
                        all.Add(e);
                        continue;
                    }
                    if (p.Status == "dead")
                        continue;
                    int days = pr.DueDay - today;
                    e.Description = mine ? "Keep it, then tell " + NpcJournalText.First(p.Name) + " (or admit you could not)." : "Ask " + NpcJournalText.First(p.Name) + " about it when it is due.";
                    e.Fact("Next step", e.Description);
                    e.Summary = days < 0 ? "Overdue by " + (-days) + (days == -1 ? " day" : " days") : days == 0 ? "Due today" : "Due in " + days + (days == 1 ? " day" : " days");
                    e.Status = JStatus.Active;
                    if (mine && days <= 1)
                    {
                        e.Attention = days < 0 ? "Overdue - " + NpcJournalText.First(p.Name) + " is waiting" : days == 0 ? "Due today" : "Due tomorrow";
                        e.Status = JStatus.Urgent;
                    }
                    all.Add(e);
                }
            }
        }

        public static void AddLeads(List<JEntry> all)
        {
            foreach (string l in NpcWorldStore.World.Leads)
            {
                string[] f = l.Split('|');
                if (f.Length < 9)
                    continue;
                bool open = f[8] == "open";
                int day, count;
                int.TryParse(f[7], out day);
                int.TryParse(f[4], out count);
                var e = new JEntry { Id = "lead:" + f[0] + ":" + f[1] + ":" + f[2] + ":" + f[7], Cat = open ? JCat.Leads : JCat.History, Open = open };
                e.Title = (f[2] == NpcLeads.Treasure ? "Treasure in " : "Creatures in ") + f[1];
                e.Location = f[1] + ", " + f[0];
                e.MapRegion = f[0];
                e.MapPlace = f[1];
                e.Person(f[5]);
                e.Source = f[5] + " of " + f[6];
                e.Received = day;
                e.Fact("Reported location", f[1] + " in " + f[0]);
                e.Fact("Told by", f[5] + " of " + f[6]);
                if (open)
                {
                    e.Status = JStatus.Reported;
                    e.Confirm = "Reported by " + f[5] + " - not yet confirmed. Go there to see.";
                    e.Fact("Verification", "Not visited yet");
                    e.Description = f[5] + " told you " + (f[2] == NpcLeads.Treasure ? "there is treasure" : "something lives") + " in " + f[1] + ". Travel there (find it on the travel map) and go inside.";
                    e.Step("Travel to " + f[1], JStep.Now);
                    e.Step(f[2] == NpcLeads.Treasure ? "Find the treasure inside" : "Find what lives inside", JStep.Todo);
                }
                else
                {
                    e.Status = JStatus.Done;
                    e.StatusText = "Found";
                    e.Confirm = "Confirmed - you found it there";
                    e.Fact("Verification", "You went there and found it");
                    e.Description = "You went to " + f[1] + " and found what " + f[5] + " told of.";
                    e.Step("Travel to " + f[1], JStep.Done);
                    e.Step(f[2] == NpcLeads.Treasure ? "Find the treasure inside" : "Find what lives inside", JStep.Done);
                }
                e.Summary = e.Confirm;
                all.Add(e);
            }
        }
    }
}
