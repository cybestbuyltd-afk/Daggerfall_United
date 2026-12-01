// NPC Minds - an errand reaches its person. "Warn the miller" is only done once the owner got to the miller: the
// miller then remembers it (and is afraid, for a warning), and the ledger holds the event under the plan. When the
// person is dead, jailed, away or taken, the errand fails with that reason instead of counting as an achievement.
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcPlanReach
    {
        const int WarnFear = 15;

        static readonly Regex Warn = new Regex(@"\b(warn|warning|alert|caution|beware)", RegexOptions.IgnoreCase);
        static readonly Regex TheJob = new Regex(@"\bthe\s+([a-z]{4,})\b", RegexOptions.IgnoreCase);

        static readonly Regex Contact = new Regex(@"\b(warn|alert|tell|visit|speak|talk|ask|check on|see|meet|find|fetch|deliver|bring|caution)\b", RegexOptions.IgnoreCase);

        /// <summary>
        /// The person a promised contact deed ("go to Morgyn's house and warn him") is for, when they cannot be reached
        /// at all (dead, jailed, exiled, taken, hiding); null otherwise. Reason: the planner made "warn Morgyn" a plan and
        /// cancelled the running one, though Morgyn was already dead - a plan that could only fail.
        /// </summary>
        public static NpcProfile Gone(NpcProfile p, string deed)
        {
            if (string.IsNullOrEmpty(deed) || !Contact.IsMatch(deed))
                return null;
            NpcProfile t = NpcPlanDeeds.Named(p.Region, p.Town, deed, p.Key);
            if (t == null)
                return null;
            switch (t.Status)
            {
                case "dead": case "jailed": case "exiled": case "kidnapped": case "hiding": return t;
                default: return null;
            }
        }

        /// <summary>Who the errand is for: the person named, or the only one in town with the named job ("the miller").</summary>
        public static NpcProfile Target(ActivePlan plan, PlanStep s)
        {
            string text = s.Text ?? "";
            NpcProfile t = s.Name.Length > 0 ? NpcProfileStore.FindByName(plan.Region, plan.Town, s.Name) : null;
            if (t == null)
                t = NpcPlanDeeds.Named(plan.Region, plan.Town, text, plan.OwnerKey);
            if (t != null && t.Key != plan.OwnerKey)
                return t;
            // Reason: "warn the miller" names a job, not a name; with two millers nobody can say which one was meant.
            foreach (Match m in TheJob.Matches(text))
            {
                var job = new Regex(@"\b" + Regex.Escape(m.Groups[1].Value) + @"\b", RegexOptions.IgnoreCase);
                NpcProfile only = null;
                int count = 0;
                foreach (NpcProfile p in NpcProfileStore.AllInTown(plan.Region, plan.Town))
                    if (p.Key != plan.OwnerKey && !string.IsNullOrEmpty(p.Occupation) && job.IsMatch(p.Occupation))
                    {
                        only = p;
                        count++;
                    }
                if (count == 1)
                    return only;
            }
            return null;
        }

        /// <summary>
        /// The errand time is up. Returns null when it names no person (a place errand, as before); otherwise the line
        /// for the plan - reached, or failed with the reason (the step is then Skipped, never an achievement).
        /// </summary>
        public static string Apply(ActivePlan plan, PlanStep s)
        {
            if (s.EventId != 0)
                return null;
            NpcProfile t = Target(plan, s);
            if (t == null)
                return null;
            string first = plan.OwnerName.Length > 0 ? plan.OwnerName.Split(' ')[0] : "They";
            string text = s.Text.Length > 0 ? s.Text : "do the errand";
            string why = NpcCrew.Unreachable(t, plan);
            if (why != null)
            {
                string line = NpcPlanTrack.Failed(s, t.Name + why + " - " + first + " could not " + text + ".");
                Log(plan, s, "failed", text, line, t);
                GoalLost(plan, s, t);
                return line;
            }
            bool warn = Warn.IsMatch(text) || Warn.IsMatch(plan.Goal);
            string done = first + " reached " + t.Name + (warn ? " and warned them" : "") + ".";
            Log(plan, s, "completed", text, done, t);
            NpcProfileStore.AddMemory(t, plan.OwnerName + (warn ? " came to warn me, for the stranger: " : " came to me for the stranger: ") + text + ".");
            if (warn)
            {
                NpcFeelings.Feel(t, 0, 0, WarnFear, 0, 0, plan.OwnerName + " warned me: " + text);
                HeedWarning(t, plan.OwnerName + " warned me");
            }
            // #region agent log
            NpcHandover.Dbg("H161", "errand reached", "{\"owner\":" + NpcHandover.Q(plan.OwnerName) + ",\"target\":" + NpcHandover.Q(t.Name) +
                ",\"warn\":" + NpcHandover.B(warn) + ",\"event\":" + s.EventId + "}");
            // #endregion
            return done;
        }

        /// <summary>
        /// The person the whole plan is about cannot be reached: the steps that only lead up to them (meet, go, talk,
        /// report) are passed by too, so the plan fails. Reason: "Morgyn Gaerton is dead" was followed by "Next: go to
        /// The Toad and Goat", and meeting there would have counted as "Done: Warn Morgyn Gaerton".
        /// </summary>
        static void GoalLost(ActivePlan plan, PlanStep failed, NpcProfile t)
        {
            if (plan.Goal.IndexOf(t.Name, System.StringComparison.OrdinalIgnoreCase) < 0)
                return;
            foreach (PlanStep st in plan.Steps)
            {
                bool same = st.Name.Length == 0 || st.Name == t.Name;
                if (st != failed && !st.Done && (st.Do == "meet" || st.Do == "go" || st.Do == "report" ||
                    (same && (st.Do == "talk" || st.Do == "tell" || st.Do == "errand"))))
                    st.Done = st.Skipped = true;
            }
        }

        static readonly Regex TellWarns = new Regex(@"\b(warn\w*|danger\w*|careful|cautio\w+|wary|beware|threat\w*|hide|flee|run|watch out|look out|stay (inside|away|indoors))\b", RegexOptions.IgnoreCase);

        /// <summary>True when the text is a warning others should heed (F-warn-act / F-spread-warn).</summary>
        public static bool IsWarn(string text)
        {
            return !string.IsNullOrEmpty(text) && TellWarns.IsMatch(text);
        }

        /// <summary>A "pass word to X" step comes due: X hears it (memory, fear for a warning), or cannot be reached.</summary>
        public static string Tell(ActivePlan plan, PlanStep s, TownState town)
        {
            NpcProfile t = NpcProfileStore.FindByName(plan.Region, plan.Town, s.Name);
            string what = s.Text.Length > 0 ? s.Text : plan.Goal;
            if (t == null)
                return NpcPlanTrack.Failed(s, plan.OwnerName + " could not find " + s.Name + ".");
            // Reason: word was "passed" to the dead and the jailed - nobody can hear it there.
            string why = NpcCrew.Unreachable(t, plan);
            if (why != null)
            {
                string no = NpcPlanTrack.Failed(s, t.Name + why + " - " + plan.OwnerName + " could not pass word.");
                Log(plan, s, "failed", what, no, t);
                return no;
            }
            NpcProfileStore.AddMemory(t, plan.OwnerName + " brought me word from the stranger: " + NpcProfileStore.Clip(what, 100));
            // Reason: F-warn-act - fear alone left StaysHome/trips unchanged; lesson + caution change choices.
            if (TellWarns.IsMatch(what + " " + plan.Goal))
            {
                NpcFeelings.Feel(t, 0, 0, 25, 0, 0, "a warning from " + plan.OwnerName);
                HeedWarning(t, "a warning from " + plan.OwnerName);
            }
            string text = plan.OwnerName + " passed word to " + t.Name + ": " + NpcProfileStore.Clip(what, 100);
            NpcWorldStore.Record(town, text);
            Log(plan, s, "completed", what, text, t);
            return text;
        }

        /// <summary>
        /// "go to Barborya Wicksly" names a person, not a place: the step goes to their real house. Sent alone, it is the
        /// owner's own errand there and carries the word of a "tell" to the same person, so the word is brought in person once.
        /// Reason: she "passed word" to Barborya while standing beside the player the whole hour.
        /// </summary>
        public static void ToPeople(ActivePlan plan, NpcProfile owner, bool alone)
        {
            foreach (PlanStep s in plan.Steps.ToArray())
            {
                // Reason: "pass word to Barborya" alone, after "walk over to her house yourself", is the walk itself.
                bool lone = alone && s.Do == "tell" && !plan.Steps.Exists(x => x != s && (x.Do == "go" || x.Do == "errand"));
                if (s.Done || (s.Do != "go" && s.Do != "errand" && !lone))
                    continue;
                NpcProfile t = NpcProfileStore.FindByName(owner.Region, owner.Town, lone ? s.Name : s.Place ?? "");
                if (t == null || t.Key == owner.Key)
                    continue;
                // Reason: the walk to somebody's house ends at the house they live in (a built one has its own door).
                int home = t.HomeKey != 0 ? NpcSiteDoors.HomeDoor(t) : NpcPlanDeeds.BuildingOf(t);
                // Reason: a jailed or homeless person has no house to walk to - the errand still names them, so it
                // ends with the real reason ("is in jail") instead of becoming a walk "around town".
                if (home == 0 && !alone && s.Do != "errand")
                    continue;
                s.Building = home;
                s.Place = home != 0 ? NpcPeopleFinder.BuildingName(home, t) : t.Name;
                s.Name = t.Name;
                if (alone)
                    s.Do = "errand";
                PlanStep tell = s.Do == "errand" ? plan.Steps.Find(x => x != s && !x.Done && x.Do == "tell" && string.Equals(x.Name, t.Name, System.StringComparison.OrdinalIgnoreCase)) : null;
                if (tell != null)
                {
                    if (tell.Text.Length > 0)
                        s.Text = tell.Text;
                    plan.Steps.Remove(tell);
                }
                // #region agent log
                NpcHandover.Dbg("H164", "step aimed at a person", "{\"owner\":" + NpcHandover.Q(owner.Name) + ",\"target\":" + NpcHandover.Q(t.Name) + ",\"do\":" + NpcHandover.Q(s.Do) +
                    ",\"place\":" + NpcHandover.Q(s.Place) + ",\"building\":" + home + ",\"tellMerged\":" + NpcHandover.B(tell != null) + "}");
                // #endregion
            }
        }

        /// <summary>An errand aimed at a person with no house to walk to (its place is their name) - it needs no place.</summary>
        public static bool ToPerson(PlanStep s)
        {
            return s.Do == "errand" && s.Building == 0 && s.Name.Length > 0 && s.Place == s.Name;
        }

        /// <summary>One ledger event for a step done to a person (kind = the step's verb), parented to the plan's start.</summary>
        public static void Log(ActivePlan plan, PlanStep s, string stage, string attempt, string result, NpcProfile target)
        {
            int id = NpcLedger.Record(s.Do, stage, plan.OwnerKey, plan.OwnerName, plan.Region, plan.Town, attempt, result, plan.LedgerId);
            NpcLedger.SetTarget(id, target);
            // Reason: a failed ledger write returns 0; -1 still marks the effect as applied so it never lands twice.
            s.EventId = id > 0 ? id : -1;
        }

        /// <summary>T1.03: Gone blocks vows to the dead; GoalLost skips meet/go/report so the plan fails at once.</summary>
        public static string TestGone(TownState t, List<NpcProfile> folk)
        {
            string result = "gone ok=False";
            string saved = null;
            NpcProfile target = null;
            ActivePlan plan = null;
            try
            {
                NpcProfile owner = folk != null ? folk.Find(x => x != null && SocietySim.CanAct(x) && x.Occupation != "child") : null;
                target = folk != null ? folk.Find(x => x != null && x != owner && SocietySim.CanAct(x) && x.Occupation != "child") : null;
                if (t == null || owner == null || target == null)
                    return WriteGone("gone ok=False need folk");
                saved = target.Status;
                target.Status = "dead";
                bool blocked = Gone(owner, "warn " + target.Name + " about the wolves") == target;
                plan = new ActivePlan
                {
                    OwnerKey = owner.Key, OwnerName = owner.Name, Region = t.Region, Town = t.Town,
                    Goal = "warn " + target.Name + " about the wolves", Source = "gone_test"
                };
                var errand = new PlanStep { Do = "errand", Name = target.Name, Text = "warn " + target.Name };
                var meet = new PlanStep { Do = "meet", Name = target.Name };
                var go = new PlanStep { Do = "go", Place = "The Toad and Goat" };
                var report = new PlanStep { Do = "report" };
                plan.Steps.Add(errand);
                plan.Steps.Add(meet);
                plan.Steps.Add(go);
                plan.Steps.Add(report);
                NpcPlan.All.Add(plan);
                NpcLedger.Started(plan);
                string line = Apply(plan, errand);
                bool failed = errand.Skipped && line != null && line.IndexOf("dead") >= 0;
                bool skipped = meet.Skipped && go.Skipped && report.Skipped;
                bool ok = blocked && failed && skipped;
                result = "gone blocked=" + blocked + " failed=" + failed + " skipped=" + skipped +
                         " who=" + target.Name + " ok=" + ok;
                if (ok)
                    NpcHud.Say("Gone test: dead target blocks plan", 5f);
            }
            catch (System.Exception ex)
            {
                result = "gone ok=False err=" + (ex.Message != null ? ex.Message : "ex");
            }
            finally
            {
                if (target != null && saved != null)
                    target.Status = saved;
                if (plan != null && NpcPlan.All.Contains(plan))
                    NpcPlan.Cancel(plan, "gone test cleanup");
            }
            return WriteGone(result);
        }

        static string WriteGone(string result)
        {
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "gone_test.txt"), result);
            }
            catch { }
            return result;
        }

        /// <summary>F-warn-act: a warned person learns to stay in after dark and grows more cautious.</summary>
        public static void HeedWarning(NpcProfile t, string why)
        {
            if (t == null)
                return;
            LifeState l = NpcSimStore.Life(t);
            if (l != null && !NpcLessonChoice.StaysHome(l))
                NpcSimStore.Lesson(l, "I was warned of danger - I keep close to home after dark.");
            NpcTraits.Shape(t, "caution", 8, why ?? "a warning");
        }

        /// <summary>Force a remote adult through HeedWarning; prove StaysHome lesson lands.</summary>
        public static int HealWarnTowns(string hereR, string hereT)
        {
            int n = 0, heeded = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null)
                    continue;
                NpcProfile p = folk.Find(x => x != null && SocietySim.CanAct(x) && x.Occupation != "child");
                if (p == null)
                    continue;
                n++;
                LifeState l = NpcSimStore.Life(p);
                if (l != null && l.Lessons != null)
                    l.Lessons.RemoveAll(m => m != null && m.IndexOf("keep close to home after dark") >= 0);
                int c0 = l != null ? l.Caution : 0;
                HeedWarning(p, "heal warn");
                if (NpcLessonChoice.StaysHome(l) && l.Caution > c0)
                {
                    heeded++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " caution=" + l.Caution;
                }
            }
            if (heeded > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "warn_act_test.txt"),
                    "towns=" + n + " heeded=" + heeded + " sample=" + sample + " ok=" + (heeded > 0));
            }
            catch { }
            return heeded + HealWarnIndoors(hereR, hereT);
        }

        /// <summary>F-warn-indoors: after HeedWarning, KeptInAt tavern at night is true.</summary>
        public static int HealWarnIndoors(string hereR, string hereT)
        {
            int n = 0, kept = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null)
                    continue;
                NpcProfile p = folk.Find(x => x != null && SocietySim.CanAct(x) && x.Occupation != "child" &&
                    x.Occupation != "guard" && x.Occupation != "innkeeper" && x.Occupation != "cook");
                if (p == null)
                    continue;
                n++;
                HeedWarning(p, "heal indoors");
                bool night = NpcRoutine.KeptInAt(p, NpcRoutine.Tavern, 21);
                bool day = !NpcRoutine.KeptInAt(p, NpcRoutine.Tavern, 14);
                if (night && day)
                {
                    kept++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " nightIn=True";
                }
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "warn_indoors_test.txt"),
                    "towns=" + n + " kept=" + kept + " sample=" + sample + " ok=" + (kept > 0));
            }
            catch { }
            return kept + NpcRoutine.HealWhereHour(hereR, hereT);
        }
    }
}
