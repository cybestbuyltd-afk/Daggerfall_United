// NPC Minds - the Tasks journal (J). The list shows every task grouped by kind (overdue ones in orange); a task's page
// shows who gave it, where to find them, what to do now, and every step - done steps greyed out and struck through.
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using FullSerializer;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public class NpcTasksWindow : NpcMenuWindow
    {
        public static readonly Color Orange = new Color(1f, 0.6f, 0.2f), Grey = new Color(0.55f, 0.55f, 0.55f);

        public NpcTasksWindow(IUserInterfaceManager uiManager, IUserInterfaceWindow previous) : base(uiManager, previous) { }

        protected override void Build()
        {
            List<TaskView> tasks = NpcTasks.Collect();
            int open = tasks.FindAll(t => t.Group != NpcTasks.Finished).Count;
            Heading("TASKS (" + open + " open)", "Everything you agreed to do, grouped by kind. Pick a task to see who gave it, where they are, what to do now and every step.");
            foreach (string group in NpcTasks.Groups)
            {
                List<TaskView> rows = tasks.FindAll(t => t.Group == group);
                if (rows.Count == 0)
                    continue;
                Heading(group + " (" + rows.Count + ")", NpcTasks.Explain(group));
                foreach (TaskView t in rows)
                {
                    TaskView task = t;
                    Color color = t.Overdue ? Orange : group == NpcTasks.Finished ? Grey : DaggerfallUI.DaggerfallDefaultTextColor;
                    Row((t.Overdue ? "! " : "  ") + t.Title, () => uiManager.PushWindow(new NpcTaskPage(uiManager, this, task)), color);
                }
            }
            if (tasks.Count == 0)
                Row("  (nothing yet - talk to people)", null);

            Heading("More", null);
            int today = NpcProfileStore.CurrentDay();
            Row("? Help - what you can do", () => uiManager.PushWindow(new NpcHelpWindow(uiManager, this)));
            Row("Story book (" + NpcStoryBook.Chapters.Count + " chapters)", () => uiManager.PushWindow(new NpcStoryBookWindow(uiManager, this)));
            Row("Today so far (" + NpcStoryLog.For(today).Count + ")", () => Read("Today so far - " + NpcTownJournal.Date(today, true), NpcStoryLog.TodayPages(today)));
            Row("Notes, stories and town journals", () => uiManager.PushWindow(new TownListWindow(uiManager, this)));
        }

        /// <summary>Shows the list again after a task changed (started, given up).</summary>
        public void Reopen()
        {
            IUserInterfaceWindow previous = PreviousWindow;
            CloseWindow();
            uiManager.PushWindow(new NpcTasksWindow(uiManager, previous));
        }
    }

    /// <summary>One task on its own page, wrapped to fit, with buttons to act on it.</summary>
    public class NpcTaskPage : DaggerfallPopupWindow
    {
        const float BoxX = 14f, BoxY = 8f, BoxWidth = 292f, BoxHeight = 184f, Pad = 6f, LineHeight = 8f;
        const int PageLines = 19;
        static readonly Color Gold = new Color(0.95f, 0.8f, 0.4f), Text = new Color(0.9f, 0.9f, 0.85f), Green = new Color(0.55f, 1f, 0.55f);

        struct Line
        {
            public string Text;
            public Color Color;
            public bool Strike;
        }

        readonly NpcTasksWindow list;
        readonly TaskView task;
        readonly List<Line> lines = new List<Line>();
        Panel box;
        int page;

        public NpcTaskPage(IUserInterfaceManager uiManager, NpcTasksWindow list, TaskView task) : base(uiManager, list)
        {
            this.list = list;
            this.task = task;
        }

        protected override void Setup()
        {
            base.Setup();
            box = DaggerfallUI.AddPanel(new Rect(BoxX, BoxY, BoxWidth, BoxHeight), NativePanel);
            box.BackgroundColor = new Color(0.05f, 0.05f, 0.08f, 0.94f);
            box.Outline.Enabled = true;
            Compose();
            Show();
        }

        void Compose()
        {
            Add(task.Title, Gold, false);
            if (task.Giver.Length > 0)
                Add((task.Group == NpcTasks.Finished ? "With " : "From ") + task.Giver + (task.Town.Length > 0 ? " of " + task.Town : "") +
                    (task.FindAt.Length > 0 ? " - find them at " + task.FindAt : "") + ".", Text, false);
            if (task.Due.Length > 0)
                Add(task.Due, task.Overdue ? NpcTasksWindow.Orange : Text, false);
            if (task.About.Length > 0)
                Add(task.About, Text, false);
            if (task.Now.Length > 0)
            {
                Blank();
                Add("NOW: " + task.Now, Green, false);
            }
            if (task.Steps.Count > 0)
            {
                Blank();
                Add("Steps:", Gold, false);
                foreach (TaskStep s in task.Steps)
                    Add((s.Now ? "> " : s.Failed ? "x " : "- ") + s.Text, s.Done ? NpcTasksWindow.Grey : s.Failed ? NpcTasksWindow.Orange : s.Now ? Green : Text, s.Done);
            }
            if (task.Happened.Count > 0)
            {
                Blank();
                Add(task.Group == NpcTasks.Jobs ? "Quest log:" : "What happened so far:", Gold, false);
                foreach (string h in task.Happened)
                    Add("  " + h, Text, false);
            }
            if (task.Result.Length > 0)
            {
                Blank();
                Add("What came of it:", Gold, false);
                Add(task.Result, Text, false);
            }
        }

        void Add(string text, Color color, bool strike)
        {
            foreach (string row in NpcHud.Wrap(text, BoxWidth - Pad * 2))
                lines.Add(new Line { Text = row, Color = color, Strike = strike });
        }

        void Blank()
        {
            lines.Add(new Line { Text = "", Color = Text });
        }

        int Pages { get { return Mathf.Max(1, (lines.Count + PageLines - 1) / PageLines); } }

        void Show()
        {
            box.Components.Clear();
            DaggerfallFont font = DaggerfallUI.DefaultFont;
            float y = Pad;
            for (int i = page * PageLines; i < lines.Count && i < (page + 1) * PageLines; i++, y += LineHeight)
            {
                Line l = lines[i];
                if (l.Text.Length == 0)
                    continue;
                TextLabel label = DaggerfallUI.AddTextLabel(font, new Vector2(Pad, y), l.Text, box);
                label.TextColor = l.Color;
                if (l.Strike)
                {
                    Panel strike = DaggerfallUI.AddPanel(new Rect(Pad, y + 3f, font.CalculateTextWidth(l.Text, Vector2.one), 1f), box);
                    strike.BackgroundColor = l.Color;
                }
            }
            Buttons();
        }

        void Buttons()
        {
            float x = Pad, y = BoxHeight - Pad - LineHeight + 2f;
            if (Pages > 1)
            {
                Button(ref x, y, "Page " + (page + 1) + "/" + Pages + " >", () => { page = (page + 1) % Pages; Show(); });
            }
            ActivePlan plan = task.Plan;
            if (plan != null && plan.Waiting)
                Button(ref x, y, "[Start now]", () => { NpcPlanQueue.StartNow(plan); Done(); });
            // Reason: the old journal let the player walk away from a story; the task page had no way to.
            if (plan != null || (task.Saga != null && !task.Saga.Ended))
                Button(ref x, y, "[Give up]", ConfirmGiveUp);
            if (task.Case != null)
                Button(ref x, y, "[Open case]", () => uiManager.PushWindow(new NpcMysteryWindow(uiManager, this, task.Case)));
            if (task.GiverKey.Length > 0 && task.Group != NpcTasks.Finished)
                Button(ref x, y, "[Mark " + task.Giver.Split(' ')[0] + "]", MarkGiver);
            Button(ref x, y, "[Back]", CloseWindow);
        }

        void Button(ref float x, float y, string text, System.Action click)
        {
            TextLabel label = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(x, y), text, box);
            label.TextColor = Gold;
            label.OnMouseClick += (sender, position) => click();
            x += DaggerfallUI.DefaultFont.CalculateTextWidth(text, Vector2.one) + 8f;
        }

        void ConfirmGiveUp()
        {
            var confirm = new DaggerfallMessageBox(uiManager, this, true);
            confirm.SetText(new[] { task.Plan != null ? "Give up this plan?" : "Walk away from this story?", task.Title, "", task.Giver + " will remember it." });
            confirm.AddButton(DaggerfallMessageBox.MessageBoxButtons.Yes);
            confirm.AddButton(DaggerfallMessageBox.MessageBoxButtons.No, true);
            confirm.OnButtonClick += (sender, button) =>
            {
                sender.CloseWindow();
                if (button != DaggerfallMessageBox.MessageBoxButtons.Yes)
                    return;
                if (task.Plan != null)
                    NpcPlan.Abandon(task.Plan);
                else
                    NpcSaga.Abandon();
                Done();
            };
            confirm.Show();
        }

        void MarkGiver()
        {
            NpcProfile g = NpcProfileStore.FindByKey(task.GiverKey);
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            if (g == null)
                return;
            if (g.Status == "dead" || g.Status == "away" || g.Status == "jailed" || g.Status == "exiled")
                NpcHud.Say(g.Name + " cannot be found now (" + g.Status + ").", 3f);
            else if (!gps.CurrentLocation.Loaded || g.Town != gps.CurrentLocation.Name || g.Region != gps.CurrentRegionName)
                NpcHud.Say(g.Name + " is in " + g.Town + ". Travel there first.", 3f);
            else if (GameManager.Instance.PlayerEnterExit.IsPlayerInside)
                NpcHud.Say("Go outside - " + g.Name + " is marked when you are in the streets.", 3f);
            else
            {
                NpcJobs.MarkPerson(g, gps);
                NpcHud.Say(g.Name + " is marked.", 2f);
            }
        }

        void Done()
        {
            CloseWindow();
            list.Reopen();
        }
    }
}
