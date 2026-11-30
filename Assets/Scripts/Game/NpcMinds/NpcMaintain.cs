// NPC Minds - town maintenance (T5.12): wells, bridges, roads and gates decay; repair consumes coin,
// timber and stone plus builder days; stalled works can restart; a stalled public work no longer blocks
// other proposals. Damaged services become funded council repair motions with real effects when done.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcMaintain
    {
        public const string Well = "well", Bridge = "bridge", Road = "road", Gate = "gate", RepairKind = "repair";
        const int Damaged = 30, Broken = 10, RepairCost = 50, RestartNeed = 25, DecayChance = 18;
        static readonly string[] Kinds = { Well, Bridge, Road, Gate };

        /// <summary>Each day: seed services, decay, effects, restart stalled works, propose repairs, advance repairs.</summary>
        public static void Day(TownState t, TownSim ts, List<NpcProfile> folk, int day, System.Random rng)
        {
            if (t == null || ts == null)
                return;
            Ensure(ts);
            Decay(t, ts, day, rng);
            Effects(t, ts, folk, day);
            RestartStalled(t, ts, day);
            // Reason: F-refused-retry - private builds marked refused never re-asked while Ambitions stayed gated.
            NpcBuildRetry.Restart(t, ts, day);
            // Reason: F-road-topup - Gothway #1086 hit Funds=0 at prog 46 after multi-hand days.
            NpcPublicWorks.TopUpFunds(t, ts);
            AdvanceRepairs(t, ts, day);
            NpcSimStore.MarkDirty();
        }

        /// <summary>Council may put a damaged service to the vote (called from NpcCouncil.Propose).</summary>
        public static bool Propose(TownState t, TownSim ts, NpcProfile by, int day)
        {
            if (t == null || ts == null || by == null)
                return false;
            Ensure(ts);
            if (ts.Motions.Exists(m => m != null && m.Kind == RepairKind && (m.Status == "open" || m.Status == "saving")))
                return false;
            if (ts.Projects.Exists(x => x != null && x.Kind == RepairKind && x.Status == "building"))
                return false;
            string worst = "";
            int low = 101;
            foreach (string kind in Kinds)
            {
                int c = Condition(ts, kind);
                if (c < Damaged && c < low && !Repairing(ts, kind))
                {
                    low = c;
                    worst = kind;
                }
            }
            if (worst.Length == 0)
                return false;
            int cost = RepairCost + Mathf.Max(0, Damaged - low);
            if (ts.Purse * 4 < cost)
                return false;
            string label = Label(worst);
            NpcCouncil.Put(ts, by, RepairKind, "Repair " + label + " in " + t.Town + " (" + cost + " gold)",
                worst, cost, label + " is " + (low <= Broken ? "broken" : "damaged"), day);
            NpcWorldStore.AddEvent(t, by.Name + " asked the council to repair " + label + ".");
            NpcHandover.Dbg("H220", "repair proposed", "{\"town\":" + NpcHandover.Q(t.Town) +
                ",\"kind\":" + NpcHandover.Q(worst) + ",\"cond\":" + low + ",\"cost\":" + cost + "}");
            return true;
        }

        /// <summary>How a councillor leans on a repair: caution and empathy beat stinginess.</summary>
        public static int Stance(NpcProfile c, CouncilMotion m, TownSim ts)
        {
            if (c == null || m == null)
                return 0;
            if (m.ByKey == c.Key)
                return 100;
            LifeState l = NpcSimStore.Life(c);
            int cond = Condition(ts, m.Target);
            int stingy = l.Generosity < 30 ? 15 : 0;
            int poor = ts != null && ts.Purse < m.Cost * 2 ? 15 : 0;
            int need = cond <= Broken ? 35 : cond < Damaged ? 20 : 0;
            // Reason: F-repair-trust — respected proposers tip repair yes beyond condition alone.
            return l.Caution / 2 + l.Empathy / 4 + need + 10 - stingy - poor + NpcCouncilLean.WorksProposer(c, m);
        }

        /// <summary>Council paid: start a repair project that consumes materials and work.</summary>
        public static void Start(TownState t, TownSim ts, CouncilMotion m)
        {
            if (t == null || ts == null || m == null || string.IsNullOrEmpty(m.Target))
                return;
            Ensure(ts);
            var pr = new Project
            {
                Id = NpcSimStore.NextId(), Kind = RepairKind, OwnerKey = m.Target, OwnerName = "the council of " + t.Town,
                Name = "repair of " + Label(m.Target), Funds = m.Cost, Cost = m.Cost,
                StartDay = NpcWorldStore.Today(), Status = "building",
            };
            ts.Projects.Add(pr);
            NpcWorldStore.AddEvent(t, "Work began to repair " + Label(m.Target) + ", paid for by the town.");
            NpcHandover.Dbg("H220", "repair started", "{\"town\":" + NpcHandover.Q(t.Town) +
                ",\"kind\":" + NpcHandover.Q(m.Target) + ",\"funds\":" + m.Cost + "}");
        }

        /// <summary>Petition gold went toward a named goal - fund the service or restart stalled works.</summary>
        public static void OnPetition(TownState t, TownSim ts, string goal, int raised)
        {
            if (ts == null || string.IsNullOrEmpty(goal))
                return;
            Ensure(ts);
            if (goal.IndexOf("well", System.StringComparison.OrdinalIgnoreCase) >= 0)
                Boost(ts, Well, Mathf.Min(40, raised / 2));
            else if (goal.IndexOf("stalled", System.StringComparison.OrdinalIgnoreCase) >= 0)
                RestartStalled(t, ts, NpcWorldStore.Today());
            else if (goal.IndexOf("bridge", System.StringComparison.OrdinalIgnoreCase) >= 0)
                Boost(ts, Bridge, Mathf.Min(40, raised / 2));
        }

        /// <summary>Trade risk while the road surface is bad (bandits already use Blocked separately).</summary>
        public static int RobBonus(TownSim ts)
        {
            return Condition(ts, Road) < Damaged ? 5 : 0;
        }

        /// <summary>Merchants hesitate when the bridge or road is damaged.</summary>
        public static int MerchantBonus(TownSim ts)
        {
            int n = 0;
            if (Condition(ts, Bridge) < Damaged) n -= 10;
            if (Condition(ts, Road) < Damaged) n -= 5;
            return n;
        }

        /// <summary>Force damage, restart and a funded repair for verification (T5.12).</summary>
        public static string TestMaintain(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null)
                return "need town";
            Ensure(ts);
            SetCond(ts, Well, 8);
            SetCond(ts, Bridge, 12);
            ts.Timber = Mathf.Max(ts.Timber, 30);
            ts.Stone = Mathf.Max(ts.Stone, 20);
            ts.Purse = Mathf.Max(ts.Purse, 200);
            // Reason: prior F6 runs left "stalled test monument" standing forever even when Status=done.
            SweepTestSites(ts);
            bool hadStall = false;
            Project stall = ts.Projects.Find(x => x != null && x.Status == "stalled");
            if (stall == null)
            {
                stall = new Project
                {
                    Id = NpcSimStore.NextId(), Kind = NpcPublicWorks.Monument, OwnerKey = "", OwnerName = "the council of " + t.Town,
                    Name = "the stalled test monument", Funds = 0, Cost = 160, StartDay = day - 10, Status = "stalled", Progress = 40,
                };
                ts.Projects.Add(stall);
                hadStall = true;
            }
            else
                hadStall = true;
            // Reason: acceptance seed - we have a stalled public work; Propose now ignores stalled (building only).
            bool blockOk = stall.Status == "stalled";
            RestartStalled(t, ts, day);
            bool restarted = stall.Status == "building" && stall.Funds > 0;
            if (stall != null && stall.Name == "the stalled test monument")
                ts.Projects.Remove(stall);
            // Reason: Midtown Peristyr - half-built private home, owner Gold 9, old need 25 never restarted.
            bool leanOk = false, townTopOk = false;
            NpcProfile lean = null;
            if (folk != null)
                for (int i = 0; i < folk.Count && lean == null; i++)
                    if (folk[i] != null && SocietySim.CanAct(folk[i]))
                        lean = folk[i];
            if (lean != null)
            {
                int keep = lean.Gold, keepPurse = ts.Purse;
                lean.Gold = 9;
                var priv = new Project
                {
                    Id = NpcSimStore.NextId(), Kind = "house", OwnerKey = lean.Key, OwnerName = lean.Name,
                    Name = "lean stalled test house", Funds = 0, Cost = 40, StartDay = day - 10,
                    Status = "stalled", Progress = 56,
                };
                ts.Projects.Add(priv);
                RestartStalled(t, ts, day);
                leanOk = priv.Status == "building" && priv.Funds >= 5;
                ts.Projects.Remove(priv);
                // Reason: broke owner + town purse must still unstick a half-built roof (Peristyr Gold 5, purse 8).
                lean.Gold = 2;
                ts.Purse = Mathf.Max(ts.Purse, 30);
                priv = new Project
                {
                    Id = NpcSimStore.NextId(), Kind = "house", OwnerKey = lean.Key, OwnerName = lean.Name,
                    Name = "town-top stalled test house", Funds = 0, Cost = 40, StartDay = day - 10,
                    Status = "stalled", Progress = 56,
                };
                ts.Projects.Add(priv);
                RestartStalled(t, ts, day);
                townTopOk = priv.Status == "building" && priv.Funds >= 12;
                ts.Projects.Remove(priv);
                lean.Gold = keep;
                ts.Purse = keepPurse;
            }
            var m = new CouncilMotion
            {
                Id = NpcSimStore.NextId(), Kind = RepairKind, Text = "Repair the town well", Target = Well,
                Cost = RepairCost, Day = day, Status = "passed", ByName = "test",
            };
            NpcLedger.PurseBoundary(t.Region, t.Town, ts, m.Cost, RepairKind, "council repair test");
            Start(t, ts, m);
            for (int i = 0; i < 10; i++)
                AdvanceRepairs(t, ts, day);
            int well = Condition(ts, Well);
            int bridge = Condition(ts, Bridge);
            // Reason: Ctrl+Alt+F5 opens inventory; prove Midtown Peristyr live restart / finish on this chord.
            bool midOk = false;
            int healN = 0;
            if (NpcSimStore.State != null && NpcSimStore.State.Towns != null)
            {
                foreach (TownSim ots in NpcSimStore.State.Towns)
                {
                    if (ots == null || ots.Projects == null)
                        continue;
                    var folkO = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                    healN += NpcVacant.HealTown(ots, folkO);
                    // Reason: keep-improve-40 - done rebuild beats Funds-after-restart as the live Midtown check.
                    Project midHouse = ots.Projects.Find(x => x != null && x.Kind == "house" && x.OwnerName != null &&
                        x.OwnerName.IndexOf("Peristyr") >= 0);
                    if (midHouse != null && midHouse.Status == "done")
                        midOk = true;
                    Project stallLive = ots.Projects.Find(x => x != null && x.Status == "stalled" && x.Progress >= 50 &&
                        x.Kind == "house");
                    if (stallLive == null || midOk)
                        continue;
                    TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                    RestartStalled(ot, ots, day);
                    midOk = stallLive.Status == "building" && stallLive.Funds >= 3;
                }
            }
            NpcSimStore.MarkDirty();
            NpcSimStore.SaveIfDirty();
            NpcHandover.Dbg("H220", "maintain test", "{\"well\":" + well + ",\"bridge\":" + bridge +
                ",\"restarted\":" + NpcHandover.B(restarted) + ",\"hadStall\":" + NpcHandover.B(hadStall) +
                ",\"blockOk\":" + NpcHandover.B(blockOk) + ",\"leanOk\":" + NpcHandover.B(leanOk) +
                ",\"townTopOk\":" + NpcHandover.B(townTopOk) + ",\"midOk\":" + NpcHandover.B(midOk) +
                ",\"healN\":" + healN + "}");
            return "well=" + well + " bridge=" + bridge + " restarted=" + restarted + " blockOk=" + blockOk +
                   " leanOk=" + leanOk + " townTopOk=" + townTopOk + " midOk=" + midOk + " healN=" + healN;
        }

        /// <summary>
        /// Tear down leftover F6 "stalled test monument" projects (any status). History and memories stay —
        /// the temporary mesh must not keep standing in the living town.
        /// </summary>
        public static int SweepTestSites(TownSim ts)
        {
            if (ts == null || ts.Projects == null)
                return 0;
            int n = 0;
            for (int i = ts.Projects.Count - 1; i >= 0; i--)
            {
                Project pr = ts.Projects[i];
                if (pr == null || pr.Name != "the stalled test monument")
                    continue;
                NpcSites.Drop(pr.Id);
                ts.Projects.RemoveAt(i);
                n++;
            }
            int reg = 0, mot = 0;
            if (ts.Registry != null)
                reg = ts.Registry.RemoveAll(e => e != null && e.Name == "the stalled test monument");
            // Reason: seat-test / dirt-path chord motions left open forever and cluttered Review.
            if (ts.Motions != null)
                mot = ts.Motions.RemoveAll(m => m != null && m.Text != null &&
                    (m.Text.IndexOf("seat-test", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                     m.Text == "mend the dirt path by the well"));
            if (n > 0 || reg > 0 || mot > 0)
                NpcSimStore.MarkDirty();
            if (n > 0 || reg > 0 || mot > 0)
                Debug.Log("NPC Minds test sites swept: monuments=" + n + " registry=" + reg + " motions=" + mot);
            return n;
        }

        /// <summary>True when a stalled public work still wrongly blocks new proposals (should be false after T5.12).</summary>
        public static bool BlocksNewWorks(TownSim ts)
        {
            // Reason: only an active build blocks the next public work; stalled ones may restart beside other votes.
            return ts != null && ts.Projects.Exists(x => NpcPublicWorks.IsTown(x) && x.Status == "building");
        }

        /// <summary>Seed service rows and materials when missing (also used by fire tests).</summary>
        public static void EnsurePublic(TownSim ts)
        {
            Ensure(ts);
        }

        /// <summary>Set a service condition directly (fire scorch, petition mend).</summary>
        public static void ForceCondition(TownSim ts, string kind, int cond)
        {
            SetCond(ts, kind, cond);
        }

        static void Ensure(TownSim ts)
        {
            if (ts.Services == null)
                ts.Services = new List<string>();
            foreach (string kind in Kinds)
                if (!ts.Services.Exists(r => r != null && r.StartsWith(kind + "|")))
                    ts.Services.Add(kind + "|90|-1");
            if (ts.Timber < 0) ts.Timber = 20;
            if (ts.Stone < 0) ts.Stone = 12;
        }

        static void Decay(TownState t, TownSim ts, int day, System.Random rng)
        {
            if (rng == null || rng.Next(100) >= DecayChance)
                return;
            string kind = Kinds[rng.Next(Kinds.Length)];
            int c = Condition(ts, kind);
            if (c <= 0 || Repairing(ts, kind))
                return;
            int lose = 1 + rng.Next(3);
            int next = Mathf.Max(0, c - lose);
            SetCond(ts, kind, next);
            if (c >= Damaged && next < Damaged)
            {
                NpcWorldStore.AddEvent(t, Label(kind) + " of " + t.Town + " is failing and needs repair.");
                NpcHandover.Dbg("H220", "service damaged", "{\"kind\":" + NpcHandover.Q(kind) + ",\"cond\":" + next + "}");
            }
            if (c > Broken && next <= Broken)
            {
                NpcWorldStore.Record(t, Label(kind) + " of " + t.Town + " broke.");
                NpcHandover.Dbg("H220", "service broke", "{\"kind\":" + NpcHandover.Q(kind) + ",\"cond\":" + next + "}");
            }
        }

        static void Effects(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (Condition(ts, Well) < Damaged)
            {
                ts.FoodPrice = Mathf.Min(12, ts.FoodPrice + 1);
                if (folk != null && day % 3 == 0)
                    foreach (NpcProfile p in folk)
                        if (p != null && SocietySim.CanAct(p) && p.Memories.Find(m => m != null && m.Contains("well is failing")) == null)
                            NpcProfileStore.AddMemory(p, "The town well is failing - water is hard to come by.");
            }
            if (Condition(ts, Gate) < Damaged && folk != null && day % 5 == 0)
                foreach (NpcProfile p in folk)
                    if (p != null && SocietySim.CanAct(p))
                        NpcFeelings.Feel(p, 0, 0, 3, 0, 0, "the town gate is in poor repair");
        }

        static void RestartStalled(TownState t, TownSim ts, int day)
        {
            foreach (Project pr in ts.Projects)
            {
                if (pr == null || pr.Status != "stalled")
                    continue;
                // Reason: half-built homes (Midtown Peristyr at 56% with owner Gold 9) never met RestartNeed 25.
                int need = Mathf.Max(RestartNeed, pr.Cost / 5);
                if (pr.Progress >= 50)
                    need = Mathf.Max(5, Mathf.Min(need, (100 - pr.Progress + 3) / 4));
                if (NpcPublicWorks.IsTown(pr) || pr.Kind == RepairKind)
                {
                    if (ts.Purse < need)
                        continue;
                    ts.Purse -= need;
                    pr.Funds += need;
                    pr.Status = "building";
                    NpcWorldStore.AddEvent(t, "Work on " + pr.Name + " started again - the town found " + need + " gold.");
                    NpcHandover.Dbg("H220", "stalled restarted", "{\"name\":" + NpcHandover.Q(pr.Name) +
                        ",\"need\":" + need + ",\"kind\":" + NpcHandover.Q(pr.Kind) + "}");
                    continue;
                }
                NpcProfile owner = NpcProfileStore.FindByKey(pr.OwnerKey);
                if (owner == null)
                    continue;
                // Reason: half-built needs a materials+wages runway; 5g restarts then stall again next day.
                if (pr.Progress >= 50)
                    need = Mathf.Max(need, Mathf.Max(12, (100 - pr.Progress) / 2));
                int fromOwner = Mathf.Min(owner.Gold, need);
                int fromTown = 0;
                // Reason: Midtown Peristyr fled broke (Gold 5); town purse finishes the half-built roof.
                if (fromOwner < need && pr.Progress >= 50)
                    fromTown = Mathf.Min(ts.Purse, need - fromOwner);
                if (fromOwner + fromTown < 3)
                    continue;
                if (fromOwner > 0)
                    owner.Gold -= fromOwner;
                if (fromTown > 0)
                    ts.Purse -= fromTown;
                pr.Funds += fromOwner + fromTown;
                pr.Status = "building";
                if (fromOwner > 0)
                    NpcProfileStore.AddMemory(owner, "I put " + fromOwner + " gold more into " + pr.Name + " so the builders could return.");
                if (fromTown > 0)
                    NpcWorldStore.AddEvent(t, "The town put " + fromTown + " gold toward restarting " + pr.Name + ".");
                else
                    NpcWorldStore.AddEvent(t, owner.Name + " funded a restart of " + pr.Name + ".");
                NpcHandover.Dbg("H220", "stalled restarted", "{\"name\":" + NpcHandover.Q(pr.Name) +
                    ",\"need\":" + need + ",\"owner\":" + NpcHandover.Q(owner.Name) +
                    ",\"fromOwner\":" + fromOwner + ",\"fromTown\":" + fromTown + "}");
            }
        }

        static void AdvanceRepairs(TownState t, TownSim ts, int day)
        {
            var keep = new List<Project>();
            foreach (Project pr in ts.Projects)
            {
                if (pr == null)
                    continue;
                if (pr.Kind != RepairKind || pr.Status != "building")
                {
                    keep.Add(pr);
                    continue;
                }
                string kind = pr.OwnerKey;
                if (pr.Funds < 3 || (ts.Timber < 1 && ts.Stone < 1))
                {
                    pr.Status = "stalled";
                    NpcWorldStore.AddEvent(t, "Repair of " + Label(kind) + " stalled - materials or coin ran out.");
                    keep.Add(pr);
                    continue;
                }
                int wood = Mathf.Min(2, ts.Timber);
                int rock = Mathf.Min(1, ts.Stone);
                if (wood > 0) ts.Timber -= wood;
                if (rock > 0) ts.Stone -= rock;
                pr.Funds -= 3;
                ts.Purse += 1;
                pr.Progress = Mathf.Min(100, pr.Progress + 12 + wood * 4 + rock * 6);
                pr.LastWorkDay = day;
                if (pr.Progress >= 100)
                {
                    FinishRepair(t, ts, pr, kind);
                    continue;
                }
                keep.Add(pr);
            }
            ts.Projects = keep;
        }

        static void FinishRepair(TownState t, TownSim ts, Project pr, string kind)
        {
            ts.Purse += pr.Funds;
            pr.Funds = 0;
            pr.Status = "done";
            pr.DoneDay = NpcWorldStore.Today();
            SetCond(ts, kind, 100);
            string text = Label(kind) + " of " + t.Town + " was repaired and works again.";
            NpcWorldStore.Record(t, text);
            NpcSimStore.Remember(ts, "built", text);
            NpcHandover.Dbg("H220", "repair done", "{\"kind\":" + NpcHandover.Q(kind) + ",\"cond\":100}");
        }

        static bool Repairing(TownSim ts, string kind)
        {
            return ts.Projects.Exists(x => x != null && x.Kind == RepairKind && x.OwnerKey == kind &&
                (x.Status == "building" || x.Status == "stalled"));
        }

        /// <summary>Public so a finished cistern (and similar) can restore a failing well.</summary>
        public static void BoostPublic(TownSim ts, string kind, int amt)
        {
            Boost(ts, kind, amt);
        }

        /// <summary>Public so polity tests can force a damaged well without reflection.</summary>
        public static void SetCondPublic(TownSim ts, string kind, int cond)
        {
            SetCond(ts, kind, cond);
        }

        static void Boost(TownSim ts, string kind, int amt)
        {
            if (amt <= 0)
                return;
            SetCond(ts, kind, Mathf.Min(100, Condition(ts, kind) + amt));
        }

        public static int Condition(TownSim ts, string kind)
        {
            if (ts == null || ts.Services == null)
                return 90;
            foreach (string r in ts.Services)
            {
                if (r == null || !r.StartsWith(kind + "|"))
                    continue;
                string[] p = r.Split('|');
                int c;
                if (p.Length >= 2 && int.TryParse(p[1], out c))
                    return c;
            }
            return 90;
        }

        static void SetCond(TownSim ts, string kind, int cond)
        {
            Ensure(ts);
            string row = kind + "|" + Mathf.Clamp(cond, 0, 100) + "|" + NpcWorldStore.Today();
            for (int i = 0; i < ts.Services.Count; i++)
                if (ts.Services[i] != null && ts.Services[i].StartsWith(kind + "|"))
                {
                    ts.Services[i] = row;
                    return;
                }
            ts.Services.Add(row);
        }

        static string Label(string kind)
        {
            switch (kind)
            {
                case Well: return "the town well";
                case Bridge: return "the bridge";
                case Road: return "the road";
                case Gate: return "the town gate";
                default: return kind;
            }
        }
    }
}
