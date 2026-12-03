// NPC Minds - dynamic action plans. When an NPC agrees to DO something with the player, the AI writes a plan out of
// building blocks the game can really perform; the plan then runs for real, step by step.
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using FullSerializer;
using UnityEngine;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static partial class NpcPlan
    {
        const int MaxSteps = 8, MaxAllies = 3, MaxFoes = 4, Hours = 24;
        // Reason: the opinion gate only stops openly hostile people; the AI already decided they agree to help.
        public const int MinOpinion = -40;
        static readonly string[] Verbs = { "follow", "rally", "guards", "go", "fight", "talk", "spread", "quest", "report", "errand", "meet", "accuse", "tell", "give", NpcPlanAct.Verb, NpcPlanFetch.Verb, NpcPersuade.Verb, NpcPlanBring.Verb };
        static float nextTick;

        /// <summary>Every plan the player has agreed on: running side by side, or waiting for another to finish.</summary>
        public static List<ActivePlan> All
        {
            get
            {
                WorldState w = NpcWorldStore.World;
                if (w.Plans == null)
                    w.Plans = new List<ActivePlan>();
                // Reason: saves before 1.6 held a single plan.
                if (w.Plan != null)
                {
                    string key = w.Plan.OwnerKey;
                    if (!w.Plans.Exists(x => x.OwnerKey == key))
                        w.Plans.Add(w.Plan);
                    w.Plan = null;
                }
                return w.Plans;
            }
        }

        /// <summary>The first running plan (or the first waiting one) - for the settings and journal lines.</summary>
        public static ActivePlan Current
        {
            get
            {
                foreach (ActivePlan a in All)
                    if (!a.Waiting)
                        return a;
                return All.Count > 0 ? All[0] : null;
            }
        }

        public static ActivePlan Of(string ownerKey)
        {
            foreach (ActivePlan a in All)
                if (a.OwnerKey == ownerKey)
                    return a;
            return null;
        }

        /// <summary>The owner is out with the player or away on the plan (so their usual body is hidden).</summary>
        public static bool IsMember(string key)
        {
            foreach (ActivePlan a in All)
                // Reason: PartyAway is first set by the plan tick after the talk closes - she was sent to the watch yet
                // her walker stayed in the street the whole half hour.
                if (a.OwnerKey == key && !a.Waiting && (a.OwnerComes || a.PartyAway || SendsAway(a)))
                    return true;
            return false;
        }

        // ------------------------------------------------------------------ reading what the AI wrote

        public static ActivePlan Parse(Dictionary<string, fsData> d)
        {
            fsData list;
            if (d == null || !d.TryGetValue("steps", out list) || !list.IsList || list.AsList.Count == 0)
                return null;
            var plan = new ActivePlan { Goal = Str(d, "goal"), Outcome = Str(d, "outcome") };
            foreach (fsData item in list.AsList)
            {
                if (!item.IsDictionary || plan.Steps.Count >= MaxSteps)
                    continue;
                Dictionary<string, fsData> s = item.AsDictionary;
                var step = new PlanStep
                {
                    Do = Str(s, "do").ToLowerInvariant(), Place = Str(s, "place"), Foe = Str(s, "foe"), Count = Int(s, "count"),
                    Who = Str(s, "who"), Name = Str(s, "name"), Kind = Str(s, "kind").ToLowerInvariant(), Title = Str(s, "title"),
                    Text = Str(s, "text"), Hour = s.ContainsKey("hour") ? Mathf.Clamp(Int(s, "hour"), -1, 23) : -1,
                };
                if (Array.IndexOf(Verbs, step.Do) >= 0)
                    plan.Steps.Add(step);
            }
            return plan.Steps.Count > 0 ? plan : null;
        }

        // ------------------------------------------------------------------ starting

        /// <summary>Checks and starts the plan. Returns the line shown to the player.</summary>
        public static string Start(NpcProfile owner, NpcTarget here, ActivePlan plan, string playerLine)
        {
            if (plan == null || owner == null || !NpcMindsConfig.Settings.AllowStories)
                return "";
            // Reason: a plan of only "come along" / "report back" ("clear my name", "follow me") does nothing in the game and ends at once.
            if (owner.Disposition < MinOpinion || owner.Status == "dead" || !NpcPlanDeeds.Real(plan))
                return "";
            // Reason: a new plan with the same person replaces their old one; plans with other people keep running.
            ActivePlan old = Of(owner.Key);
            if (old != null)
            {
                Release(old);
                All.Remove(old);
            }
            // Reason: T8.07 - hard cap on concurrent plans; replacing the same owner's plan still fits.
            if (!NpcLimits.CanStartPlan())
                return "(Too many plans are already under way - finish one first.)";
            // Reason: a plan replaces any outing with them - otherwise they keep walking behind the player
            // even when the plan sends them somewhere alone.
            if (NpcWorldStore.World.OutingKey == owner.Key)
                NpcPartnerBody.EndOuting(owner, null);

            GameManager gm = GameManager.Instance;
            plan.OwnerKey = owner.Key;
            plan.OwnerName = owner.Name;
            plan.Region = gm.PlayerGPS.CurrentRegionName;
            plan.Town = gm.PlayerGPS.CurrentLocation.Loaded ? gm.PlayerGPS.CurrentLocation.Name : owner.Town;
            plan.Goal = NpcProfileStore.Clip(string.IsNullOrEmpty(plan.Goal) ? "a task together" : plan.Goal, 80);
            plan.UntilMinute = NpcProfileStore.CurrentMinute() + Hours * 60;
            plan.Index = 0;
            plan.Allies.Clear();

            var notes = new List<string>();
            // Reason: the player is told when a new plan takes the place of an old one - it never just vanishes.
            if (old != null && !string.Equals(old.Goal, plan.Goal, System.StringComparison.OrdinalIgnoreCase))
            {
                notes.Add("This replaces your earlier plan with " + owner.Name + " (" + old.Goal + ").");
                NpcPlanTrack.Log(old, "Replaced by a new plan with " + owner.Name + ": " + plan.Goal + ".");
                NpcLedger.Ended(old, "cancelled", "replaced by a new plan: " + plan.Goal);
            }
            else if (old != null)
                plan.LedgerId = old.LedgerId;   // Reason: talking again re-makes the same plan - it is still the one that began earlier.
            bool canLeave = here != null && here.Key == owner.Key ? here.CanLeavePost : !owner.Protected;
            canLeave = canLeave && owner.Occupation != "child" && owner.Status != "injured" && owner.Status != "jailed";
            foreach (PlanStep s in plan.Steps)
                Prepare(plan, owner, s, canLeave, notes);
            // Reason: talking again to the same person re-makes their plan; a report to the watch already under way
            // keeps its time instead of starting over at every word.
            if (old != null)
                foreach (PlanStep s in plan.Steps)
                {
                    PlanStep same = old.Steps.Find(o => o.Do == s.Do && o.Name == s.Name && o.AtMinute >= 0 && (o.Do == "accuse" || o.Do == "tell" || o.Do == NpcPlanAct.Verb));
                    if (same != null)
                        s.AtMinute = same.AtMinute;
                }
            plan.Steps.RemoveAll(s => s.Done && (s.Do == "follow" || s.Do == "rally" || s.Do == "guards" || s.Do == "errand"));
            if (plan.Steps.Count == 0)
                plan.Steps.Add(new PlanStep { Do = "report" });

            All.Add(plan);
            NpcLedger.Started(plan);
            // Reason: plans with different people run side by side; one that clashes with or depends on another waits.
            string order = NpcPlanQueue.Arrange(plan, owner, playerLine);
            if (!plan.Waiting)
                Launch(plan, owner);
            else
                foreach (PlanStep s in plan.Steps)
                    if (s.Building != 0)
                        NpcWaypoint.Forget(s.Place);
            NpcProfileStore.AddMemory(owner, (NpcPlanOutcome.Alone(plan) ? "I agreed to do this for the stranger: " : plan.Waiting ? "The stranger and I agreed on a plan for later: " : "The stranger and I set out together: ") + plan.Goal + ".");
            NpcWorldStore.Record(NpcWorldStore.Town(plan.Region, plan.Town), owner.Name + (NpcPlanOutcome.Alone(plan) ? " agreed to do an errand for the stranger: " : plan.Waiting ? " and the stranger agreed on a plan for later: " : " and the stranger set out: ") + plan.Goal + ".");
            NpcSaga.OnPlanStarted(plan, owner, playerLine);
            NpcPlanTrack.Log(plan, "Agreed with " + owner.Name + ": " + plan.Goal + ".");
            NpcProfileStore.MarkDirty(); // Reason: plan start/end during chord must not dump Profiles.
            NpcWorldStore.MarkDirty();

            string party = plan.OwnerComes || plan.Allies.Count > 0 ? " " + PartyLine(plan) : "";
            return "(" + string.Join(" ", notes.ToArray()) + (notes.Count > 0 ? " " : "") + "Plan: " + plan.Goal + "." +
                   (plan.Waiting ? " " + order.Trim() : party + " Next: " + Describe(Next(plan)) + ".") + ")";
        }

        /// <summary>The plan begins for real: the owner comes along or goes off on the errand.</summary>
        public static void Launch(ActivePlan plan, NpcProfile owner)
        {
            if (owner == null)
                return;
            if (plan.OwnerComes)
            {
                owner.Status = "with_player";
                owner.AwayPlace = "out with the stranger: " + plan.Goal;
                owner.StatusUntilDay = -1;
            }
            NpcPlanErrand.Begin(plan, owner);
        }

        static void Prepare(ActivePlan plan, NpcProfile owner, PlanStep s, bool canLeave, List<string> notes)
        {
            switch (s.Do)
            {
                case "follow":
                    if (canLeave)
                        plan.OwnerComes = true;
                    else
                    {
                        notes.Add(owner.Name + " cannot leave " + (owner.Gender == "Male" ? "his" : "her") + " post, but sends help.");
                        AddAllies(plan, owner, 1, "trusted friend");
                    }
                    s.Done = true;
                    break;
                case "rally":
                    AddAllies(plan, owner, Mathf.Clamp(s.Count, 1, MaxAllies), s.Who);
                    s.Done = true;
                    break;
                case "errand":
                    if (!canLeave)
                    {
                        notes.Add(owner.Name + " cannot leave " + (owner.Gender == "Male" ? "his" : "her") + " post, but sends someone.");
                        AddAllies(plan, owner, Mathf.Clamp(s.Count, 1, MaxAllies), s.Who);
                        s.Done = true;
                        break;
                    }
                    goto case "go";
                case "go":
                case "fight":
                case "meet":
                    string name = s.Place;
                    if (s.Building == 0) s.Building = NpcTownGuide.FindPlace(s.Place, out name);
                    if (s.Building != 0)
                    {
                        s.Place = name;
                        GameManager.Instance.PlayerGPS.DiscoverBuilding(s.Building);
                        if (plan.Steps.Find(x => !x.Done && (x.Do == "go" || x.Do == "fight" || x.Do == "meet")) == s)
                            NpcWaypoint.Set(s.Building, name);
                    }
                    else if (s.Place.Length > 0) NpcPlanDeeds.Unplaced(plan, s, notes);
                    if (s.Do == "fight")
                    {
                        s.Foe = NpcFoeBalance.Fit(NpcPlanParty.FoeType(s.Foe)).ToString();
                        s.Count = Mathf.Clamp(s.Count <= 0 ? 2 : s.Count, 1, MaxFoes);
                        s.Left = s.Count;
                    }
                    break;
                default: NpcPlanDeeds.Prepare(plan, owner, s, notes); break;
            }
        }

        public static void AddAllies(ActivePlan plan, NpcProfile owner, int count, string who)
        {
            // Reason: PickAllies marks townsfolk "with_player"; capping after picking left the extras stranded with no body.
            count = Mathf.Min(count, MaxAllies - plan.Allies.Count);
            if (count <= 0) return;
            plan.Allies.AddRange(NpcPlanParty.PickAllies(owner, count, who, plan.Allies));
        }

        // ------------------------------------------------------------------ running

        public static void Tick()
        {
            if (GameManager.IsGamePaused || Time.realtimeSinceStartup < nextTick || All.Count == 0)
                return;
            nextTick = Time.realtimeSinceStartup + 0.5f;
            // Reason: the switch can be turned off on the MODS screen or before loading a save, not only in F10.
            if (!NpcMindsConfig.Settings.AllowStories)
            {
                PutAway();
                return;
            }
            NpcPlanParty.FirstSlot = 0;
            foreach (ActivePlan plan in All.ToArray())
            {
                if (!All.Contains(plan) || NpcPlanQueue.OwnerGone(plan))
                    continue;
                PlanStep next = Next(plan);
                // Reason: once the owner has done the deed themselves (reported him, passed word, acted), its result is
                // already known - the plan is done; nobody has to walk back to them just to hear it again.
                if (next != null && next.Do == "report" && OwnDeedDone(plan, next))
                {
                    next.Done = true;
                    Finish(plan, true, null);
                }
                else if (!plan.Waiting)
                    TickOne(plan);
                else
                    NpcPlanQueue.CheckWaiting(plan);
            }
        }

        static bool OwnDeedDone(ActivePlan plan, PlanStep report)
        {
            int i = plan.Steps.IndexOf(report) - 1;
            if (i < 0 || !plan.Steps[i].Done)
                return false;
            string d = plan.Steps[i].Do;
            return d == "accuse" || d == "tell" || d == "give" || d == "guards" || d == NpcPlanAct.Verb;
        }

        static void TickOne(ActivePlan plan)
        {
            if (NpcProfileStore.CurrentMinute() > plan.UntilMinute)
            {
                Finish(plan, false, "Time ran out - the chance has passed.");
                return;
            }
            PlanStep s = Next(plan);
            if (s == null)
            {
                Finish(plan, true, null);
                return;
            }
            // Reason: saves from before 1.6 can hold an outing and a plan with the same person; the plan wins.
            if (NpcWorldStore.World.OutingKey == plan.OwnerKey)
                NpcPartnerBody.EndOuting(NpcProfileStore.FindByKey(plan.OwnerKey), null);
            // Reason: while they are away on an errand or waiting at the meeting place, nobody walks beside the player.
            plan.PartyAway = SendsAway(plan);
            if (plan.PartyAway)
                NpcPlanParty.Clear(plan);
            else
                NpcPlanParty.Maintain(plan);
            int building = NpcPartnerBody.CurrentBuilding();
            if (NpcPlanErrand.Tick(plan, s, building))
                return;
            // Reason: a fight with no known place happens out in the streets of the town, never inside the room
            // where the plan was made.
            bool there = s.Building != 0 ? building == s.Building :
                         Town() == plan.Town && (s.Do != "fight" || !GameManager.Instance.PlayerEnterExit.IsPlayerInside);
            switch (s.Do)
            {
                case "go":
                    if (there) Complete(plan, s, "You reached " + (s.Place.Length > 0 ? s.Place : "the place") + ".");
                    break;
                case "fight":
                    // Reason: F-mercy-yield - yield at low HP; corpses never beg (Complete only).
                    if (NpcPlanParty.TryYield(plan, s)) break;
                    if (s.Left <= 0) { NpcNemesis.FromFight(plan, s); Complete(plan, s, "The fight is won."); }
                    else if (there) NpcPlanParty.SpawnFoes(s);
                    break;
                case "spread":
                    Complete(plan, s, NpcPlanSpread.Do(plan, s)); // F-spread-hear
                    break;
                case "quest":
                    if (s.QuestName.Length == 0) StartQuest(plan, s);
                    break;
                case "guards": NpcPlanWatch.Tick(plan, s); break;
                case "report":
                    // Reason: someone fighting beside the player has nobody to report back to - it is done together.
                    if (plan.OwnerComes)
                    {
                        s.Done = true;
                        Finish(plan, true, null);
                    }
                    break;
                default: NpcPlanDeeds.Tick(plan, s); break;
            }
        }

        public static void Complete(ActivePlan plan, PlanStep s, string hud)
        {
            s.Done = true;
            NpcReward.OnStep(plan, hud);
            PlanStep next = Next(plan);
            NpcPlanTrack.Log(plan, hud);
            NpcHud.Say(hud + (next != null ? " Next: " + Describe(next) + "." : ""), 5f);
            NpcWorldStore.Save();
        }

        /// <summary>Talking to someone moves "talk" and "report" steps along.</summary>
        public static void OnTalk(NpcProfile p)
        {
            if (p == null)
                return;
            foreach (ActivePlan plan in All.ToArray())
            {
                PlanStep s = Next(plan);
                // Reason: a plan with only "come back to me" left has nothing to wait for; seeing its owner ends it.
                if (s == null || (plan.Waiting && s.Do != "report"))
                    continue;
                // Reason: a hello is not the task; the step ends once the player raises the matter (NpcPlanTalk.OnSaid).
                if (s.Do == "talk" && NpcPlanTalk.Is(plan, s, p))
                    NpcPlanTalk.OnMeet(plan, s, p);
                // Reason: coming back to report needs something to report - a hello right after agreeing ends nothing.
                else if (s.Do == "report" && p.Key == plan.OwnerKey && (NpcPlanTrack.Achieved(plan) || NpcPlanTrack.Hopeless(plan)))
                {
                    s.Done = true;
                    Finish(plan, true, null);
                }
            }
        }

        public static void Abandon() { Abandon(Current); }

        public static void Abandon(ActivePlan plan) { Cancel(plan, "You gave up on it."); }

        /// <summary>Called off: not tried and lost - the plan simply will not happen (ledger stage "cancelled").</summary>
        public static void Cancel(ActivePlan plan, string why)
        {
            if (plan != null && All.Contains(plan))
                Finish(plan, false, why, "cancelled");
        }

        public static void Fail(ActivePlan plan, string why)
        {
            Finish(plan, false, why);
        }

        static void Finish(ActivePlan plan, bool success, string why, string stage = null)
        {
            // Reason: a plan ends once - a second call (quest end, talk and timeout in the same frame) wrote the result again.
            if (plan == null || !All.Contains(plan))
                return;
            string own = NpcPlanOutcome.OwnFailure(plan);
            if (success && !NpcPlanTrack.Achieved(plan))
            {
                success = false;
                why = own ?? "Nothing in it was really done - no step you took part in came off.";
            }
            NpcProfile owner = NpcProfileStore.FindByKey(plan.OwnerKey);
            TownState town = NpcWorldStore.Town(plan.Region, plan.Town);
            int fought = 0;
            foreach (PlanStep s in plan.Steps)
                if (s.Do == "fight") fought += s.Count - Mathf.Max(0, s.Left);
            bool calledOff = stage == "cancelled";
            string summary = (success ? "Done: " : calledOff ? "Called off: " : "Failed: ") + plan.Goal + (fought > 0 ? " (" + fought + (fought == 1 ? " foe beaten)" : " foes beaten)") : "") +
                             (why != null ? ". " + why : ".") +
                             (plan.Choices.Count > 0 ? " The player chose: " + string.Join("; ", plan.Choices.ToArray()) + "." : "");
            if (owner != null && !(success && NpcPlanOutcome.IsService(plan)))
            {
                owner.Disposition = Mathf.Clamp(owner.Disposition + (success ? 12 : own != null ? 0 : -5), -100, 100);
                // Reason: T3.01 - plan end memory carries the plan's ledger id and town as place.
                NpcMemory.Note(owner,
                    (success ? "The stranger and I did it: " : calledOff ? "Our plan was called off: " : "Our plan failed: ") + plan.Goal + ".",
                    "plan", success ? 95 : 80, plan.LedgerId > 0 ? ("E" + plan.LedgerId) : "", plan.Town);
                if (success)
                    NpcFeelings.Feel(owner, 20, 0, 0, 0, 0, "we did it together");
            }
            NpcLedger.Ended(plan, stage ?? (success ? "completed" : "failed"), summary);
            if (success) NpcCrew.Welcome(plan);
            // Reason: the end of a plan is a result the player can see and feel - what changed, rewards, news - like a quest.
            NpcPlanOutcome.Settle(plan, owner, success, summary);
            NpcWorldStore.Record(town, (owner != null ? owner.Name : "Someone") + " and the stranger - " + summary);
            if (success && !NpcPlanOutcome.IsService(plan))
            {
                NpcWorldStore.AddGossip(town, (owner != null ? owner.Name : "Someone") + " tells everyone how the stranger helped: " + plan.Goal + ".", 3);
                NpcWorldStore.AddDeed(plan.Goal + " (with " + plan.OwnerName + ")");
            }
            Release(plan);
            All.Remove(plan);
            NpcOwnWordKeep.PlanEnded(plan, success, calledOff); // Reason: a word given about this deed is kept by its end, void if called off.
            NpcSaga.OnPlanEnded(plan, success, summary);
            NpcPlanQueue.Resume(plan.OwnerKey);
            NpcProfileStore.MarkDirty();
            NpcWorldStore.MarkDirty();
        }

        /// <summary>Plans switched off: every plan ends quietly - no failure, no blame, markers and helpers gone.</summary>
        public static void PutAway()
        {
            if (All.Count == 0)
                return;
            foreach (ActivePlan plan in All.ToArray())
            {
                NpcLedger.Ended(plan, "cancelled", "plans were switched off");
                Release(plan);
            }
            All.Clear();
            NpcWaypoint.Clear();
            NpcPlanTrack.Reset();
            NpcHud.Say("Plans are switched off - your open plans were put away.", 5f);
            NpcProfileStore.MarkDirty();
            NpcWorldStore.MarkDirty();
        }

        /// <summary>The owner goes back to their life and the allies go home.</summary>
        public static void Release(ActivePlan plan)
        {
            NpcPlanErrand.Linger(plan);
            NpcPlanParty.Clear(plan);
            NpcPlanParty.ReleaseAllies(plan);
            // Reason: a plan that ended, failed or was given up leaves no marks on the map.
            if (plan != null)
            {
                NpcWaypoint.Forget(plan.OwnerName);
                NpcPlanFetch.Drop(plan);
                foreach (PlanStep st in plan.Steps)
                {
                    NpcWaypoint.Forget(st.Place);
                    NpcWaypoint.Forget(st.Name);
                }
            }
            NpcProfile owner = plan != null ? NpcProfileStore.FindByKey(plan.OwnerKey) : null;
            if (owner != null && owner.Status == "with_player" && NpcWorldStore.World.OutingKey != owner.Key)
            {
                owner.Status = "home";
                owner.AwayPlace = "";
            }
        }

        static string Str(Dictionary<string, fsData> d, string key) { return NpcJsonRead.Str(d, key); }
        static int Int(Dictionary<string, fsData> d, string key) { return NpcJsonRead.Int(d, key); }
    }
}
