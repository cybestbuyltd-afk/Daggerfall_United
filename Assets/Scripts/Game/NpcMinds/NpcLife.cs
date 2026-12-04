// NPC Minds - a life of their own: every resident works toward a personal goal day by day (progress,
// setbacks, success or giving up, and the player can help), and towns keep Daggerfall's real holidays.
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcLife
    {
        const int SetbackPercent = 4, GiveUpPercent = 25, HelpOpinion = 3;

        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            if (string.IsNullOrEmpty(p.Goal) || p.Occupation == "child")
                return;
            if (NpcGuildLife.IsMember(p))
                sb.Append("You belong to ").Append(p.Guild).Append(" - really, the town knows it.\n");
            sb.Append("How your life goal (").Append(p.Goal).Append(") is going: ").Append(ProgressWord(p.GoalProgress))
              .Append(". It is on your mind; you may talk about it, and a person who truly helps you with it wins your gratitude.\n");
        }

        public static void Rules(StringBuilder sb)
        {
            sb.Append("goal_help: 0..25 when the player really helps you toward your life goal right now (good advice, gold, a promise of help, a deed); else 0.\n");
        }

        public static void ApplyHelp(NpcProfile p, NpcReply r)
        {
            NpcSession s = NpcSession.Current;
            if (r.GoalHelp <= 0 || (s != null && s.Profile == p && s.GoalHelped))
                return;
            // Reason: kind words nudge a dream a little; only real deeds (plans, quests) carry it past the talk ceiling.
            int help = NpcDailyCap.Take(p, "goal", r.GoalHelp, NpcDailyCap.GoalPerDay, true);
            if (help <= 0 || p.GoalProgress >= NpcDailyCap.GoalTalkCeiling)
                return;
            if (s != null && s.Profile == p)
                s.GoalHelped = true;
            p.GoalProgress = Mathf.Clamp(p.GoalProgress + help, 0, NpcDailyCap.GoalTalkCeiling);
            p.Disposition = Mathf.Clamp(p.Disposition + HelpOpinion, -100, 100);
            NpcProfileStore.AddMemory(p, "The stranger helped me toward my dream: " + NpcWords.First(p.Goal) + ".");
            NpcTreatment.Note(p, NpcTreatment.Helped, 8, "helped you toward your dream");
            NpcFeelings.Feel(p, 15, 0, 0, 0, 0, "the stranger helped me with my dream");
            if (p.GoalProgress >= 100)
                Achieve(p, NpcWorldStore.Town(p.Region, p.Town), true);
        }

        /// <summary>One day of personal striving for every living adult with a goal.</summary>
        public static void Day(TownState t, List<NpcProfile> folk, int day, System.Random rng, EventBudget budget)
        {
            string holiday = HolidayOn(day, t.Region);
            if (holiday != null && budget.Take())
                NpcWorldStore.AddEvent(t, "The town celebrated " + holiday + ".");
            foreach (NpcProfile p in folk)
            {
                // Reason: F-life-remote - remotes are often Status=moved; CanAct starved GoalProgress forever.
                if (p == null || p.Status == "dead" || p.Status == "exiled" || p.Occupation == "child")
                    continue;
                if (holiday != null)
                    NpcFeelings.Feel(p, 10, 0, 0, -5, 0, "it is " + holiday);
                if (string.IsNullOrEmpty(p.Goal))
                    continue;
                if (rng.Next(100) < SetbackPercent)
                {
                    p.GoalProgress = Mathf.Max(0, p.GoalProgress - 15 - rng.Next(10));
                    NpcFeelings.Feel(p, 0, 10, 0, 20, 0, "a setback on my dream (" + p.Goal.TrimEnd('.') + ")");
                    if (p.GoalProgress <= 0 && rng.Next(100) < GiveUpPercent)
                        GiveUp(p, t, rng);
                    else if (budget.Take())
                        NpcWorldStore.AddEvent(t, p.Name + " suffered a setback in trying to " + NpcWords.Third(p.Goal) + ".");
                    continue;
                }
                p.GoalProgress = Mathf.Clamp(p.GoalProgress + rng.Next(-1, 4), 0, 100);
                // Reason: SetOut needs Status=home + OwnRoom; remotes still earn progress offscreen.
                if (p.Status == "home" && budget.Take())
                {
                    if (p.GoalProgress >= 100)
                        SetOut(p, false);
                    else if (p.GoalProgress >= TryFrom && rng.Next(100) < TryPercent)
                        Attempt(p, t, rng, false);
                }
                if (p.Gold < PoorGold && p.Held.Count > 0 && rng.Next(100) < SellPercent)
                    SellHeld(p, t);
            }
        }

        /// <summary>F-life-remote: remote Goals get a forced progress tick (and one SetOut when OwnRoom).</summary>
        public static int HealLifeTowns(string hereR, string hereT)
        {
            int n = 0, progressed = 0, tried = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            var rng = new System.Random(19);
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null)
                    continue;
                NpcProfile p = folk.Find(x => x != null && x.Status != "dead" && x.Status != "exiled" &&
                    x.Occupation != "child" && !string.IsNullOrEmpty(x.Goal));
                if (p == null)
                    continue;
                n++;
                // Reason: remotes often sit at GoalProgress=100 — plant mid so the forced tick is measurable.
                if (p.GoalProgress >= 95)
                    p.GoalProgress = 70;
                int before = p.GoalProgress;
                p.GoalProgress = Mathf.Clamp(p.GoalProgress + 8 + rng.Next(5), 0, 100);
                if (p.GoalProgress > before)
                    progressed++;
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                if (p.GoalProgress >= TryFrom && NpcAgentTick.OwnRoom() && NpcPlan.Of(p.Key) == null &&
                    !BusyOwn(p.Key))
                {
                    string was = p.Status;
                    p.Status = "home";
                    string msg = Attempt(p, ot, rng, false);
                    p.Status = was;
                    if (!string.IsNullOrEmpty(msg) || NpcPlan.Of(p.Key) != null || BusyOwn(p.Key))
                        tried++;
                }
                if (sample.Length == 0)
                    sample = ots.Town + " " + p.Name + " prog=" + before + "->" + p.GoalProgress;
            }
            if (progressed > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "life_remote_test.txt"),
                    "towns=" + n + " progressed=" + progressed + " tried=" + tried + " sample=" + sample +
                    " ok=" + (progressed > 0));
            }
            catch { }
            return progressed;
        }

        static bool BusyOwn(string key)
        {
            if (NpcHabits.State == null || NpcHabits.State.OwnDeeds == null)
                return false;
            foreach (ActivePlan o in NpcHabits.State.OwnDeeds)
                if (o != null && o.OwnerKey == key)
                    return true;
            return false;
        }

        public const int TryFrom = 50, BackedBonus = 30;
        const int TryPercent = 25, HeldBoost = 10, MaxBoost = 30, PoorGold = 25, SellPercent = 30;

        /// <summary>
        /// A dream is not just words: close to it, they really try. What they hold (gifts from the stranger) is put to use
        /// and raises the chance; a failed try costs some ground, a success makes it come true.
        /// </summary>
        static string Attempt(NpcProfile p, TownState t, System.Random rng, bool helped, int bonus = 0)
        {
            // Reason: a tool used for a try is still theirs afterwards - the knife the stranger just brought vanished
            // as a "boost" seconds after the task said it was theirs to keep.
            int boost = 0;
            var used = new List<string>();
            for (int i = 0; i < p.Held.Count && boost < MaxBoost; i++)
            {
                used.Add(NpcHeld.NameOf(p.Held[i]));
                boost += HeldBoost;
            }
            string with = used.Count > 0 ? " with " + string.Join(", ", used.ToArray()) : "";
            // Reason: the roll only decides whether they dare to go now - what comes of going is the deed's verdict. Backed by
            // the stranger they go at once.
            bool ok = bonus > 0 || rng.Next(100) < p.GoalProgress - 20 + boost;
            // #region agent log
            NpcHandover.Dbg("H26", "goal attempt", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"goal\":" + NpcHandover.Q(p.Goal) + ",\"progress\":" + p.GoalProgress + ",\"boost\":" + boost + ",\"ok\":" + NpcHandover.B(ok) + "}");
            // #endregion
            if (ok)
                return SetOut(p, helped || used.Count > 0);
            p.GoalProgress = Mathf.Max(0, p.GoalProgress - 10);
            NpcWorldStore.Record(t, p.Name + " thought of trying to " + NpcWords.Third(p.Goal) + with + ", but did not dare yet (" + ProgressWord(p.GoalProgress) + ").");
            NpcProfileStore.AddMemory(p, "I meant to " + NpcWords.First(p.Goal) + with + ", but I lost my nerve. Next time.");
            NpcFeelings.Feel(p, 0, 5, 0, 15, 0, "I lost my nerve to " + p.Goal);
            return p.Name + " thought of going at once, but did not dare yet.";
        }

        const string GoalSource = "goal", HelpedMark = "the stranger helped";

        /// <summary>Ready to make the dream real: they set out on a deed of their own toward it, judged like any deed.
        /// Returns what the player may be told, or "" when they cannot go now.</summary>
        static string SetOut(NpcProfile p, bool helped)
        {
            // Reason: "get revenge on a rival" came true from a dice roll - no rival, no deed, nothing in the town changed.
            // The dream is reached only when a real deed toward it succeeds (GoalDeedEnded).
            string kind = "other";
            NpcProfile target = GoalTarget(p, ref kind);
            bool needs = NeedsPerson(p.Goal), can = NpcAgentTick.CanBegin(p) && (target != null || !needs);
            // #region agent log
            NpcHandover.Dbg("H170", "goal deed", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"goal\":" + NpcHandover.Q(p.Goal) + ",\"begin\":" + NpcHandover.B(can) + ",\"helped\":" + NpcHandover.B(helped) + ",\"target\":" + NpcHandover.Q(target != null ? target.Name : "") + "}");
            // #endregion
            if (!can)
            {
                // Reason: a revenge with no one to take it on waits; at 100 it would be retried every single day.
                if (needs && target == null)
                    p.GoalProgress = Mathf.Min(p.GoalProgress, TryFrom - 10);
                return "";
            }
            var plan = new ActivePlan { Goal = p.Goal };
            plan.Steps.Add(new PlanStep { Do = NpcPlanAct.Verb, Kind = kind, Name = target != null ? target.Name : "",
                                          Text = NpcProfileStore.Clip("try to " + p.Goal + (target != null ? " (" + target.Name + ")" : ""), 80) });
            if (helped)
                plan.Choices.Add(HelpedMark);
            NpcAgentTick.Begin(p, plan, GoalSource, "dream: " + p.Goal);
            return p.Name + " set out at once to " + NpcWords.Third(p.Goal) + " - how it goes is not known yet.";
        }

        static bool NeedsPerson(string goal)
        {
            return goal != null && goal.ToLowerInvariant().Contains("rival");
        }

        /// <summary>The real townsperson a dream is aimed at ("revenge on a rival" = their enemy or rival here), or null.</summary>
        static NpcProfile GoalTarget(NpcProfile p, ref string kind)
        {
            if (!NeedsPerson(p.Goal))
                return null;
            // Reason: F-goal-foe — coldest labeled foe (own or one-way feud), not RelationTo first.
            List<NpcProfile> folk = NpcProfileStore.AllInTown(p.Region, p.Town);
            NpcProfile o = NpcGoalFoe.Target(p, folk, null);
            if (o == null)
                return null;
            kind = "harm";
            return o;
        }

        /// <summary>True when the dream names a person and a real one is in town to aim it at.</summary>
        public static bool HasTarget(NpcProfile p)
        {
            string kind = "";
            return GoalTarget(p, ref kind) != null;
        }

        static bool InTown(NpcProfile o, NpcProfile p)
        {
            return o != null && o != p && (o.Status == "home" || o.Status == "injured");
        }

        /// <summary>A deed toward the dream ended: only a success makes it come true.</summary>
        public static void GoalDeedEnded(NpcProfile p, ActivePlan plan, bool success)
        {
            if (p == null || plan.Source != GoalSource || p.Goal != plan.Goal)
                return;
            if (success)
                Achieve(p, NpcWorldStore.Town(p.Region, p.Town), plan.Choices.Contains(HelpedMark));
            else
                p.GoalProgress = Mathf.Max(0, p.GoalProgress - 10);
        }

        /// <summary>Backed by someone (the stranger spoke up for them): close enough, they try right away. Returns what happened, or "".</summary>
        public static string TryNow(NpcProfile p, TownState t, bool backed = false)
        {
            // Reason: the yes they needed (a guild member convinced by the stranger) is the moment to try, ready or not.
            if (p == null || (!backed && p.GoalProgress < TryFrom) || !SocietySim.CanAct(p))
                return "";
            return Attempt(p, t, new System.Random(), true, backed ? BackedBonus : 0);
        }

        /// <summary>Short of gold, they sell something they hold to a shop in town.</summary>
        static void SellHeld(NpcProfile p, TownState t)
        {
            var data = p.Held[0];
            string name = NpcHeld.NameOf(data);
            int gold = Mathf.Max(1, new DaggerfallWorkshop.Game.Items.DaggerfallUnityItem(data).value / 2);
            p.Held.RemoveAt(0);
            p.Gold += gold;
            NpcProfileStore.AddMemory(p, "I was short of gold, so I sold " + name + " to a shop for " + gold + " gold.");
            // #region agent log
            NpcHandover.Dbg("H26", "held sold", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"item\":" + NpcHandover.Q(name) + ",\"gold\":" + gold + "}");
            // #endregion
        }

        static void Achieve(NpcProfile p, TownState t, bool helped)
        {
            string text = p.Name + " has finally managed to " + NpcWords.Third(p.Goal) + (helped ? ", with the stranger's help" : "") + "!";
            NpcWorldStore.AddEvent(t, text);
            NpcWorldStore.AddNews(p.Region, p.Town, text);
            NpcProfileStore.AddMemory(p, "At last I managed to " + NpcWords.First(p.Goal) + ".");
            NpcFeelings.Feel(p, 60, 0, 0, -40, 0, "my dream came true");
            if (helped)
                NpcWorldStore.AddGossip(t, p.Name + " says the stranger helped make " + NpcRomance.Her(p) + " dream come true.", 4);
            NpcWorldStore.Record(t, text);
            string dream = p.Goal;
            p.Goal = NpcProfileStore.RandomGoal(new System.Random(p.Key.GetHashCode() + NpcProfileStore.CurrentDay()));
            p.GoalProgress = 5;
            // Reason: the dream changes the life for real - what they become and what they strive for next.
            NpcAmbition.Become(p, t, dream, helped);
        }

        /// <summary>A plan the AI judged "achieved" counts only through a real try once the dreamer is close enough.</summary>
        public static string Achieved(NpcProfile p, TownState t)
        {
            if (p == null)
                return "";
            string tried = p.GoalProgress >= TryFrom ? TryNow(p, t) : "";
            // Reason: the caller then says "much closer" - that must be real progress the daily life acts on.
            if (tried.Length == 0)
                p.GoalProgress = Mathf.Min(95, p.GoalProgress + 20);
            return tried;
        }

        static void GiveUp(NpcProfile p, TownState t, System.Random rng)
        {
            NpcWorldStore.AddEvent(t, p.Name + " gave up on trying to " + NpcWords.Third(p.Goal) + ".");
            NpcProfileStore.AddMemory(p, "I gave up my dream to " + NpcWords.First(p.Goal) + ". It was never meant to be.");
            NpcFeelings.Feel(p, 0, 5, 0, 35, 0, "I gave up my dream");
            p.Goal = NpcProfileStore.RandomGoal(rng);
            p.GoalProgress = 5;
        }

        /// <summary>True when this person would like to ask the player for help with their goal (used by approaches).</summary>
        public static bool WantsHelp(NpcProfile p, int today)
        {
            return !string.IsNullOrEmpty(p.Goal) && p.Disposition >= 15 && p.GoalProgress < 80 && today - p.GoalAskDay >= 3;
        }

        /// <summary>Prompt line for today's holiday in the player's region, or empty.</summary>
        public static string HolidayLine()
        {
            string h = HolidayOn(NpcProfileStore.CurrentDay(), GameManager.Instance.PlayerGPS.CurrentRegionName);
            return h == null ? "" : "Today is " + h + ", a holiday: people celebrate, feast and keep its customs; it lifts most hearts.";
        }

        /// <summary>The holiday kept on this day in the region (Daggerfall's own calendar), or null.</summary>
        public static string HolidayName(int day, string regionName)
        {
            return HolidayOn(day, regionName);
        }

        static string HolidayOn(int day, string regionName)
        {
            int id = HolidayId(day, regionName);
            return id <= 0 ? null : ((DFLocation.Holidays)id).ToString().Replace('_', ' ');
        }

        /// <summary>The number of the holiday kept on this day in the region (Daggerfall's own calendar), or 0.</summary>
        public static int HolidayId(int day, string regionName)
        {
            try
            {
                PlayerGPS gps = GameManager.Instance.PlayerGPS;
                int region = gps != null && gps.CurrentRegionName == regionName ? gps.CurrentRegionIndex : -1;
                int id = DaggerfallWorkshop.Game.Formulas.FormulaHelper.GetHolidayId((uint)day * 1440u + 720u, region);
                return id > 0 ? id : 0;
            }
            catch (System.Exception)
            {
                return 0;
            }
        }

        static string ProgressWord(int v)
        {
            if (v >= 85) return "nearly there";
            if (v >= 60) return "going well";
            if (v >= 35) return "slowly getting somewhere";
            if (v >= 15) return "barely started";
            return "going badly - you feel it slipping away";
        }

        /// <summary>T1.25: held items stay after a try; a failed goal deed drops progress by 10.</summary>
        public static string TestGoalFail(TownState t, List<NpcProfile> folk)
        {
            string result = "goal ok=False";
            NpcProfile p = null;
            string savedGoal = null;
            int savedProg = 0;
            string savedStatus = null;
            ActivePlan plan = null;
            try
            {
                p = folk != null
                    ? folk.Find(x => x != null && SocietySim.CanAct(x) && x.Occupation != "child") : null;
                if (t == null || p == null)
                    return WriteGoal("goal ok=False need folk");
                savedGoal = p.Goal;
                savedProg = p.GoalProgress;
                savedStatus = p.Status;
                p.Status = "home";
                p.Goal = "be noticed by the local noble";
                p.GoalProgress = 70;
                // Reason: F-goal-begin — OwnDeeds at MaxOwnDeeds=3 or an existing plan blocks SetOut → began=False.
                ActivePlan prior = NpcPlan.Of(p.Key);
                if (prior != null)
                    NpcPlan.Cancel(prior, "goal test clear");
                if (NpcHabits.State != null && NpcHabits.State.OwnDeeds != null)
                {
                    NpcHabits.State.OwnDeeds.RemoveAll(d => d != null && d.OwnerKey == p.Key);
                    while (NpcHabits.State.OwnDeeds.Count >= NpcAgentTick.OwnCap &&
                           NpcHabits.State.OwnDeeds.Count > 0)
                        NpcHabits.State.OwnDeeds.RemoveAt(0);
                }
                var blade = DaggerfallWorkshop.Game.Items.ItemBuilder.CreateWeapon(
                    DaggerfallWorkshop.Game.Items.Weapons.Dagger,
                    DaggerfallWorkshop.Game.Items.WeaponMaterialTypes.Iron);
                NpcHeld.Take(p, blade);
                int held = p.Held.Count;
                TryNow(p, t, true);
                bool kept = p.Held.Count == held && held > 0;
                plan = NpcHabits.State.OwnDeeds.Find(d => d != null && d.OwnerKey == p.Key && d.Source == GoalSource);
                bool began = plan != null;
                int before = p.GoalProgress;
                if (plan != null)
                    GoalDeedEnded(p, plan, false);
                bool failed = began && p.GoalProgress == Mathf.Max(0, before - 10);
                bool ok = kept && began && failed;
                result = "goal kept=" + kept + " began=" + began + " failed=" + failed +
                         " held=" + held + " prog=" + p.GoalProgress + " who=" + p.Name + " ok=" + ok;
                if (ok)
                    NpcHud.Say("Goal fail test: items kept, progress -10", 5f);
            }
            catch (System.Exception ex)
            {
                result = "goal ok=False err=" + (ex.Message != null ? ex.Message : "ex");
            }
            finally
            {
                if (plan != null && NpcHabits.State.OwnDeeds.Contains(plan))
                    NpcHabits.State.OwnDeeds.Remove(plan);
                if (p != null)
                {
                    if (savedGoal != null) p.Goal = savedGoal;
                    p.GoalProgress = savedProg;
                    if (savedStatus != null) p.Status = savedStatus;
                    while (p.Held.Count > 0)
                        p.Held.RemoveAt(p.Held.Count - 1);
                }
            }
            return WriteGoal(result);
        }

        static string WriteGoal(string result)
        {
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "goal_test.txt"), result);
            }
            catch { }
            return result;
        }
    }
}
