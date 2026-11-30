// NPC Minds - errands and meetings in a plan. The NPC can go somewhere ALONE ("I will go to the Fighters Guild and
// bring people"), is really gone from the street while doing it (and can be found there), and then waits with
// whoever they brought at the place and hour agreed with the player ("the Toad and Goat at five").
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using DaggerfallWorkshop.Game;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using FullSerializer;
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
    public static class NpcPlanErrand
    {
        const int ErrandMinutes = 90, MinErrand = 20, AfterErrand = 30, EarlyMinutes = 60, WaitMinutes = 180;

        static PlanStep warnedEarly;
        static string lingerKey;      // the owner stays where the player met them after the plan ends, until the player leaves
        static int lingerBuilding;

        /// <summary>First name of the one whose plan holds this step.</summary>
        public static string OwnerOf(PlanStep step)
        {
            foreach (ActivePlan plan in NpcPlan.All)
                if (plan.Steps.Contains(step))
                    return First(plan);
            return "they";
        }

        static string First(ActivePlan plan)
        {
            return plan.OwnerName.Length > 0 ? plan.OwnerName.Split(' ')[0] : "they";
        }

        public static string When(PlanStep s)
        {
            return s.AtMinute >= 0 ? "around " + NpcDates.HourText(s.AtMinute) : "after the errand";
        }

        /// <summary>Times the errand and the meeting, and sends the owner off when one of them comes next.</summary>
        public static void Begin(ActivePlan plan, NpcProfile owner)
        {
            int now = NpcProfileStore.CurrentMinute();
            PlanStep meet = Find(plan, "meet");
            if (meet != null && meet.Hour >= 0)
                meet.AtMinute = NpcDates.MeetMinute(meet.Hour);
            int errandEnd = now;
            foreach (PlanStep s in plan.Steps)
            {
                if (s.Done || s.Do != "errand")
                    continue;
                if (s.AtMinute < 0)
                {
                    int end = now + ErrandMinutes;
                    if (meet != null && meet.AtMinute >= 0)
                        end = Mathf.Min(end, meet.AtMinute - AfterErrand);
                    s.AtMinute = Mathf.Max(now + MinErrand, end);
                }
                errandEnd = Mathf.Max(errandEnd, s.AtMinute);
            }
            if (meet != null && meet.AtMinute < 0)
                meet.AtMinute = errandEnd + AfterErrand;
            if (meet != null && meet.AtMinute > plan.UntilMinute - WaitMinutes)
                plan.UntilMinute = meet.AtMinute + WaitMinutes + 60;

            PlanStep next = NpcPlan.Next(plan);
            if (owner == null || next == null || (next.Do != "errand" && next.Do != "meet"))
                return;
            // Reason: someone sent off alone is not walking beside the player, whatever the plan said before.
            bool wasAway = plan.PartyAway && owner.Status == "with_player";
            plan.PartyAway = true;
            plan.OwnerComes = false;
            owner.Status = "with_player";
            owner.StatusUntilDay = -1;
            owner.AwayPlace = next.Do == "errand" ? "at " + Place(next) + " for the stranger" : "on the way to meet the stranger at " + Place(next);
            if (!wasAway)
                NpcProfileStore.AddMemory(owner, next.Do == "errand"
                ? "I went alone to " + Place(next) + (next.Text.Length > 0 ? " to " + next.Text : "") + ", as the stranger asked."
                : "I agreed to meet the stranger at " + Place(next) + " " + When(next) + ".");
        }

        /// <summary>Runs an errand or meeting step. Returns true when the step is one of them.</summary>
        public static bool Tick(ActivePlan plan, PlanStep s, int building)
        {
            int now = NpcProfileStore.CurrentMinute();
            if (NpcPlanFetch.Upgrade(plan, s) || NpcCrew.Blocked(plan, s))
                return true;
            if (s.Do == "errand")
            {
                if (now >= s.AtMinute)
                    FinishErrand(plan, s);
                return true;
            }
            if (s.Do != "meet")
                return false;
            if (now > s.AtMinute + WaitMinutes)
            {
                NpcProfile owner = NpcProfileStore.FindByKey(plan.OwnerKey);
                if (owner != null)
                {
                    NpcFeelings.Feel(owner, 0, 15, 0, 15, 0, "the stranger never came to our meeting");
                    NpcProfileStore.AddMemory(owner, "I waited at " + Place(s) + " but the stranger never came.");
                }
                NpcPlan.Fail(plan, First(plan) + " waited at " + Place(s) + " but you never came.");
                return true;
            }
            bool there = s.Building != 0 ? building == s.Building : Town() == plan.Town;
            if (!there)
                return true;
            if (now < s.AtMinute - EarlyMinutes)
            {
                if (warnedEarly != s)
                {
                    warnedEarly = s;
                    NpcHud.Say(First(plan) + " is not here yet - you agreed on " + When(s) + ".", 5f);
                }
                return true;
            }
            Arrive(plan, s, building);
            return true;
        }

        static void FinishErrand(ActivePlan plan, PlanStep s)
        {
            NpcProfile owner = NpcProfileStore.FindByKey(plan.OwnerKey);
            string place = Place(s);
            if (owner != null && s.Count > 0)
                NpcPlan.AddAllies(plan, owner, Mathf.Clamp(s.Count, 1, 3), s.Who.Length > 0 ? s.Who : "people from " + place);
            string party = Party(plan);
            NpcCrew.SetToWork(plan, owner, place, s);
            // Reason: "warn the miller" used to end on the timer whether or not the miller was alive or ever heard it.
            string reach = NpcPlanReach.Apply(plan, s);
            if (owner != null)
                NpcProfileStore.AddMemory(owner, s.Skipped ? "I went to " + place + " for the stranger, but " + reach
                    : "At " + place + " I " + (s.Text.Length > 0 ? "went to " + s.Text : "did what I promised the stranger") +
                      (party.Length > 0 ? "; " + party + " came with me." : "."));
            NpcWorldStore.Record(NpcWorldStore.Town(plan.Region, plan.Town),
                plan.OwnerName + " went to " + place + " for the stranger" + (s.Text.Length > 0 ? " (" + s.Text + ")" : "") +
                (s.Skipped ? ", but " + reach : (party.Length > 0 ? " and came back with " + party : "") + "."));
            // Reason: "tell the innkeeper I'll be late" ended at the door - nobody inside ever heard it. Those who work there now know.
            if (s.Building != 0 && s.Text.Length > 0)
                foreach (NpcProfile staff in NpcProfileStore.AllInTown(plan.Region, plan.Town))
                    if (staff.HomeKey == s.Building && staff.HasShop && staff.Key != plan.OwnerKey && staff.Status != "dead")
                        NpcProfileStore.AddMemory(staff, plan.OwnerName + " came by for the stranger: " + s.Text + ".");

            Back(plan, s, owner);
            // Reason: "Vannolda is in jail - Evelyvyra could not warn her. Evelyvyra is done at Vannolda" - a failed errand did nothing there.
            if (s.Skipped)
                NpcPlan.Complete(plan, s, reach + " " + plan.OwnerName + (plan.OwnerComes ? " comes back to you." : " gives it up."));
            else
                NpcPlan.Complete(plan, s, (reach != null ? reach + " " : "") + plan.OwnerName + " is done at " + place + (party.Length > 0 ? ", with " + party : "") +
                                          (plan.OwnerComes ? " - and comes back to you." : "."));
        }

        /// <summary>After a step done away from the player: back to the player's side, or home when nothing shared is left.</summary>
        public static void Back(ActivePlan plan, PlanStep s, NpcProfile owner)
        {
            PlanStep after = After(plan, s);
            // Reason: another errand, the meeting or a report is still done apart from the player; only a shared step
            // (go, fight, quest...) brings them back to the player's side - otherwise the report ended the plan on arrival.
            if (after != null && !Apart(after))
                plan.OwnerComes = true;
            else if ((after == null || after.Do == "report") && owner != null && owner.Status == "with_player")
            {
                owner.Status = "home";
                owner.AwayPlace = "";
            }
        }

        static void Arrive(ActivePlan plan, PlanStep s, int building)
        {
            plan.MetBuilding = building;
            NpcProfile owner = NpcProfileStore.FindByKey(plan.OwnerKey);
            if (owner != null)
            {
                owner.Disposition = Mathf.Min(100, owner.Disposition + 3);
                NpcFeelings.Feel(owner, 12, -5, 0, 0, 0, "the stranger came to meet me as we agreed");
                NpcProfileStore.AddMemory(owner, "The stranger met me at " + Place(s) + " as we agreed.");
            }
            PlanStep after = After(plan, s);
            if (after != null && !Apart(after))
                plan.OwnerComes = true;
            string party = Party(plan);
            NpcPlan.Complete(plan, s, plan.OwnerName + " is here" + (party.Length > 0 ? " with " + party : "") +
                                      (after != null && after.Do == "report" ? ". Talk to " + plan.OwnerName + " about what comes next." : "."));
        }

        /// <summary>Steps the owner does away from the player (or that need the player to come and talk).</summary>
        static bool Apart(PlanStep s)
        {
            return s.Do == "errand" || s.Do == "meet" || s.Do == "report" || s.Do == "accuse" || s.Do == "tell" || s.Do == "spread" || s.Do == NpcPlanAct.Verb;
        }

        /// <summary>Plan owners the player should find here: at their errand, the meeting, or just after it.</summary>
        public static List<NpcProfile> WaitingAt(int building)
        {
            var found = new List<NpcProfile>();
            if (building == 0)
                return found;
            foreach (ActivePlan plan in NpcPlan.All)
            {
                PlanStep s = plan.Waiting || plan.OwnerComes ? null : NpcPlan.Next(plan);
                if (s == null)
                    continue;
                bool here = (s.Do == "errand" && s.Building == building) ||
                            (s.Do == "meet" && s.Building == building && NpcProfileStore.CurrentMinute() >= s.AtMinute - EarlyMinutes) ||
                            (s.Do == "report" && plan.MetBuilding == building);
                NpcProfile p = here ? NpcProfileStore.FindByKey(plan.OwnerKey) : null;
                if (p != null && p.Status == "with_player")
                    found.Add(p);
            }
            if (lingerKey != null && (building != lingerBuilding || NpcPlan.Of(lingerKey) != null))
                lingerKey = null;
            NpcProfile lingering = lingerKey != null ? NpcProfileStore.FindByKey(lingerKey) : null;
            if (lingering != null)
                found.Add(lingering);
            return found;
        }

        /// <summary>When the plan ends where the player met them, they stay there until the player leaves.</summary>
        public static void Linger(ActivePlan plan)
        {
            lingerKey = plan != null && plan.MetBuilding != 0 && !plan.OwnerComes && NpcPartnerBody.CurrentBuilding() == plan.MetBuilding
                ? plan.OwnerKey : null;
            lingerBuilding = lingerKey != null ? plan.MetBuilding : 0;
        }

        public static void Clear()
        {
            lingerKey = null;
            warnedEarly = null;
        }

        /// <summary>Prompt words for the owner: where they are in the plan right now.</summary>
        public static void Situation(StringBuilder sb, ActivePlan plan)
        {
            sb.Append("It is about ").Append(NpcRoutine.Hour().ToString("00")).Append(":00 now. ");
            foreach (PlanStep d in plan.Steps)
                if (d.Done && d.Do == "errand")
                    sb.Append("You already went alone to ").Append(Place(d)).Append(d.Text.Length > 0 ? " (" + d.Text + ")" : "")
                      .Append(" - tell what happened there in your own words. ");
            string party = Party(plan);
            if (party.Length > 0)
                sb.Append("The people with you: ").Append(party).Append(". ");
            PlanStep s = NpcPlan.Next(plan);
            if (s == null)
                return;
            if (s.Do == "errand")
                sb.Append("You are at ").Append(Place(s)).Append(" on your own errand for the plan").Append(s.Text.Length > 0 ? ": " + s.Text : "")
                  .Append(" - the player came to find you here. You are not following the player. ");
            else if (s.Do == "meet")
                sb.Append("You agreed to meet the player at ").Append(Place(s)).Append(' ').Append(When(s)).Append(". ");
            else if (s.Do == "report" && plan.MetBuilding != 0)
                sb.Append("You and the player met as agreed - now tell them what you found and what you think comes next. ");
        }

        static PlanStep Find(ActivePlan plan, string verb)
        {
            foreach (PlanStep s in plan.Steps)
                if (!s.Done && s.Do == verb)
                    return s;
            return null;
        }

        static PlanStep After(ActivePlan plan, PlanStep step)
        {
            bool seen = false;
            foreach (PlanStep s in plan.Steps)
            {
                if (seen && !s.Done)
                    return s;
                if (s == step)
                    seen = true;
            }
            return null;
        }

        static string Party(ActivePlan plan)
        {
            var names = new List<string>();
            foreach (string a in plan.Allies)
                names.Add(a.Split('|')[0]);
            return string.Join(", ", names.ToArray());
        }

        static string Place(PlanStep s)
        {
            return s.Place.Length > 0 ? s.Place : "the agreed place";
        }

        static string Town()
        {
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            return gps.CurrentLocation.Loaded ? gps.CurrentLocation.Name : "";
        }
    }
}
