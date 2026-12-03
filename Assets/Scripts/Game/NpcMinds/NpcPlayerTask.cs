// NPC Minds - a task the player accepts out loud ("I will do it. Give me the task.") and the person
// accepts ("I'll be counting on you... come back and let me know") is a real plan: go to the place
// they named, then come back and tell them. Directions alone, with nobody taking the task, are not.
using System.Collections.Generic;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcPlayerTask
    {
        /// <summary>The player took the task and the person gave it, in the words of this exchange.</summary>
        public static bool Asked(string playerLine, string say)
        {
            string t = ((playerLine ?? "") + " " + (say ?? "")).ToLowerInvariant();
            return Takes(t) && Assigns(t);
        }

        /// <summary>Writes the task now, so leaving the talk cannot lose it. "" when the words are not a task or the place is not real.</summary>
        public static string Begin(NpcProfile p, NpcTarget here, string playerLine, string say)
        {
            ActivePlan job = Make(p, (playerLine ?? "") + " " + (say ?? ""));
            if (job == null)
                return "";
            return NpcPlan.Start(p, here, job, playerLine ?? "");
        }

        /// <summary>The plan, or null when this talk did not hand the player a task at a real place.</summary>
        public static ActivePlan Make(NpcProfile p, string words)
        {
            if (p == null || !Asked(words, ""))
                return null;
            string place;
            int building = NpcTownGuide.FindPlace(Blob(p, words), out place);
            if (building == 0 || string.IsNullOrEmpty(place))
                return null;
            // Reason: a go step is the player walking there. An errand would send the speaker instead, and a lone report is not a real plan.
            return new ActivePlan
            {
                Goal = "Look around " + place + " and tell " + p.Name + " what you find",
                Steps = new List<PlanStep>
                {
                    new PlanStep { Do = "go", Place = place, Building = building, Text = "watch for anything out of the ordinary" },
                    new PlanStep { Do = "report" },
                },
            };
        }

        static string caughtTown = "";

        /// <summary>A task accepted before this fix is written the next time the player is in that town.</summary>
        public static void CatchUp()
        {
            var gps = GameManager.Instance.PlayerGPS;
            if (gps == null || !gps.CurrentLocation.Loaded)
                return;
            string town = gps.CurrentLocation.Name;
            if (town == caughtTown)
                return;
            caughtTown = town;
            foreach (NpcProfile p in NpcProfileStore.All())
            {
                if (p == null || p.Town != town || NpcPlan.Of(p.Key) != null || Already(p))
                    continue;
                string words = p.Chat != null ? string.Join(" ", p.Chat.ToArray()) : "";
                if (Asked(words, ""))
                    Begin(p, null, words, "");
            }
        }

        public static void Reset()
        {
            caughtTown = "";
        }

        static bool Already(NpcProfile p)
        {
            if (p.Memories == null)
                return false;
            foreach (string m in p.Memories)
                if (m != null && m.Contains("what you find"))
                    return true;
            return false;
        }

        static string Blob(NpcProfile p, string words)
        {
            // Reason: the place is often named a few lines before the acceptance ("The Dwarf and Huntsman"), not in the last sentence.
            string older = p.Chat != null && p.Chat.Count > 0 ? string.Join(" ", p.Chat.ToArray()) : "";
            return (words ?? "") + " " + older;
        }

        static bool Takes(string t)
        {
            return t.Contains("i will do it") || t.Contains("i'll do it") || t.Contains("i will take") || t.Contains("i'll take")
                || t.Contains("give me the task") || t.Contains("give me a task") || t.Contains("give me this task")
                || t.Contains("i accept") || t.Contains("count me in") || t.Contains("i'll help") || t.Contains("i will help");
        }

        static bool Assigns(string t)
        {
            return t.Contains("counting on you") || t.Contains("count on you") || t.Contains("come back and let me know")
                || t.Contains("come back and tell") || t.Contains("let me know") || t.Contains("keep your eyes")
                || t.Contains("your task") || t.Contains("report back") || t.Contains("keep an eye");
        }
    }
}
