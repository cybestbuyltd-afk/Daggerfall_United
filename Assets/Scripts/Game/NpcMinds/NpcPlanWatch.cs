// NPC Minds - a plan's "tell the watch" step. The watch is told when the step is reached and its time has come, not
// when the plan is agreed: then the watch really walks extra rounds (NpcAlarm), the town hears of it, the owner
// remembers it and the ledger holds it under the plan. If the plan still has a fight ahead, two of the watch join in.
// Reason: the step was marked done at set-up - "warned the watch" went into the town journal before anyone had gone,
// no extra rounds were walked, and a plan of only "tell the watch" could never succeed.
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcPlanWatch
    {
        const int WatchMinutes = 30, Joining = 2;
        const float NearMeters = 15f;

        public static string Describe(PlanStep s, string owner)
        {
            int left = s.AtMinute - NpcProfileStore.CurrentMinute();
            return owner + " tells the watch" + (s.AtMinute >= 0 && left > 0 ? " (in about " + Mathf.Max(5, left) + " min)" : "");
        }

        public static void Tick(ActivePlan plan, PlanStep s)
        {
            NpcProfile owner = NpcProfileStore.FindByKey(plan.OwnerKey);
            if (owner == null)
                return;
            int now = NpcProfileStore.CurrentMinute();
            if (s.AtMinute < 0)
            {
                // Reason: a member of the watch, or an owner beside the player with a patrol right there, tells them at
                // once; anyone else first has to find a patrol.
                bool atHand = owner.Occupation == "guard" || (plan.OwnerComes && NpcPlanDeeds.GuardsNear(NearMeters) > 0);
                s.AtMinute = now + (atHand ? 0 : WatchMinutes);
                // Reason: she "told the watch" while still standing beside the player the whole half hour.
                if (!atHand && !plan.OwnerComes)
                {
                    owner.Status = "with_player";
                    owner.StatusUntilDay = -1;
                    owner.AwayPlace = "with the city watch for the stranger";
                }
                NpcWorldStore.MarkDirty();
            }
            if (now < s.AtMinute)
                return;
            string told = NpcAlarm.ForPlan(owner, plan.Goal + " " + s.Text);
            string hud = told;
            int before = plan.Allies.Count;
            if (plan.Steps.Exists(x => !x.Done && x.Do == "fight"))
                NpcPlan.AddAllies(plan, owner, Joining, "the watch");
            int joined = plan.Allies.Count - before;
            if (joined > 0)
                hud += " " + (joined == 1 ? "One of the watch joins" : joined + " of the watch join") + " the plan.";
            NpcPlanReach.Log(plan, s, "completed", owner.Name + " tells the watch: " + plan.Goal, hud, null);
            // #region agent log
            NpcHandover.Dbg("H166", "plan told the watch", "{\"npc\":" + NpcHandover.Q(owner.Name) + ",\"joined\":" + joined +
                ",\"event\":" + s.EventId + ",\"line\":" + NpcHandover.Q(hud) + "}");
            // #endregion
            bool away = owner.AwayPlace == "with the city watch for the stranger";
            if (away)
                NpcPlanErrand.Back(plan, s, owner);
            NpcProfileStore.MarkDirty(); // Reason: watch join mid-plan must not dump Profiles.
            NpcPlan.Complete(plan, s, hud);
            if (away)
                NpcPlanErrand.Begin(plan, owner);
        }

        static readonly System.Text.RegularExpressions.Regex FightVerb = new System.Text.RegularExpressions.Regex(
            @"\b(fight|kill|slay|clear|destroy|face|deal with)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        static readonly System.Text.RegularExpressions.Regex Beast = new System.Text.RegularExpressions.Regex(
            @"\b(skeletons?|zombies?|ghosts?|rats?|spiders?|bats?|orcs?|bandits?|thieves|harpies|werewolf|bears?)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        static readonly System.Text.RegularExpressions.Regex TellsWatch = new System.Text.RegularExpressions.Regex(
            @"\b(warns?|tells?|alerts?|informs?|notif(y|ies))\b[^.?!]{0,30}\b(watch|guards?)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        /// <summary>
        /// A plan whose goal is to tell the watch gets its guards step. Reason: the planner wrote "talk to (nobody)" and an
        /// errand to the Fighters Guild for "warn the town watch", so the agreed warning never happened.
        /// </summary>
        public static void Ensure(ActivePlan plan, NpcProfile owner, string words)
        {
            if (!TellsWatch.IsMatch(plan.Goal))
                return;
            Told(plan, owner, words);
            // Reason: the goal "go warn the watch first" names no trouble - the watch heard of "the trouble the stranger
            // spoke of" though the talk that agreed it was about the skeletons at the Woodwing Graveyard.
            foreach (PlanStep s in plan.Steps)
                if (!s.Done && s.Do == "guards")
                    s.Text = NpcProfileStore.Clip((s.Text + " " + words).Trim(), 240);
        }

        static void Told(ActivePlan plan, NpcProfile owner, string words)
        {
            // Reason: "warn the watch, then meet at the graveyard" got "goes alone to The Fighters Guild" in between, and
            // "pass word to Evelyvyra" (the owner herself) - steps nobody asked for, while the agreed fight was missing.
            string goal = plan.Goal.ToLowerInvariant();
            // Reason: "go to The Woodwing Graveyard, then tell the watch" - a dungeon is days outside town, the watch first.
            plan.Steps.RemoveAll(x => !x.Done && (x.Do == "errand" || x.Do == "go") && x.Place.Length > 0 && !NpcPlanReach.ToPerson(x) &&
                                      (!goal.Contains(NoThe(x.Place).ToLowerInvariant()) || NpcWorldPlaces.ByName(x.Place) != null));
            plan.Steps.RemoveAll(x => !x.Done && (x.Do == "tell" || x.Do == "talk") && owner != null && x.Name == owner.Name);
            // Reason: "warn the watch about the skeletons ... and then fight them together" names the foe before the verb.
            System.Text.RegularExpressions.Match beast = FightVerb.IsMatch(plan.Goal) ? Beast.Match(plan.Goal) : System.Text.RegularExpressions.Match.Empty;
            if (beast.Success && !plan.Steps.Exists(x => x.Do == "fight"))
            {
                int at = plan.Steps.FindIndex(x => x.Do == "report");
                string foe = beast.Value.ToLowerInvariant();
                plan.Steps.Insert(at >= 0 ? at : plan.Steps.Count, new PlanStep { Do = "fight", Foe = foe, Count = 3, Who = "the " + foe });
            }
            PlanStep told = plan.Steps.Find(x => x.Do == "guards" || x.Do == "accuse");
            if (told != null)
            {
                if (!told.Done && told.Do == "guards") { plan.Steps.Remove(told); plan.Steps.Insert(0, told); }
                return;
            }
            PlanStep stray = plan.Steps.Find(x => !x.Done && ((x.Do == "talk" && x.Name.Length == 0) || (x.Do == "errand" && TellsWatch.IsMatch(x.Text))));
            if (stray != null)
                plan.Steps.Remove(stray);
            plan.Steps.Insert(0, new PlanStep { Do = "guards", Text = NpcProfileStore.Clip(plan.Goal, 80) });
        }

        /// <summary>"The Woodwing Graveyard" -> "Woodwing Graveyard", for "There is no ..." and name matching.</summary>
        public static string NoThe(string place)
        {
            string p = (place ?? "").Trim();
            return p.StartsWith("The ", System.StringComparison.OrdinalIgnoreCase) ? p.Substring(4) : p;
        }

        /// <summary>T1.04 follow-ups: BeastsAt names place; SendsAway on guards; Vow keeps clause before but.</summary>
        public static string TestFollowup(TownState t, System.Collections.Generic.List<NpcProfile> folk)
        {
            string result = "guards ok=False";
            try
            {
                string beasts = NpcAlarm.TestBeastsNaming();
                bool beastsOk = beasts.IndexOf("ok=True") >= 0;
                string vow = NpcPlanner.Vow("I'll warn the watch about the skeletons, but I won't fight alongside you");
                bool vowOk = vow.IndexOf("warn") >= 0 && vow.IndexOf("fight") < 0;
                NpcProfile owner = folk != null
                    ? folk.Find(x => x != null && SocietySim.CanAct(x) && x.Occupation != "child") : null;
                if (t == null || owner == null)
                    return WriteFollowup("guards ok=False need folk beasts=" + beastsOk + " vow=" + vowOk);
                var plan = new ActivePlan
                {
                    OwnerKey = owner.Key, OwnerName = owner.Name, Region = t.Region, Town = t.Town,
                    Goal = "warn the town watch about the skeletons then fight them",
                    Source = "guards_test", OwnerComes = false
                };
                plan.Steps.Add(new PlanStep { Do = "talk", Name = "" });
                plan.Steps.Add(new PlanStep { Do = "report" });
                Ensure(plan, owner, "skeletons at the Woodwing Graveyard");
                bool firstGuards = plan.Steps.Count > 0 && plan.Steps[0].Do == "guards";
                bool away = NpcPlan.SendsAway(plan);
                bool ok = beastsOk && vowOk && firstGuards && away;
                result = "guards beasts=" + beastsOk + " vow=" + vowOk + " first=" + firstGuards +
                         " away=" + away + " vowText=" + vow + " ok=" + ok;
                if (ok)
                    NpcHud.Say("Guards follow-up test ok", 5f);
            }
            catch (System.Exception ex)
            {
                result = "guards ok=False err=" + (ex.Message != null ? ex.Message : "ex");
            }
            return WriteFollowup(result);
        }

        static string WriteFollowup(string result)
        {
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "guards_test.txt"), result);
            }
            catch { }
            return result;
        }

        /// <summary>H130: vow extract keeps the agreed deed and drops the refused fight clause.</summary>
        public static string TestVow()
        {
            string warn = NpcPlanner.Vow("I'll warn the watch about the skeletons, but I won't fight alongside you");
            string none = NpcPlanner.Vow("I might think about it, perhaps later.");
            string go = NpcPlanner.Vow("I will go and mend the miller's roof at once.");
            bool warnOk = warn.IndexOf("warn") >= 0 && warn.IndexOf("fight") < 0;
            bool noneOk = none.Length == 0;
            bool goOk = go.IndexOf("mend") >= 0 || go.IndexOf("go") >= 0;
            bool ok = warnOk && noneOk && goOk;
            string line = "vow warn=" + warnOk + " none=" + noneOk + " go=" + goOk + " ok=" + ok;
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "vow_test.txt"), line);
            }
            catch { }
            NpcHandover.Dbg("H130", "vow test", "{\"warn\":" + NpcHandover.B(warnOk) +
                ",\"none\":" + NpcHandover.B(noneOk) + ",\"go\":" + NpcHandover.B(goOk) +
                ",\"ok\":" + NpcHandover.B(ok) + "}");
            return line;
        }
    }
}
