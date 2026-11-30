// NPC Minds - the Tasks journal's data. Everything the player has agreed to do, gathered in one shape from plans with
// townsfolk, NPC jobs, living stories, promises, dungeon leads and the town mystery, plus the results of finished plans.
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game.Questing;

namespace NpcMinds
{
    public class TaskStep
    {
        public string Text = "";
        public bool Done;
        public bool Failed;                               // passed by because it could not happen
        public bool Now;                                  // the step to do next
    }

    public class TaskView
    {
        public string Group = "";
        public string Title = "";
        public string Giver = "";
        public string GiverKey = "";
        public string FindAt = "";                        // where the giver can be found
        public string Town = "";
        public string About = "";                         // why / what success brings
        public string Now = "";                           // what to do next, in one line
        public string Due = "";
        public bool Overdue;
        public List<TaskStep> Steps = new List<TaskStep>();
        public List<string> Happened = new List<string>();
        public string Result = "";                        // finished tasks: what came of it
        public ActivePlan Plan;                           // plans: lets the page start or give it up
        public SagaState Saga;                            // open stories: lets the page walk away from it
        public Mystery Case;                              // the mystery: lets the page open the case
    }

    public static class NpcTasks
    {
        public const string Stories = "Your stories", Plans = "Plans with townsfolk", Jobs = "Jobs", Cases = "Mystery",
            Promises = "Promises", Leads = "Dungeon leads", Finished = "Finished lately";
        public static readonly string[] Groups = { Stories, Plans, Jobs, Cases, Promises, Leads, Finished };
        const int MaxFinished = 8, MaxHappened = 6;
        const string ResultPrefix = "Plan result: ";

        /// <summary>Every task, in group order. A broken source is skipped so the rest still shows.</summary>
        public static List<TaskView> Collect()
        {
            var all = new List<TaskView>();
            Try(all, AddStories, "stories");
            Try(all, AddPlans, "plans");
            Try(all, AddJobs, "jobs");
            Try(all, AddCase, "mystery");
            Try(all, AddPromises, "promises");
            Try(all, AddLeads, "leads");
            Try(all, AddFinished, "finished");
            return all;
        }

        public static string Explain(string group)
        {
            switch (group)
            {
                case Stories: return "Your own main quests, written as you play them. The giver has the next part.";
                case Plans: return "What you agreed to do together with townsfolk. Open one to see every step; done steps are struck through.";
                case Jobs: return "Jobs people gave you. They stay marked in their town until the job is done or given up.";
                case Cases: return "A crime in town. Ask people what they saw, then accuse the one you think did it.";
                case Promises: return "Promises between you and townsfolk. Keeping them builds trust; breaking them hurts.";
                case Leads: return "Rumours about dungeons. They are true: go there and see.";
                default: return "What came of the tasks you finished lately.";
            }
        }

        static void Try(List<TaskView> all, Action<List<TaskView>> add, string what)
        {
            try { add(all); }
            catch (Exception ex) { Debug.LogWarning("NPC Minds tasks (" + what + "): " + ex.Message); }
        }

        static void AddPlans(List<TaskView> all)
        {
            int now = NpcProfileStore.CurrentMinute();
            foreach (ActivePlan a in NpcPlan.All)
            {
                var t = new TaskView { Group = a.Story ? Stories : Plans, Title = Cap(a.Goal), Giver = a.OwnerName, GiverKey = a.OwnerKey, Town = a.Town, Plan = a };
                t.FindAt = WhereIs(a.OwnerKey);
                if (!string.IsNullOrEmpty(a.Outcome))
                    t.About = "If it works: " + a.Outcome.TrimEnd('.') + ".";
                PlanStep next = a.Waiting ? null : NpcPlan.Next(a);
                t.Now = a.Waiting ? "Waiting - it starts when the plan before it ends, or pick Start now." : NpcPlanTrack.Objective(a);
                foreach (PlanStep s in a.Steps)
                    t.Steps.Add(new TaskStep { Text = Cap(NpcPlan.Describe(s)) + (s.Skipped ? " - could not be done" : ""), Done = s.Done && !s.Skipped, Failed = s.Skipped, Now = s == next });
                if (a.Allies.Count > 0)
                    t.Happened.Add("With you: " + string.Join(", ", a.Allies.ConvertAll(x => x.Split('|')[0]).ToArray()));
                if (a.Progress != null)
                    for (int i = Mathf.Max(0, a.Progress.Count - MaxHappened); i < a.Progress.Count; i++)
                        t.Happened.Add(a.Progress[i]);
                if (a.UntilMinute > 0 && !a.Waiting)
                {
                    int left = a.UntilMinute - now;
                    t.Overdue = left <= 0;
                    t.Due = t.Overdue ? "Time is up." : "About " + Mathf.Max(1, Mathf.RoundToInt(left / 60f)) + " hours left.";
                }
                all.Add(t);
            }
        }

        static void AddStories(List<TaskView> all)
        {
            SagaState s = NpcSaga.Active;
            if (s == null)
                return;
            var t = new TaskView { Group = Stories, Title = s.Title, Giver = s.GiverName, GiverKey = s.GiverKey, Town = s.Town, About = s.Premise, Saga = s };
            t.FindAt = WhereIs(s.GiverKey);
            foreach (string c in s.Chapters)
            {
                string[] f = c.Split('|');
                t.Steps.Add(new TaskStep { Text = f.Length > 1 ? f[1] : c, Done = true });
            }
            string goal = s.Next != null ? "Talk to " + s.GiverName + " - they have the next part of the story." : s.Objective;
            if (!string.IsNullOrEmpty(goal))
                t.Steps.Add(new TaskStep { Text = goal, Now = true });
            t.Now = goal;
            all.Add(t);
        }

        static void AddJobs(List<TaskView> all)
        {
            var quests = new List<Quest>();
            var links = new List<QuestGiverLink>();
            NpcJobs.ForTasks(quests, links);
            for (int i = 0; i < quests.Count; i++)
            {
                Quest q = quests[i];
                NpcProfile g = NpcProfileStore.FindByKey(links[i].NpcKey);
                var t = new TaskView { Group = Jobs, Title = Cap(string.IsNullOrEmpty(links[i].Title) ? q.DisplayName : links[i].Title) };
                if (g != null)
                {
                    t.Giver = g.Name;
                    t.GiverKey = g.Key;
                    t.Town = g.Town;
                    t.FindAt = NpcJobs.FindAt(g);
                }
                Quest.LogEntry[] log = q.GetLogMessages();
                if (log != null)
                    foreach (Quest.LogEntry e in log)
                    {
                        string text = MessageText(q.GetMessage(e.messageID));
                        if (text.Length > 0)
                            t.Happened.Add(text);
                    }
                t.Now = t.Happened.Count > 0 ? t.Happened[t.Happened.Count - 1] : "Do what " + (t.Giver.Length > 0 ? t.Giver : "the giver") + " asked, then go back to them.";
                all.Add(t);
            }
        }

        static string MessageText(Message m)
        {
            if (m == null)
                return "";
            TextFile.Token[] tokens = m.GetTextTokens();
            var sb = new StringBuilder();
            if (tokens != null)
                foreach (TextFile.Token tk in tokens)
                    if (!string.IsNullOrEmpty(tk.text))
                        sb.Append(sb.Length > 0 ? " " : "").Append(tk.text.Trim());
            return sb.ToString().Trim();
        }

        static void AddCase(List<TaskView> all)
        {
            Mystery m = NpcMystery.Case;
            if (m == null)
                return;
            var names = new List<string>();
            foreach (string key in m.Suspects)
            {
                NpcProfile s = NpcProfileStore.FindByKey(key);
                if (s != null)
                    names.Add(s.Name);
            }
            var t = new TaskView { Group = Cases, Title = NpcMystery.Title(m), Town = m.Town, Case = m };
            t.About = "It happened in " + m.Town + " on " + NpcTownJournal.Date(m.StartDay, true) + "." +
                      (names.Count > 0 ? " Suspects: " + string.Join(", ", names.ToArray()) + "." : "");
            foreach (string f in m.Found)
                t.Steps.Add(new TaskStep { Text = f, Done = true });
            t.Now = "Ask people in " + m.Town + " what they saw. When you are sure, open the case and accuse someone.";
            t.Steps.Add(new TaskStep { Text = "Accuse the one who did it.", Now = true });
            all.Add(t);
        }

        static void AddPromises(List<TaskView> all)
        {
            int today = NpcProfileStore.CurrentDay();
            foreach (NpcProfile p in NpcProfileStore.All())
            {
                if (p.Promises == null || p.Promises.Count == 0 || p.Status == "dead" || p.Key.Contains("|past"))
                    continue;
                foreach (NpcPromise pr in p.Promises)
                {
                    if (pr.Done)
                        continue;
                    bool mine = pr.By == "player";
                    var t = new TaskView { Group = Promises, Giver = p.Name, GiverKey = p.Key, Town = p.Town };
                    t.Title = mine ? "You promised " + First(p.Name) + ": " + pr.Text : First(p.Name) + " promised you: " + pr.Text;
                    t.Overdue = mine && today > pr.DueDay;
                    int days = pr.DueDay - today;
                    t.Due = t.Overdue ? "Overdue - " + First(p.Name) + " is waiting." : days <= 0 ? "Due today." : "Due in " + days + (days == 1 ? " day." : " days.");
                    t.Now = mine ? "Keep it, then tell " + First(p.Name) + " (or admit you could not)." : "Ask " + First(p.Name) + " about it when it is due.";
                    if (mine)
                        t.FindAt = NpcJobs.FindAt(p);
                    all.Add(t);
                }
            }
        }

        static void AddLeads(List<TaskView> all)
        {
            foreach (string l in NpcWorldStore.World.Leads)
            {
                string[] f = l.Split('|');
                if (f.Length < 9 || f[8] != "open")
                    continue;
                var t = new TaskView { Group = Leads, Giver = f[5], Town = f[6] };
                t.Title = (f[2] == NpcLeads.Treasure ? "Treasure in " : "Creatures in ") + f[1];
                t.About = f[5] + " of " + f[6] + " told you about it.";
                t.Now = "Travel to " + f[1] + " in " + f[0] + " (find it on the travel map) and go inside.";
                all.Add(t);
            }
        }

        static void AddFinished(List<TaskView> all)
        {
            List<LogEntry> notes = NpcStoryLog.OfKind("note");
            int shown = 0;
            for (int i = notes.Count - 1; i >= 0 && shown < MaxFinished; i--)
            {
                LogEntry e = notes[i];
                if (!e.Text.StartsWith(ResultPrefix))
                    continue;
                string body = e.Text.Substring(ResultPrefix.Length);
                int cut = body.IndexOf(". ", StringComparison.Ordinal);
                var t = new TaskView { Group = Finished, Title = cut > 0 ? body.Substring(0, cut) : body, Result = cut > 0 ? body.Substring(cut + 2) : "" };
                int comma = e.Place.IndexOf(", ", StringComparison.Ordinal);
                t.Giver = comma > 0 ? e.Place.Substring(0, comma) : e.Place;
                t.Town = comma > 0 ? e.Place.Substring(comma + 2) : "";
                t.Due = "Finished " + NpcTownJournal.Date(e.Day, true) + ".";
                all.Add(t);
                shown++;
            }
            foreach (SagaState s in NpcWorldStore.World.Sagas)
                if (s.Ended && shown++ < MaxFinished)
                {
                    string[] last = s.Chapters.Count > 0 ? s.Chapters[s.Chapters.Count - 1].Split('|') : new string[0];
                    all.Add(new TaskView { Group = Finished, Title = "Story: " + s.Title, Giver = s.GiverName, Town = s.Town, About = s.Premise, Result = last.Length > 2 ? last[2] : "" });
                }
        }

        static string WhereIs(string key)
        {
            NpcProfile p = string.IsNullOrEmpty(key) ? null : NpcProfileStore.FindByKey(key);
            return p != null ? NpcJobs.FindAt(p) : "";
        }

        static string First(string name)
        {
            return string.IsNullOrEmpty(name) ? "them" : name.Split(' ')[0];
        }

        static string Cap(string s)
        {
            return string.IsNullOrEmpty(s) ? "" : char.ToUpper(s[0]) + s.Substring(1);
        }
    }
}
