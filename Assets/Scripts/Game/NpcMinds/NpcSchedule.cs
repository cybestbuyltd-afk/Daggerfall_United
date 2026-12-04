// NPC Minds - schedule as state: activity (work/tavern/home/...) plus a place label both hourly and daily paths write.
// Reason: Doing was free text only, so walk-to-work and Bio guessed from words, and the daily sim never set a place.
// T2.03: one Apply() both NpcDayLife and SocietySim call, so the same hour yields the same Activity + Place.
using System.Collections.Generic;
using DaggerfallWorkshop.Game;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcSchedule
    {
        /// <summary>Sets Activity, Place, Doing and Why for this hour. Same inputs -> same state on every path.</summary>
        public static void Apply(NpcProfile p, LifeState l, TownSim ts, int hour)
        {
            if (p == null || l == null)
                return;
            // Reason: T7.04 - children follow home/play/sleep, not adult work hours.
            if (p.Occupation == "child")
            {
                NpcGrowing.ChildRoutine(p, l, hour);
                return;
            }
            string where = NpcRoutine.Where(p, hour);
            // Reason: T2.09 — broken well + thirst diverts tavern/festival hours to stream fetch (home water untouched).
            if (NpcWater.DivertLeisure(p, l, ts, where))
                return;
            l.Activity = where;
            l.Place = PlaceOf(p, where);
            bool asleep = where == NpcRoutine.Asleep || (l.Energy < 10 && where == NpcRoutine.Home);
            if (asleep)
            {
                string why = l.Home == "inn" ? "a bed at the inn" : l.Home == "rough" ? "sleeping rough" :
                             l.Energy < 40 ? "worn out" : "it is night";
                NpcEconomy.Doing(l, "asleep", why);
                return;
            }
            if (NpcTownClean.OnDuty(p) && hour >= 8 && hour < 16)
            {
                l.Activity = NpcRoutine.Work;
                l.Place = "the streets";
                NpcEconomy.Doing(l, "taking the dead off the streets", "the town sent them to clear the bodies");
                return;
            }
            Festival fest = NpcFestivals.Today(p.Region, p.Town);
            string fair = NpcTownFair.Today(p.Region, p.Town);
            switch (where)
            {
                case NpcRoutine.Work:
                {
                    // Reason: the profession book gives the trade its steps; the step of the hour is what they are at.
                    string step = NpcTradeWork.Verb(p, hour);
                    NpcEconomy.Doing(l, WorkWords(p, ts) + (step.Length > 0 ? ", " + step : ""), "it is their working hours");
                }
                    break;
                case NpcRoutine.Tavern:
                    NpcEconomy.Doing(l, p.Occupation == "innkeeper" || p.Occupation == "cook" ? "serving at the tavern" : "drinking at the tavern",
                                     p.Occupation == "innkeeper" || p.Occupation == "cook" ? "it is their trade" : "they spend their evenings there");
                    break;
                case NpcRoutine.Temple:
                    NpcEconomy.Doing(l, "at the temple", "they serve there");
                    break;
                case NpcRoutine.Festival:
                {
                    string stall = NpcTownFair.StallOf(p);
                    // Reason: on a holiday of the calendar each person has a part of their own in it (NpcHoliday).
                    string part = fair == null && fest == null ? NpcHoliday.Doing(p) : "";
                    if (stall.Length > 0)
                        NpcEconomy.Doing(l, "selling their wares at " + stall, "the council opened the square to sellers");
                    else if (part.Length > 0)
                        NpcEconomy.Doing(l, part, "it is " + NpcHoliday.Name(p));
                    else
                        NpcEconomy.Doing(l, "out celebrating " + (fair != null ? fair : fest != null ? fest.Name : "the holiday"),
                            fest != null ? fest.Why : "the town is gathered for it");
                    break;
                }
                default:
                    if (NpcRoutine.KeptInAt(p, NpcRoutine.Usual(p, hour), hour))
                    {
                        // Reason: F-indoors-why - warn StaysHome is not a street killing.
                        string whyIn = NpcStreetViolence.KillingsLately(p.Region, p.Town) > 0
                            ? "there was killing in the streets"
                            : "they were warned to stay close to home after dark";
                        NpcEconomy.Doing(l, "keeping indoors", whyIn);
                    }
                    else if (hour >= 8 && hour < 18 && l.Energy >= 25 && NpcTownCensus.KeepsHouse(p))
                        // Reason: what the record says they do is what the player sees: they are in their house.
                        NpcEconomy.Doing(l, "at home, about their own work", "they have no shop or hall to go to");
                    else
                        NpcEconomy.Doing(l, l.Energy < 25 ? "resting at home" : "at home", l.Energy < 25 ? "they are tired" : "their work is done");
                    break;
            }
        }

        /// <summary>Human place for a routine slot: workplace, home name, tavern, temple, square, or town streets.</summary>
        public static string PlaceOf(NpcProfile p, string where)
        {
            if (p == null)
                return "";
            switch (where ?? "")
            {
                case NpcRoutine.Work:
                    string work = NpcWorkplace.Label(p);
                    return string.IsNullOrEmpty(work) ? "at work in " + p.Town : work;
                case NpcRoutine.Tavern:
                    return "the tavern";
                case NpcRoutine.Temple:
                    return "the temple";
                case NpcRoutine.Festival:
                    return "the town square";
                case NpcRoutine.Asleep:
                case NpcRoutine.Home:
                    if (p.HomeKey != 0 && !string.IsNullOrEmpty(p.HomeName))
                        return p.HomeName;
                    if (p.Home == NpcHomes.Homeless)
                        return "homeless in " + p.Town;
                    return "home in " + p.Town;
                default:
                    return p.Town;
            }
        }

        /// <summary>Path goal word for street walkers from Activity (not fragile Doing text).</summary>
        public static string PathGoal(NpcProfile p)
        {
            LifeState l = NpcSimStore.Life(p);
            string a = l.Activity ?? "";
            if (a == NpcRoutine.Work)
            {
                if ((l.Doing ?? "").StartsWith("taking the dead"))
                return "square";
            if ((l.Doing ?? "").StartsWith("building "))
                    return "site";
                if (p.WorkKey != 0)
                    return "work";
                return "";
            }
            // Reason: cooks/innkeepers schedule as "tavern" all day, but that building is their WorkKey - walk-to-work
            // must report goal "work" (T2.04), while evening drinkers (no WorkKey) still path as "tavern".
            if (a == NpcRoutine.Tavern)
                return p.WorkKey != 0 ? "work" : "tavern";
            if (a == NpcRoutine.Temple)
                return p.WorkKey != 0 ? "work" : "temple";
            if (a == NpcRoutine.Asleep || a == NpcRoutine.Home)
                return p.HomeKey != 0 ? "home" : "";
            if (a == NpcRoutine.Festival)
                return "square";
            return "";
        }

        /// <summary>Daily path: stamp the same schedule state the hourly path would at this hour.</summary>
        public static void StampNow(List<NpcProfile> folk)
        {
            if (folk == null || folk.Count == 0)
                return;
            int hour = NpcRoutine.Hour();
            TownSim ts = NpcSimStore.Town(folk[0].Region, folk[0].Town);
            int stamped = 0;
            foreach (NpcProfile p in folk)
            {
                if (!SocietySim.CanAct(p) && !(p.Occupation == "child" && p.Status == "home"))
                    continue;
                Apply(p, NpcSimStore.Life(p), ts, hour);
                stamped++;
            }
            // #region agent log
            NpcHandover.Dbg("H190", "schedule stamped", "{\"town\":" + NpcHandover.Q(folk[0].Town) + ",\"hour\":" + hour +
                            ",\"people\":" + stamped + "}");
            // #endregion
        }

        /// <summary>True when two schedule snapshots match (Activity + Place) for the acceptance check.</summary>
        public static bool Same(LifeState a, LifeState b)
        {
            return a != null && b != null && a.Activity == b.Activity && a.Place == b.Place;
        }

        static string WorkWords(NpcProfile p, TownSim ts)
        {
            if (ts != null)
            {
                Project pr = ts.Projects.Find(x => x.Status == "building" && x.Workers.Contains(p.Key));
                if (pr != null)
                    return "building " + pr.Name;
            }
            string at = NpcWorkplace.Label(p);
            switch (p.Occupation ?? "")
            {
                case "fisher": return "out fishing" + (string.IsNullOrEmpty(at) ? "" : " at " + at);
                case "farmer": return "working the fields" + (string.IsNullOrEmpty(at) ? "" : " (" + at + ")");
                case "hunter": return "hunting in the woods";
                case "herbalist": return "gathering herbs";
                case "guard": return ts != null && ts.GuardFund > 0 ? "on extra watch the council pays for" : NpcRoutine.NightWatch(p) ? "on the night watch" : "on watch";
                case "smith": return "at the forge" + (string.IsNullOrEmpty(at) ? "" : " (" + at + ")");
                case "child": return "playing";
                case "adventurer": return "looking for work worth a sword";
                default:
                    if (p.HasShop)
                        return "minding " + p.ShopName;
                    return string.IsNullOrEmpty(at) ? "at work as " + NpcWords.A(p.Occupation) : "at work at " + at;
            }
        }
    }
}
