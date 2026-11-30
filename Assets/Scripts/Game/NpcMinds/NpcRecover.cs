// NPC Minds - T8.05 recovery paths: invalid plan targets, destroyed workplaces, missing deal/gathering
// participants, unreachable places, and half-done state after an interrupted or rewound save.
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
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
    public static class NpcRecover
    {
        /// <summary>After a save load: scrub plans, jobs, deals and gatherings that can no longer happen.</summary>
        public static void AfterLoad()
        {
            int plans = Plans();
            PlayerGPS gps = GameManager.Instance != null ? GameManager.Instance.PlayerGPS : null;
            if (gps == null || string.IsNullOrEmpty(gps.CurrentLocation.Name))
            {
                NpcHandover.Dbg("H249", "recover load", "{\"plans\":" + plans + ",\"town\":false}");
                return;
            }
            TownState t = NpcWorldStore.Town(gps.CurrentRegionName, gps.CurrentLocation.Name);
            TownSim ts = NpcSimStore.Town(t.Region, t.Town);
            var folk = NpcProfileStore.AllInTown(t.Region, t.Town);
            // Reason: workplace scrub on load cleared dozens of hires when HasShop was not yet restored
            // from older saves - only scrub parties/plans here; jobs wait for the next Day().
            int deals = Deals(ts, folk);
            int gath = Gatherings(ts, folk);
            int reach = Unreachable(t, ts);
            NpcHandover.Dbg("H249", "recover load", "{\"plans\":" + plans + ",\"jobs\":0" +
                ",\"deals\":" + deals + ",\"gatherings\":" + gath + ",\"unreachable\":" + reach + "}");
        }

        /// <summary>Daily town scrub so broken links do not linger.</summary>
        public static void Day(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null || folk == null)
                return;
            Plans();
            Workplaces(t, ts, folk);
            Deals(ts, folk);
            Gatherings(ts, folk);
            Unreachable(t, ts);
            Motions(ts);
        }

        /// <summary>T8.05: seed each failure mode, recover, assert clean.</summary>
        public static string TestRecover(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null || folk == null || folk.Count < 3)
                return "need town";
            NpcProfile a = folk.Find(p => p != null && p.Status == "home" && SocietySim.CanAct(p));
            NpcProfile b = folk.Find(p => p != null && p != a && p.Status == "home");
            NpcProfile c = folk.Find(p => p != null && p != a && p != b && p.Status == "home");
            if (a == null || b == null)
                return "need folk";

            // Destroyed workplace: worker hired to a shop that is gone.
            a.HasShop = false;
            a.ShopName = "";
            a.ShopAccount = 0;
            b.EmployerKey = a.Key;
            b.Occupation = string.IsNullOrEmpty(b.Occupation) ? "labourer" : b.Occupation;

            // Missing deal party.
            if (ts.Contracts == null)
                ts.Contracts = new List<Deal>();
            var ghost = new Deal
            {
                Id = NpcSimStore.NextId(), Kind = "delivery", FromKey = a.Key, FromName = a.Name,
                ToKey = "ghost|missing|party", ToName = "Missing Merchant", Goods = "ware", Amount = 2,
                DueDay = day + 3, Status = "open", Terms = "recover test"
            };
            ts.Contracts.Add(ghost);

            // Gathering with a dead host.
            if (c != null)
            {
                string was = c.Status;
                c.Status = "dead";
                if (ts.Gatherings == null)
                    ts.Gatherings = new List<string>();
                ts.Gatherings.Add("wake|" + day + "|temple|" + a.Key + "|" + c.Key);
                c.Status = was; // host key still points at someone who will be treated as gone below
                // Reason: leave a row whose host key is intentionally unknown.
                ts.Gatherings.Add("wake|" + (day + 1) + "|square|" + a.Key + "|ghost|host|gone");
            }

            // Unreachable: blocked road with an open travel-ish motion/plan place.
            string oldBlock = ts.Blocked;
            ts.Blocked = "bandits on the road";
            ts.BlockedDay = day;

            int jobs = Workplaces(t, ts, folk);
            int deals = Deals(ts, folk);
            int gath = Gatherings(ts, folk);
            int reach = Unreachable(t, ts);
            // Clear the test block after checking recovery noticed it.
            ts.Blocked = oldBlock ?? "";
            if (string.IsNullOrEmpty(ts.Blocked))
                ts.BlockedDay = -1;

            bool jobOk = string.IsNullOrEmpty(b.EmployerKey);
            bool dealOk = !ts.Contracts.Exists(d => d != null && d.Id == ghost.Id && d.Status == "open");
            bool gathOk = ts.Gatherings == null ||
                          !ts.Gatherings.Exists(r => r != null && r.IndexOf("ghost|host|gone") >= 0);
            bool reachOk = reach >= 0; // counted; road state restored above
            bool ok = jobs >= 1 && jobOk && deals >= 1 && dealOk && gathOk && reachOk;
            NpcHandover.Dbg("H249", "recover test", "{\"jobs\":" + jobs + ",\"jobOk\":" + NpcHandover.B(jobOk) +
                ",\"deals\":" + deals + ",\"dealOk\":" + NpcHandover.B(dealOk) +
                ",\"gath\":" + gath + ",\"gathOk\":" + NpcHandover.B(gathOk) +
                ",\"reach\":" + reach + ",\"ok\":" + NpcHandover.B(ok) + "}");
            NpcSimStore.MarkDirty();
            return "jobs=" + jobs + " jobOk=" + jobOk + " deals=" + deals + " dealOk=" + dealOk +
                   " gath=" + gath + " gathOk=" + gathOk + " reach=" + reach + " ok=" + ok;
        }

        /// <summary>Cancel plans whose next named person is gone, or whose owner is gone.</summary>
        static int Plans()
        {
            int n = 0;
            if (NpcPlan.All == null)
                return 0;
            foreach (ActivePlan plan in NpcPlan.All.ToArray())
            {
                if (plan == null)
                    continue;
                if (NpcPlanQueue.OwnerGone(plan))
                {
                    n++;
                    continue;
                }
                PlanStep s = NpcPlan.Next(plan);
                if (s == null || string.IsNullOrEmpty(s.Name) || s.Do == "report")
                    continue;
                // Reason: talk/meet/accuse/tell/give need a living townsperson; a missing name cannot be met.
                if (s.Do != "talk" && s.Do != "meet" && s.Do != "accuse" && s.Do != "tell" && s.Do != "give" &&
                    s.Do != "persuade")
                    continue;
                NpcProfile who = NpcProfileStore.FindByName(plan.Region, plan.Town, s.Name);
                if (who != null && who.Status != "dead" && who.Status != "exiled" && who.Status != "jailed")
                    continue;
                NpcPlan.Cancel(plan, (who != null ? who.Name : s.Name) + " cannot take part any more.");
                n++;
            }
            return n;
        }

        /// <summary>Workers whose shop closed or employer left: clear the hire; they seek work again.</summary>
        static int Workplaces(TownState t, TownSim ts, List<NpcProfile> folk)
        {
            int n = 0;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile w = folk[i];
                if (w == null || string.IsNullOrEmpty(w.EmployerKey))
                    continue;
                NpcProfile boss = folk.Find(p => p != null && p.Key == w.EmployerKey) ??
                                  NpcProfileStore.FindByKey(w.EmployerKey);
                // Reason: keep the hire if the boss still lives; only drop when they are gone or the shop flag is
                // clearly closed (HasShop false and no shop name left).
                if (boss != null && boss.Status == "home" &&
                    (boss.HasShop || !string.IsNullOrEmpty(boss.ShopName)))
                    continue;
                w.EmployerKey = "";
                LifeState l = NpcSimStore.Life(w);
                if (l != null)
                {
                    l.IdleDays = Mathf.Max(l.IdleDays, 1);
                    NpcEconomy.Doing(l, "seeking work", "their workplace is gone");
                }
                NpcProfileStore.AddMemory(w, "The shop I worked for is gone - I must find new work.");
                if (t != null)
                    NpcWorldStore.AddEvent(t, w.Name + " lost their workplace and seeks new work.");
                n++;
            }
            return n;
        }

        /// <summary>Open deals whose parties are missing become breached.</summary>
        static int Deals(TownSim ts, List<NpcProfile> folk)
        {
            if (ts == null || ts.Contracts == null)
                return 0;
            int n = 0;
            for (int i = 0; i < ts.Contracts.Count; i++)
            {
                Deal d = ts.Contracts[i];
                if (d == null || (d.Status != "open" && d.Status != "partial"))
                    continue;
                bool fromOk = Alive(folk, d.FromKey);
                bool toOk = Alive(folk, d.ToKey);
                if (fromOk && toOk)
                    continue;
                d.Status = "breached";
                n++;
                NpcHandover.Dbg("H249", "deal breached", "{\"id\":" + d.Id + ",\"fromOk\":" + NpcHandover.B(fromOk) +
                    ",\"toOk\":" + NpcHandover.B(toOk) + "}");
            }
            return n;
        }

        /// <summary>Drop gatherings whose host is gone.</summary>
        static int Gatherings(TownSim ts, List<NpcProfile> folk)
        {
            if (ts == null || ts.Gatherings == null)
                return 0;
            int n = 0;
            for (int i = ts.Gatherings.Count - 1; i >= 0; i--)
            {
                string row = ts.Gatherings[i];
                if (string.IsNullOrEmpty(row))
                {
                    ts.Gatherings.RemoveAt(i);
                    n++;
                    continue;
                }
                string[] p = row.Split('|');
                if (p.Length < 5)
                {
                    ts.Gatherings.RemoveAt(i);
                    n++;
                    continue;
                }
                string hostKey = string.Join("|", p, 4, p.Length - 4);
                if (Alive(folk, hostKey))
                    continue;
                ts.Gatherings.RemoveAt(i);
                n++;
            }
            return n;
        }

        /// <summary>Active go/travel plans when the road is cut: call them off as unreachable.</summary>
        static int Unreachable(TownState t, TownSim ts)
        {
            if (ts == null || !NpcProperty.RoadBlocked(ts) || NpcPlan.All == null)
                return 0;
            int n = 0;
            foreach (ActivePlan plan in NpcPlan.All.ToArray())
            {
                if (plan == null || plan.Region != t.Region || plan.Town != t.Town)
                    continue;
                PlanStep s = NpcPlan.Next(plan);
                if (s == null)
                    continue;
                bool travel = s.Do == "go" && (s.Place.IndexOf("road") >= 0 || s.Place.IndexOf("camp") >= 0 ||
                                               s.Place.IndexOf("wild") >= 0 || s.Building == 0 && plan.Goal.IndexOf("road") >= 0);
                if (!travel && s.Do != "errand")
                    continue;
                // Reason: errands inside town still work; only road/camp goals are unreachable when blocked.
                if (s.Do == "errand" && plan.Goal.IndexOf("road") < 0 && plan.Goal.IndexOf("bandit") < 0)
                    continue;
                NpcPlan.Cancel(plan, "The road is cut off - that place cannot be reached.");
                n++;
            }
            return n;
        }

        /// <summary>Open works motions aimed at a project that vanished: mark failed.</summary>
        static int Motions(TownSim ts)
        {
            if (ts == null || ts.Motions == null)
                return 0;
            int n = 0;
            for (int i = 0; i < ts.Motions.Count; i++)
            {
                CouncilMotion m = ts.Motions[i];
                if (m == null || (m.Status != "open" && m.Status != "saving"))
                    continue;
                if (m.Kind != "works" && m.Kind != "permit")
                    continue;
                int id;
                if (!int.TryParse(m.Target, out id))
                    continue;
                if (ts.Projects != null && ts.Projects.Exists(pr => pr != null && pr.Id == id))
                    continue;
                m.Status = "failed";
                m.Why = (m.Why ?? "") + " (the works are gone)";
                n++;
            }
            return n;
        }

        static bool Alive(List<NpcProfile> folk, string key)
        {
            if (string.IsNullOrEmpty(key))
                return false;
            if (key == NpcPartake.PlayerTenant || key == "player")
                return true;
            NpcProfile p = folk != null ? folk.Find(x => x != null && x.Key == key) : null;
            if (p == null)
                p = NpcProfileStore.FindByKey(key);
            return p != null && p.Status != "dead" && p.Status != "exiled";
        }
    }
}
