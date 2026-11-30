// NPC Minds - how a plan and its steps read in the HUD, the notebook and the prompt.
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using FullSerializer;
using UnityEngine;
using DaggerfallWorkshop.Game;
using System.IO;
using System.Linq;
using System.Reflection;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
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
    public static partial class NpcPlan
    {
        // ------------------------------------------------------------------ words

        public static PlanStep Next(ActivePlan plan)
        {
            foreach (PlanStep s in plan.Steps)
                if (!s.Done)
                    return s;
            return null;
        }

        /// <summary>The next step takes the owner away from the player (an errand, the meeting place, the watch).</summary>
        public static bool SendsAway(ActivePlan plan)
        {
            PlanStep s = Next(plan);
            return s != null && (s.Do == "errand" || s.Do == "meet" || ((s.Do == NpcPlanAct.Verb || s.Do == "guards") && !plan.OwnerComes));
        }

        public static string Describe(PlanStep s)
        {
            return Describe(s, s == null ? "" : NpcPlanErrand.OwnerOf(s));
        }

        // Reason: OwnerOf finds the owner only among taken-on plans, so an offered plan read "they goes alone to ...,
        // then meet they" in the planner and in the prompt; whoever holds the plan passes the owner in.
        static string Describe(PlanStep s, string owner)
        {
            if (s == null) return "nothing left";
            string at = s.Place.Length > 0 ? s.Place : "the place";
            switch (s.Do)
            {
                case "go": return "go to " + at;
                case "fight":
                    int n = s.Left > 0 ? s.Left : s.Count;
                    return "defeat " + n + " " + (n == 1 ? Singular(s.Foe) : Plural(s.Foe)) + (s.Building != 0 ? " at " + at : "");
                case "talk": return "talk to " + s.Name + (s.Building != 0 && s.Place.Length > 0 ? " at " + s.Place : "");
                case "spread": return "spread the word";
                case "quest": return string.IsNullOrEmpty(s.Title) ? "take on the job" : s.Title;
                case "report": return "talk to " + owner + " again";
                case "errand": return owner + " goes alone to " + at + (s.Count > 0 ? " and brings people back" : "");
                case NpcPlanFetch.Verb: return NpcPlanFetch.Describe(s, owner);
                case NpcPersuade.Verb: return NpcPersuade.Describe(s, owner);
                case NpcPlanBring.Verb: return NpcPlanBring.Describe(s, owner);
                case "meet": return "meet " + owner + " at " + at + " " + NpcPlanErrand.When(s);
                case "guards": return NpcPlanWatch.Describe(s, owner);
                default: return NpcPlanDeeds.Describe(s);
            }
        }

        public static string Steps(ActivePlan plan)
        {
            var parts = new List<string>();
            string owner = plan.OwnerName.Length > 0 ? plan.OwnerName.Split(' ')[0] : "someone";
            foreach (PlanStep s in plan.Steps)
                // Reason: a skipped step is also Done (passed by), and the outcome prompt read it as carried out.
                parts.Add((s.Skipped ? "[did not happen] " : s.Done ? "[done] " : "") + Describe(s, owner));
            return string.Join(", then ", parts.ToArray()) + ".";
        }

        public static string PartyLine(ActivePlan plan)
        {
            var names = new List<string>();
            if (plan.OwnerComes) names.Add(plan.OwnerName);
            foreach (string a in plan.Allies) names.Add(a.Split('|')[0]);
            return "With you: " + string.Join(", ", names.ToArray()) + ".";
        }

        static string Town()
        {
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            return gps.CurrentLocation.Loaded ? gps.CurrentLocation.Name : "";
        }

        static bool Same(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
            a = a.ToLowerInvariant(); b = b.ToLowerInvariant();
            return a == b || a.Contains(b) || b.Contains(a.Split(' ')[0]);
        }

        static string Singular(string foe)
        {
            return Regex.Replace(foe ?? "foe", "([a-z])([A-Z])", "$1 $2").ToLowerInvariant();
        }

        static string Plural(string foe)
        {
            string f = Singular(foe);
            return f.EndsWith("f") ? f.Substring(0, f.Length - 1) + "ves" : f.EndsWith("s") ? f : f + "s";
        }
    }
}
