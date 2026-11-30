// NPC Minds - finding a habit for the moment. When a request or a feeling is like one an NPC (or their town) has
// already acted on, the old steps are bound to the places and people here and run at once, with no AI wait.
// A looser match goes to the planner AI as "what you did before and how it went", so new plans build on real ones.
using System.Collections.Generic;
using System.Text;

namespace NpcMinds
{
    public static class NpcHabitMatch
    {
        // Reason: reuse without asking the AI only when the request is plainly the same deed; a loose likeness only guides the AI.
        // A habit tried once that worked weighs 0.87 and a town habit 0.85 of that: 0.45 needs about 60% of the words shared.
        const float Strong = 0.45f, Loose = 0.25f, TownWeight = 0.85f;
        static readonly HashSet<string> NeedsName = new HashSet<string> { "talk", "tell", "accuse", "give" };
        static readonly HashSet<string> NeedsPlace = new HashSet<string> { "go", "errand", "meet", "persuade" };
        static readonly HashSet<string> NeverReused = new HashSet<string> { "quest", "report" };

        /// <summary>A habit so like this request that it is simply done again, bound to this town; or null.</summary>
        public static ActivePlan Recall(NpcProfile p, string text)
        {
            float score;
            ActionTemplate h = Best(p, NpcHabits.Words(text), "player_asked", out score);
            // #region agent log
            NpcHandover.Dbg("H100", "habit match", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"habit\":" + NpcHandover.Q(h != null ? h.Id + " " + h.Goal : "") +
                ",\"score\":" + score.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + ",\"strong\":" + NpcHandover.B(h != null && score >= Strong) + ",\"same\":" + NpcHandover.B(h != null && SameObject(h.Goal, NpcHabits.Words(text))) + "}");
            // #endregion
            return h != null && score >= Strong && SameObject(h.Goal, NpcHabits.Words(text)) ? Rebind(h, p, false) : null;
        }

        // Reason: "warn the farmers" matched the habit "warn the hunters about the wolves near the farms" on 4 of 5 words and
        // ran it - the wrong people at the wrong place. Only the leading verb may differ ("get" for "fetch"); another
        // person, place or thing is another deed, so it only guides the planner.
        static bool SameObject(string goal, HashSet<string> words)
        {
            string[] parts = (goal ?? "").Trim().Split(new[] { ' ' }, 2);
            HashSet<string> verb = NpcHabits.Words(parts[0]);
            foreach (string w in NpcHabits.Words(goal))
                if (!words.Contains(w) && !verb.Contains(w))
                    return false;
            return true;
        }

        /// <summary>The planner failed or is off: the closest habit that fits stands in, so an agreed deed still happens.</summary>
        public static ActivePlan Fallback(NpcProfile p, string text)
        {
            float score;
            ActionTemplate h = Best(p, NpcHabits.Words(text), "player_asked", out score);
            return h != null && score >= Loose ? Rebind(h, p, false) : null;
        }

        /// <summary>A habit for what the NPC feels or needs right now (their own deed), or null.</summary>
        public static ActionTemplate ForSituation(NpcProfile p, string situation, string source)
        {
            float score;
            ActionTemplate h = Best(p, NpcHabits.Words(situation), source, out score);
            return h != null && score >= Loose ? h : null;
        }

        /// <summary>Planner prompt lines: the closest deeds this NPC or the town really did, and how they went.</summary>
        public static void Examples(StringBuilder sb, NpcProfile p, string text)
        {
            HashSet<string> words = NpcHabits.Words(text);
            var found = new List<KeyValuePair<float, ActionTemplate>>();
            foreach (ActionTemplate h in Candidates(p))
            {
                float s = Score(h, words, p, "player_asked");
                if (s >= Loose)
                    found.Add(new KeyValuePair<float, ActionTemplate>(s, h));
            }
            if (found.Count == 0)
                return;
            found.Sort((a, b) => b.Key.CompareTo(a.Key));
            sb.Append("What ").Append(p.Name).Append(" or their town really did before in a like case, and how it went (adapt what worked, never repeat what failed):\n");
            for (int i = 0; i < found.Count && i < 3; i++)
            {
                ActionTemplate h = found[i].Value;
                var steps = new List<string>();
                foreach (PlanStep s in h.Steps)
                    steps.Add(s.Do + (s.Text.Length > 0 ? " (" + s.Text + ")" : s.Place.Length > 0 ? " (" + s.Place + ")" : ""));
                sb.Append("- ").Append(h.Goal).Append(": ").Append(string.Join(", ", steps.ToArray())).Append(" - worked ").Append(h.Wins).Append(" of ").Append(h.Uses)
                  .Append(h.Lesson.Length > 0 ? ". " + NpcProfileStore.Clip(h.Lesson, 120) : "").Append('\n');
            }
        }

        static List<ActionTemplate> Candidates(NpcProfile p)
        {
            List<ActionTemplate> list = NpcHabits.Of(p);
            list.AddRange(NpcHabits.TownLibrary(p.Region, p.Town));
            return list;
        }

        static ActionTemplate Best(NpcProfile p, HashSet<string> words, string source, out float bestScore)
        {
            ActionTemplate best = null;
            bestScore = 0f;
            foreach (ActionTemplate h in Candidates(p))
            {
                float s = Score(h, words, p, source);
                if (s > bestScore)
                {
                    bestScore = s;
                    best = h;
                }
            }
            return best;
        }

        /// <summary>Word likeness, weighted by how well it worked; the NPC's own habits before the town's. 0 when it may not be used.</summary>
        static float Score(ActionTemplate h, HashSet<string> words, NpcProfile p, string source)
        {
            // Reason: what a fetched crew learned doing a job (source "crew") was never matched again - no situation
            // ever has that source - so those lessons were dead. They count for the person's own deeds too.
            bool crewLesson = h.Source == NpcCrew.Source && source != "player_asked";
            if (h.Avoided() || (h.Source != source && !crewLesson) || h.Steps.Count == 0)
                return 0f;
            // Reason: T3.08 - do not immediately re-pick a habit that just failed.
            if (h.CoolingOff(NpcProfileStore.CurrentDay(), 5))
                return 0f;
            if (p.Fear < h.MinFear || p.Anger < h.MinAnger)
                return 0f;
            // Reason: a habit someone else learned the hard way is no lesson for a neighbour who already failed at it.
            if (h.OwnerKey.Length == 0 && NpcHabits.Of(p).Exists(o => o.Avoided() && o.Goal == h.Goal))
                return 0f;
            float like = System.Math.Max(NpcHabits.Overlap(words, NpcHabits.Words(h.Situation + " " + h.Goal)), 0.9f * GoalCovered(h.Goal, words));
            float s = like * (0.6f + 0.4f * h.WinRate());
            return h.OwnerKey == p.Key ? s : h.OwnerKey.Length == 0 ? s * TownWeight : 0f;
        }

        // Reason: the NPC's chatty reply dilutes a plain word overlap; every word of the habit's goal being asked for is the same deed.
        static float GoalCovered(string goal, HashSet<string> words)
        {
            HashSet<string> g = NpcHabits.Words(goal);
            if (g.Count < 2)
                return 0f;
            int hit = 0;
            foreach (string w in g)
                if (words.Contains(w))
                    hit++;
            return (float)hit / g.Count;
        }

        /// <summary>
        /// The habit's steps with this town's real places and people. A step whose place or person is not here is dropped;
        /// a plan with nothing real left is no plan. Own deeds keep only what one person does alone (act).
        /// </summary>
        public static ActivePlan Rebind(ActionTemplate h, NpcProfile p, bool own)
        {
            var plan = new ActivePlan
            {
                Goal = h.Goal, Outcome = h.Outcome, OwnerComes = !own && h.OwnerComes, HabitId = h.OwnerKey == p.Key ? h.Id : "",
                Source = h.Source, Situation = h.Situation, Own = own,
            };
            for (int i = 0; i < h.Steps.Count; i++)
            {
                PlanStep s = NpcHabits.Copy(h.Steps[i]);
                string kind = i < h.PlaceKinds.Count ? h.PlaceKinds[i] : "";
                string why = Bind(s, kind, p);
                if (why.Length == 0 && h.OwnerKey != p.Key)
                    why = Stranger(s, p);
                if (why.Length == 0 && own)
                    why = Alone(s);
                // #region agent log
                if (why.Length > 0)
                    NpcHandover.Dbg("H102", "habit step dropped", "{\"habit\":" + NpcHandover.Q(h.Id) + ",\"do\":" + NpcHandover.Q(s.Do) + ",\"place\":" + NpcHandover.Q(s.Place) + ",\"name\":" + NpcHandover.Q(s.Name) + ",\"why\":" + NpcHandover.Q(why) + "}");
                // #endregion
                if (why.Length == 0)
                    plan.Steps.Add(s);
            }
            if (!own && plan.Steps.Count > 0)
                plan.Steps.Add(new PlanStep { Do = "report" });
            return plan.Steps.Count > 0 && (own || NpcPlanDeeds.Real(plan)) ? plan : null;
        }

        /// <summary>
        /// A habit learned by someone else names people in its words ("tell my rival Tristard..."): those words only fit the
        /// new doer when they are not about the doer and the doer knows the one named. Returns why not, or "".
        /// Reason: Tristard once took Vannyn's habit and set out to tell his rival Tristard he would not be beaten.
        /// </summary>
        static string Stranger(PlanStep s, NpcProfile p)
        {
            string text = s.Text ?? "";
            if (text.IndexOf(p.Name, System.StringComparison.OrdinalIgnoreCase) >= 0)
                return "the words name the doer";
            foreach (NpcProfile o in NpcProfileStore.AllInTown(p.Region, p.Town))
                if (o.Key != p.Key && !string.IsNullOrEmpty(o.Name) && text.IndexOf(o.Name, System.StringComparison.OrdinalIgnoreCase) >= 0 &&
                    !p.Relations.Exists(r => r.EndsWith(": " + o.Name, System.StringComparison.OrdinalIgnoreCase)) && p.Spouse != o.Name)
                    return "the words name someone the doer has no tie to";
            return "";
        }

        /// <summary>Binds one step to this town. Returns why it cannot be done here, or "".</summary>
        static string Bind(PlanStep s, string kind, NpcProfile p)
        {
            if (NeverReused.Contains(s.Do))
                return "not reused";
            if (s.Place.Length > 0)
            {
                string name;
                int b = NpcTownGuide.FindPlace(s.Place, out name);
                if (b == 0 && kind.Length > 0)
                    b = NpcTownGuide.FindPlace("the " + kind, out name);
                if (b != 0)
                    s.Place = name;
                else if (NeedsPlace.Contains(s.Do))
                    return "no such place here";
                else
                    s.Place = "";
            }
            if (s.Name.Length > 0)
            {
                NpcProfile who = NpcProfileStore.FindByName(p.Region, p.Town, s.Name);
                if (who != null && who.Key != p.Key && who.Status != "dead")
                    s.Name = who.Name;
                else if (NeedsName.Contains(s.Do))
                    return "no such person here";
                else
                    s.Name = "";
            }
            return "";
        }

        /// <summary>For a deed of their own, steps become what they do alone; walking with the player has no place in it.</summary>
        static string Alone(PlanStep s)
        {
            switch (s.Do)
            {
                case NpcPlanAct.Verb:
                    return "";
                case "errand":
                case "go":
                case "talk":
                case "tell":
                    s.Text = s.Text.Length > 0 ? s.Text : (s.Do == "talk" || s.Do == "tell") && s.Name.Length > 0 ? "speak with " + s.Name : "go to " + s.Place;
                    s.Do = NpcPlanAct.Verb;
                    s.Kind = "other";
                    return s.Text.Trim().Length > 3 ? "" : "nothing to do";
                default:
                    return "needs the stranger";
            }
        }
    }
}
