// NPC Minds - several plans at once. Plans with different people run side by side. A new plan that needs another
// one first ("once Evelolda is back with the fighters...") waits for it and starts by itself; one that clashes with
// another (the same person, both need the player beside them now, two meetings at the same hour in different
// places) asks the player which comes first.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace NpcMinds
{
    public static class NpcPlanQueue
    {
        const int MeetClashMinutes = 90, Hours = 24, MaxWaitDays = 7;
        static readonly Regex After = new Regex(@"\b(after|once|until|wait for|first finish)\b", RegexOptions.IgnoreCase);
        static readonly Regex OnceDone = new Regex(@"\b(after|once|when|until)\b.{0,40}\b(done|finished|back|returns?|over)\b", RegexOptions.IgnoreCase);

        /// <summary>Ends a plan whose owner died, was jailed or exiled. True when it was ended.</summary>
        public static bool OwnerGone(ActivePlan plan)
        {
            NpcProfile owner = NpcProfileStore.FindByKey(plan.OwnerKey);
            if (owner == null || (owner.Status != "dead" && owner.Status != "jailed" && owner.Status != "exiled"))
                return false;
            string why = owner.Status == "dead" ? owner.Name + " is dead." : owner.Name + (owner.Status == "jailed" ? " was thrown in jail." : " was exiled.");
            NpcPlan.Fail(plan, why);
            return true;
        }

        /// <summary>Decides when the new plan runs. Returns the words for the talk window ("" = it starts now).</summary>
        public static string Arrange(ActivePlan plan, NpcProfile owner, string words)
        {
            words = words ?? "";
            foreach (ActivePlan other in NpcPlan.All)
                if (other != plan && DependsOn(other, words))
                {
                    Wait(plan, other);
                    return "It starts once your plan with " + other.OwnerName + " is done.";
                }
            foreach (ActivePlan other in NpcPlan.All)
            {
                if (other == plan || other.Waiting)
                    continue;
                string why = Clash(plan, other);
                if (why == null)
                    continue;
                Wait(plan, other);
                Ask(plan, other, why);
                return "It clashes with your plan with " + other.OwnerName + " (" + why + ") - choose which comes first.";
            }
            return "";
        }

        /// <summary>A plan ended: those waiting for it begin, unless they clash with one still running.</summary>
        public static void Resume(string finishedKey)
        {
            foreach (ActivePlan a in NpcPlan.All.ToArray())
            {
                if (!a.Waiting || (a.AfterKey != finishedKey && NpcPlan.Of(a.AfterKey) != null))
                    continue;
                ActivePlan blocker = null;
                string why = null;
                foreach (ActivePlan other in NpcPlan.All)
                    if (other != a && !other.Waiting && (why = Clash(a, other)) != null)
                    {
                        blocker = other;
                        break;
                    }
                if (blocker != null)
                    a.AfterKey = blocker.OwnerKey;
                else
                    Activate(a);
            }
        }

        /// <summary>
        /// A waiting plan whose first plan is gone starts; one that has waited a week is called off.
        /// Reason: a plan waiting for one that ended without Resume (plans put away, an owner retired) waited forever.
        /// </summary>
        public static void CheckWaiting(ActivePlan plan)
        {
            ActivePlan first = NpcPlan.All.Find(o => o != plan && o.OwnerKey == plan.AfterKey);
            if (first == null)
            {
                Resume(plan.AfterKey);
                return;
            }
            LedgerEvent start = NpcLedger.Find(plan.LedgerId);
            if (start != null && NpcWorldStore.Today() - start.Day >= MaxWaitDays)
                NpcPlan.Cancel(plan, "It waited " + MaxWaitDays + " days for the plan before it, which never ended.");
        }

        /// <summary>The player starts a waiting plan now: every running plan that clashes with it waits for it instead.</summary>
        public static void StartNow(ActivePlan plan)
        {
            if (!plan.Waiting || !NpcPlan.All.Contains(plan))
                return;
            foreach (ActivePlan other in NpcPlan.All.ToArray())
                if (other != plan && !other.Waiting && Clash(plan, other) != null)
                    Pause(other, plan.OwnerKey);
            Activate(plan);
        }

        /// <summary>The words name someone whose plan is still going and say "after" / "once ... back".</summary>
        static bool DependsOn(ActivePlan other, string words)
        {
            if (!After.IsMatch(words))
                return false;
            string first = other.OwnerName.Split(' ')[0];
            if (first.Length >= 3 && Regex.IsMatch(words, @"\b" + Regex.Escape(first) + @"\b", RegexOptions.IgnoreCase))
                return true;
            // Reason: "after that we go to the tavern" is a step of this plan; only "once it is done/back" points at the other one.
            return NpcPlan.All.Count == 2 && OnceDone.IsMatch(words);
        }

        /// <summary>Why the two cannot run at the same time, or null.</summary>
        static string Clash(ActivePlan plan, ActivePlan other)
        {
            if (other.Allies.Exists(x => x.EndsWith("|" + plan.OwnerKey)) || plan.Allies.Exists(x => x.EndsWith("|" + other.OwnerKey)))
                return "the same person is needed in both";
            if (NeedsYouNow(plan) && NeedsYouNow(other))
                return "both need you beside them right now";
            PlanStep a = Open(plan, "meet"), b = Open(other, "meet");
            if (a != null && b != null && a.Building != b.Building)
            {
                int at = a.AtMinute >= 0 ? a.AtMinute : a.Hour >= 0 ? NpcDates.MeetMinute(a.Hour) : -1;
                int bt = b.AtMinute >= 0 ? b.AtMinute : b.Hour >= 0 ? NpcDates.MeetMinute(b.Hour) : -1;
                if (at >= 0 && bt >= 0 && Mathf.Abs(at - bt) < MeetClashMinutes)
                    return "you would have to be at " + a.Place + " and " + b.Place + " around " + NpcDates.HourText(at);
            }
            return null;
        }

        /// <summary>The plan has people walking beside the player now (not off on an errand).</summary>
        static bool NeedsYouNow(ActivePlan p)
        {
            PlanStep s = NpcPlan.Next(p);
            // Reason: a plan with only "report back" left is done in all but name; it never makes another one wait.
            if (s == null || s.Do == "errand" || s.Do == "meet" || s.Do == "report" || p.PartyAway)
                return false;
            return p.OwnerComes || p.Allies.Count > 0;
        }

        static void Ask(ActivePlan plan, ActivePlan other, string why)
        {
            string text = "Your new plan with " + plan.OwnerName + " (" + plan.Goal + ") clashes with your plan with " + other.OwnerName +
                          " (" + other.Goal + "): " + why + ".\n\nDo the NEW one first?\nYes: " + other.OwnerName + "'s plan waits until this one is done." +
                          "\nNo: this one waits until " + other.OwnerName + "'s is done.";
            var box = NpcPlanChoice.YesNo(text, DaggerfallUI.UIManager.TopWindow);
            box.OnButtonClick += (sender, button) =>
            {
                sender.CloseWindow();
                if (button != DaggerfallMessageBox.MessageBoxButtons.Yes || !NpcPlan.All.Contains(plan) || !NpcPlan.All.Contains(other))
                    return;
                Pause(other, plan.OwnerKey);
                Activate(plan);
            };
            box.Show();
        }

        static void Wait(ActivePlan plan, ActivePlan first)
        {
            plan.Waiting = true;
            plan.AfterKey = first.OwnerKey;
        }

        /// <summary>A running plan steps aside for another: its people go back to their lives until it resumes.</summary>
        static void Pause(ActivePlan plan, string afterKey)
        {
            Wait(plan, NpcPlan.Of(afterKey) ?? plan);
            plan.AfterKey = afterKey;
            plan.PartyAway = false;
            NpcPlanParty.Clear(plan);
            NpcProfile owner = NpcProfileStore.FindByKey(plan.OwnerKey);
            if (owner != null)
            {
                if (owner.Status == "with_player")
                {
                    owner.Status = "home";
                    owner.AwayPlace = "";
                }
                NpcProfileStore.AddMemory(owner, "The stranger asked me to wait - something else comes first. Our plan comes after.");
            }
            NpcHud.Say(plan.OwnerName + "'s plan waits: " + plan.Goal + ".", 5f);
            NpcWorldStore.Save();
        }

        /// <summary>A waiting plan begins now.</summary>
        static void Activate(ActivePlan plan)
        {
            plan.Waiting = false;
            plan.AfterKey = "";
            foreach (PlanStep s in plan.Steps)
                if (!s.Done && (s.Do == "errand" || s.Do == "meet"))
                    s.AtMinute = -1;
            plan.UntilMinute = Mathf.Max(plan.UntilMinute, NpcProfileStore.CurrentMinute() + Hours * 60);
            NpcProfile owner = NpcProfileStore.FindByKey(plan.OwnerKey);
            NpcPlan.Launch(plan, owner);
            PlanStep next = NpcPlan.Next(plan);
            NpcHud.Say("Now your plan with " + plan.OwnerName + " begins: " + plan.Goal + "." +
                                    (next != null ? " Next: " + NpcPlan.Describe(next) + "." : ""), 6f);
            NpcProfileStore.MarkDirty(); // Reason: Activate during expire/queue tests must not dump Profiles.
            NpcWorldStore.MarkDirty();
        }

        static PlanStep Open(ActivePlan plan, string verb)
        {
            foreach (PlanStep s in plan.Steps)
                if (!s.Done && s.Do == verb)
                    return s;
            return null;
        }

        /// <summary>T1.02 chord: a waiting plan whose start is MaxWaitDays old is called off.</summary>
        public static string TestExpire(TownState t, List<NpcProfile> folk)
        {
            string result = "expire ok=False";
            try
            {
                NpcProfile a = folk != null ? folk.Find(x => x != null && SocietySim.CanAct(x) && x.Occupation != "child") : null;
                NpcProfile b = folk != null ? folk.Find(x => x != null && SocietySim.CanAct(x) && x != a && x.Occupation != "child") : null;
                if (t == null || a == null || b == null)
                    return WriteExpire("expire ok=False need folk");
                // Reason: drop prior test plans for these keys so Clash/Wait state is clean.
                foreach (ActivePlan old in NpcPlan.All.ToArray())
                    if (old != null && (old.OwnerKey == a.Key || old.OwnerKey == b.Key) && old.Source == "expire_test")
                        NpcPlan.Cancel(old, "expire test cleanup");
                var first = new ActivePlan
                {
                    OwnerKey = a.Key, OwnerName = a.Name, Region = t.Region, Town = t.Town,
                    Goal = "expire-test first plan", Source = "expire_test", Waiting = false
                };
                first.Steps.Add(new PlanStep { Do = "talk", Name = b.Name });
                NpcPlan.All.Add(first);
                NpcLedger.Started(first);
                var wait = new ActivePlan
                {
                    OwnerKey = b.Key, OwnerName = b.Name, Region = t.Region, Town = t.Town,
                    Goal = "expire-test waiting plan", Source = "expire_test", Waiting = true, AfterKey = a.Key
                };
                wait.Steps.Add(new PlanStep { Do = "talk", Name = a.Name });
                NpcPlan.All.Add(wait);
                NpcLedger.Started(wait);
                LedgerEvent start = NpcLedger.Find(wait.LedgerId);
                bool aged = false;
                if (start != null)
                {
                    start.Day = NpcWorldStore.Today() - MaxWaitDays;
                    aged = true;
                }
                CheckWaiting(wait);
                bool gone = !NpcPlan.All.Contains(wait);
                bool cancelled = false;
                if (wait.LedgerId > 0)
                {
                    List<LedgerEvent> ends = NpcLedger.Of(b.Key, 8);
                    foreach (LedgerEvent e in ends)
                        if (e != null && e.Parent == wait.LedgerId && e.Stage == "cancelled")
                        { cancelled = true; break; }
                }
                if (NpcPlan.All.Contains(first))
                    NpcPlan.Cancel(first, "expire test cleanup");
                if (NpcPlan.All.Contains(wait))
                    NpcPlan.Cancel(wait, "expire test cleanup");
                bool ok = aged && gone && cancelled;
                result = "expire aged=" + aged + " gone=" + gone + " cancelled=" + cancelled + " ok=" + ok;
            }
            catch (Exception ex)
            {
                result = "expire ok=False err=" + (ex.Message != null ? ex.Message : "ex");
            }
            return WriteExpire(result);
        }

        static string WriteExpire(string result)
        {
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "expire_test.txt"), result);
            }
            catch { }
            return result;
        }
    }
}
