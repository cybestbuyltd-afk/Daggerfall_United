// NPC Minds - plans tracked like quests: an objective line on screen (what to do now, where, by when), the place of the
// next step marked on the map with the guide marker, and a log of what really happened so far.
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcPlanTrack
    {
        const int MaxProgress = 12;
        const float CheckSeconds = 1f;

        static GUIStyle style;
        static float nextCheck;
        static readonly HashSet<PlanStep> marked = new HashSet<PlanStep>();
        static string markedTown = "";
        const int MaxShown = 4;

        /// <summary>Adds a dated line to the plan's progress ("17:06 Barbyn is back with three helpers").</summary>
        public static void Log(ActivePlan plan, string text)
        {
            if (plan == null || string.IsNullOrEmpty(text))
                return;
            if (plan.Progress == null)
                plan.Progress = new List<string>();
            int m = NpcProfileStore.CurrentMinute() % 1440;
            plan.Progress.Add((m / 60).ToString("00") + ":" + (m % 60).ToString("00") + " " + text.Trim('(', ')', ' '));
            if (plan.Progress.Count > MaxProgress)
                plan.Progress.RemoveAt(0);
        }

        /// <summary>The plan shown on screen: the first one running.</summary>
        public static ActivePlan Tracked
        {
            get
            {
                foreach (ActivePlan a in NpcPlan.All)
                    if (!a.Waiting && NpcPlan.Next(a) != null)
                        return a;
                return null;
            }
        }

        /// <summary>What the player should do now for this plan, in one line.</summary>
        public static string Objective(ActivePlan plan)
        {
            PlanStep s = NpcPlan.Next(plan);
            if (s == null)
                return "Talk to " + plan.OwnerName + ".";
            switch (s.Do)
            {
                case "errand":
                    // Reason: the errand resolves at its due time - until then the owner has left, not arrived.
                    return plan.OwnerName + " has gone to " + (s.Place.Length > 0 ? s.Place : "work") + " - wait, or go on with your day." +
                           (s.AtMinute > 0 ? " Back " + Until(s.AtMinute) + "." : "");
                case "meet":
                    return "Meet " + plan.OwnerName + " at " + (s.Place.Length > 0 ? s.Place : "the meeting place") + (s.AtMinute > 0 ? " " + Until(s.AtMinute) : "") + ".";
                case "report":
                    return "Talk to " + plan.OwnerName + " - say what comes next, or finish it.";
                case "fight":
                    return "Fight " + (s.Who.Length > 0 ? s.Who : "them") + (s.Place.Length > 0 ? " at " + s.Place : " in the streets") + ".";
                default:
                    string d = NpcPlan.Describe(s);
                    return d.Length > 0 ? char.ToUpper(d[0]) + d.Substring(1) + "." : "";
            }
        }

        static string Until(int minute)
        {
            int left = minute - NpcProfileStore.CurrentMinute();
            if (left <= 0)
                return "now";
            int at = minute % 1440;
            string clock = (at / 60).ToString("00") + ":" + (at % 60).ToString("00");
            return "at " + clock + (left < 60 ? " (in " + left + " min)" : " (in " + Mathf.RoundToInt(left / 60f) + " h)");
        }

        /// <summary>A step that achieves something on its own - not coming along, reporting back or rallying. Telling the
        /// watch counts: it really sends out extra rounds (NpcPlanWatch).</summary>
        public static bool Counts(PlanStep s)
        {
            return !s.Skipped && s.Do != "report" && s.Do != "follow" && s.Do != "rally" &&
                   (s.Do != "go" || s.Building != 0);
        }

        /// <summary>The plan really did something: a step that counts was carried out.</summary>
        public static bool Achieved(ActivePlan plan)
        {
            return plan.Steps.Exists(s => s.Done && Counts(s));
        }

        /// <summary>
        /// Nothing done and nothing left that could count: coming back to report can only end it. Reason: plans of only
        /// "rally / guards / follow, then report" waited a whole day for an achievement that could never come.
        /// </summary>
        public static bool Hopeless(ActivePlan plan)
        {
            return !Achieved(plan) && !plan.Steps.Exists(s => !s.Done && s.Do != "report" && Counts(s));
        }

        /// <summary>Marks a deed that could not happen; it is passed by, but never counts as done.</summary>
        public static string Failed(PlanStep s, string text)
        {
            s.Skipped = true;
            return text;
        }

        /// <summary>Prompt lines: what has happened in the plan so far and what success is meant to bring.</summary>
        public static void Describe(StringBuilder sb, ActivePlan plan)
        {
            if (!string.IsNullOrEmpty(plan.Outcome))
                sb.Append(" When it is done: ").Append(plan.Outcome).Append('.');
            if (plan.Progress != null && plan.Progress.Count > 0)
                sb.Append(" What happened so far: ").Append(string.Join("; ", plan.Progress.ToArray())).Append('.');
            PlanStep s = NpcPlan.Next(plan);
            if (s != null && s.Do == "report")
                sb.Append(" Everything agreed is done or everyone is gathered: tell the player plainly what happens now - propose the next real step ")
                  .Append("(it becomes part of the plan), or say it is finished and what came of it.");
        }

        /// <summary>Marks the place of the next step the player has to walk to - for every running plan, side by side.</summary>
        public static void Tick()
        {
            if (Time.realtimeSinceStartup < nextCheck)
                return;
            nextCheck = Time.realtimeSinceStartup + CheckSeconds;
            marked.RemoveWhere(x => x.Done);
            // Reason: leaving town clears the markers; coming back must mark every plan's next place again.
            GameManager gm = GameManager.Instance;
            string town = gm.PlayerGPS.CurrentLocation.Loaded ? gm.PlayerGPS.CurrentLocation.Name : "";
            if (town != markedTown)
            {
                marked.Clear();
                markedTown = town;
            }
            foreach (ActivePlan plan in NpcPlan.All)
                if (!plan.Waiting)
                    MarkNext(plan);
        }

        static void MarkNext(ActivePlan plan)
        {
            PlanStep s = NpcPlan.Next(plan);
            if (s == null)
                return;
            // Reason: two plans can have placed the same street person in different buildings; both now agree on one,
            // the old marks go and the one place is marked again.
            if (s.Do == "talk" && NpcPlanDeeds.SamePlace(plan, s))
            {
                NpcWaypoint.Forget(s.Name);
                marked.RemoveWhere(x => x.Do == "talk" && x.Name == s.Name);
            }
            if (marked.Contains(s))
                return;
            // Reason: plans made before talk steps had a place get one now, so the person can be found.
            if (s.Do == "talk" && s.Building == 0)
                NpcPlanDeeds.PlaceTalk(plan, s);
            int building = s.Do == "report" ? plan.MetBuilding : s.Building;
            // Reason: with no meeting place the owner waits where they live or work - the player must still find them.
            if (s.Do == "report" && building == 0)
                building = OwnerBuilding(NpcProfileStore.FindByKey(plan.OwnerKey));
            bool walk = s.Do == "go" || s.Do == "meet" || s.Do == "fight" || s.Do == "talk" || s.Do == NpcPersuade.Verb || (s.Do == "report" && !plan.OwnerComes);
            GameManager gm = GameManager.Instance;
            if (!walk || building == 0 || !gm.PlayerGPS.CurrentLocation.Loaded || gm.PlayerGPS.CurrentLocation.Name != plan.Town)
                return;
            marked.Add(s);
            if (gm.PlayerEnterExit.IsPlayerInsideBuilding && gm.PlayerEnterExit.BuildingDiscoveryData.buildingKey == building)
                return;
            NpcWaypoint.Set(building, s.Do == "report" ? plan.OwnerName : s.Do == "talk" ? s.Name + " (" + s.Place + ")" : s.Place);
        }

        public static void Reset()
        {
            marked.Clear();
        }

        /// <summary>Where the owner can be found: their workplace, else their own house; 0 if neither is known.</summary>
        public static int OwnerBuilding(NpcProfile owner)
        {
            if (owner == null)
                return 0;
            int work = NpcPlanDeeds.BuildingOf(owner);
            if (work != 0)
                return work;
            return NpcRomance.EnsureHome(owner) ? NpcSiteDoors.HomeDoor(owner) : 0;
        }

        /// <summary>Set by a screen that draws the plan lines itself; true while it does.</summary>
        public static System.Func<bool> HudDraws;

        /// <summary>
        /// The lines of the objective on screen: each running plan's goal and what to do now. Empty when there is none.
        /// With <paramref name="plain"/> the lines carry no "PLAN:" word and no indent (a framed panel needs neither).
        /// </summary>
        public static List<string> Lines(bool plain)
        {
            var lines = new List<string>();
            if (!NpcMindsConfig.Settings.AllowStories)
                return lines;
            int shown = 0, hidden = 0;
            foreach (ActivePlan a in NpcPlan.All)
            {
                if (NpcPlan.Next(a) == null)
                    continue;
                if (shown >= MaxShown)
                {
                    hidden++;
                    continue;
                }
                lines.Add((plain ? "" : "PLAN: ") + a.Goal + (a.Waiting ? " (later)" : ""));
                lines.Add((plain ? "" : "  ") + (a.Waiting ? "Starts after the plan before it." : Objective(a)));
                shown++;
            }
            if (hidden > 0)
                lines.Add("(+" + hidden + " more - J > Plans)");
            return lines;
        }

        /// <summary>
        /// Every running plan as one task: [0] its goal, [1] what to do now. All of them, in order.
        /// Reason: a screen with its own scrolling list shows every task, so none is cut off behind "+N more".
        /// </summary>
        public static List<string[]> Tasks()
        {
            var tasks = new List<string[]>();
            if (!NpcMindsConfig.Settings.AllowStories)
                return tasks;
            foreach (ActivePlan a in NpcPlan.All)
            {
                if (NpcPlan.Next(a) == null)
                    continue;
                tasks.Add(new string[] { a.Goal + (a.Waiting ? " (later)" : ""), a.Waiting ? "Starts after the plan before it." : Objective(a) });
            }
            return tasks;
        }

        /// <summary>The objective on screen, top left, while the HUD is up. Called from OnGUI.</summary>
        public static void Draw()
        {
            if (Event.current.type != EventType.Repaint)
                return;
            GameManager gm = GameManager.Instance;
            // Reason: after a talk the state can stay on UI while the HUD is the top window. The plan still belongs on screen.
            if (!NpcMindsConfig.Settings.AllowStories)
                return;
            var top = DaggerfallUI.UIManager.TopWindow;
            if (top != null && !(top is DaggerfallWorkshop.Game.UserInterfaceWindows.DaggerfallHUD))
                return;
            // Reason: the New Classic screen draws these same lines in its own framed panel.
            if (HudDraws != null && HudDraws())
                return;
            List<string> lines = Lines(false);
            if (lines.Count == 0)
                return;
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label);
                style.alignment = TextAnchor.UpperLeft;
                style.wordWrap = true;
                style.normal.textColor = new Color(1f, 0.9f, 0.55f);
            }
            style.fontSize = Mathf.Max(12, Screen.height / 55);
            string text = string.Join("\n", lines.ToArray());
            var r = new Rect(Screen.width * 0.015f, Screen.height * 0.05f, Screen.width * 0.36f, style.fontSize * (lines.Count * 2.2f + 2f));
            Color c = style.normal.textColor;
            style.normal.textColor = Color.black;
            GUI.Label(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), text, style);
            style.normal.textColor = c;
            GUI.Label(r, text, style);
        }
    }
}
