// NPC Minds - property, loans and building works. Someone ambitious and established saves, borrows the rest from the
// town purse (with interest, a weekly payment and real consequences when they miss three), asks the council for a
// permit, and the town's builders and labourers really work on it day by day, paid from its funds, getting better
// with every job. A finished shop has an owner, stock and a trade; a finished house is where its owner lives.
// Daggerfall towns cannot grow new buildings safely, so works are a simulated record (named, with progress), never
// a fake building on the map. Also: an empty market draws bandits to the road, which stops the wagons until someone
// deals with them - a real need that becomes a quest, and clearing it reopens the road.
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcProperty
    {
        const int HouseCost = 200, ShopCost = 300, WorkPay = 6, Materials = 3, ApplyChance = 4, MaxMissed = 3;

        public static void Day(TownState t, TownSim ts, List<NpcProfile> folk, int day, System.Random rng)
        {
            Loans(t, ts, day);
            Building(t, ts, day);
            Ambitions(t, ts, folk, day, rng);
            NpcRoadBlock.RoadCleared(t, ts, day);
        }

        // Reason: call sites keep NpcProperty.*; road logic lives in NpcRoadBlock (500-line split).
        public static bool RoadBlocked(TownSim ts) { return NpcRoadBlock.RoadBlocked(ts); }
        public static string BlockText(TownSim ts) { return NpcRoadBlock.BlockText(ts); }
        public static void MaybeBlockRoad(TownState t, TownSim ts, List<NpcProfile> folk, System.Random rng)
        { NpcRoadBlock.MaybeBlockRoad(t, ts, folk, rng); }
        public static void RoadCleared(TownState t, TownSim ts, int day)
        { NpcRoadBlock.RoadCleared(t, ts, day); }
        public static void OnNeedEnded(NpcProfile p, bool success) { NpcRoadBlock.OnNeedEnded(p, success); }

        /// <summary>Weekly payments; three missed and what the loan paid for is taken back.</summary>
        static void Loans(TownState t, TownSim ts, int day)
        {
            foreach (Loan loan in ts.Loans)
            {
                if (loan.Closed || day < loan.NextDueDay)
                    continue;
                loan.NextDueDay = day + 7;
                NpcProfile b = NpcProfileStore.FindByKey(loan.BorrowerKey);
                if (b == null || b.Status == "dead")
                {
                    loan.Closed = true;
                    continue;
                }
                int pay = Mathf.Min(loan.PerWeek, loan.Owed);
                if (b.Gold >= pay)
                {
                    b.Gold -= pay;
                    ts.Purse += pay;
                    loan.Owed -= pay;
                    loan.Missed = 0;
                    if (loan.Owed <= 0)
                    {
                        loan.Closed = true;
                        NpcProfileStore.AddMemory(b, "I paid off what I borrowed for " + loan.For + ".");
                        NpcFeelings.Feel(b, 15, 0, -5, 0, 0, "my debt is paid");
                    }
                    continue;
                }
                loan.Missed++;
                NpcFeelings.Feel(b, 0, 0, 10, 8, 0, "I cannot pay what I owe the town");
                NpcProfileStore.AddMemory(b, "I missed a payment on my loan for " + loan.For + " (" + loan.Owed + " gold still owed).");
                if (loan.Missed < MaxMissed)
                    continue;
                loan.Closed = true;
                Project pr = ts.Projects.Find(x => x.OwnerKey == b.Key && x.Status != "refused");
                if (pr != null && pr.Kind == "shop" && b.HasShop && b.ShopName == pr.Name)
                {
                    b.HasShop = false;
                    b.ShopName = "";
                }
                if (pr != null)
                {
                    ts.Purse += pr.Funds;
                    pr.Funds = 0;
                    pr.Status = "seized";
                }
                string text = "The town took back " + (pr != null ? pr.Name : "what " + b.Name + " owed for") + " - " + b.Name + " could not pay the loan.";
                NpcWorldStore.AddEvent(t, text);
                NpcSimStore.Remember(ts, "law", text);
                NpcTraits.Shape(b, "caution", 5, "never borrow more than I can pay back");
            }
        }

        /// <summary>Works in progress: done once the builders have put in enough days; stalled when the money runs out.</summary>
        static void Building(TownState t, TownSim ts, int day)
        {
            foreach (Project pr in ts.Projects)
            {
                if (pr.Status != "building")
                    continue;
                // Reason: seat/dirt-path leftovers left Cost=0 with Funds>0 (Gothway road #1086); keep books coherent.
                if (NpcPublicWorks.IsTown(pr) && pr.Cost <= 0 && pr.Funds > 0)
                    pr.Cost = Mathf.Max(pr.Funds, 40);
                // Reason: Midtown Peristyr stuck at 90% - Funds=0 grace `continue` used to skip invite forever while
                // the sole Visiting worker stayed listed and Wanted stayed "guard|the watch is thin".
                if (pr.Workers != null && pr.Workers.Count > 0)
                {
                    for (int wi = pr.Workers.Count - 1; wi >= 0; wi--)
                    {
                        NpcProfile hand = NpcProfileStore.FindByKey(pr.Workers[wi]);
                        if (hand == null || !SocietySim.CanAct(hand))
                            pr.Workers.RemoveAt(wi);
                    }
                }
                bool hasBuilder = false;
                foreach (NpcProfile f in NpcProfileStore.AllInTown(t.Region, t.Town))
                    if (SocietySim.CanAct(f) && (f.Occupation == "carpenter" || f.Occupation == "labourer" ||
                        f.Occupation == "builder" || f.Occupation == "miner"))
                    { hasBuilder = true; break; }
                // Reason: empty crew must re-hire in a day even if AdvanceRepairs already raised Progress.
                int wait = 0;
                if (hasBuilder && pr.Workers != null && pr.Workers.Count > 0)
                    wait = 4;
                else if (hasBuilder)
                    wait = 1;
                string need = "work on " + pr.Name + " for " + pr.OwnerName;
                bool awaiting = pr.Invited && pr.Workers.Count == 0 && pr.Progress < 100 &&
                                (string.IsNullOrEmpty(ts.Wanted) || !ts.Wanted.Contains(need));
                // Reason: AdvanceRepairs stamps LastWorkDay with no crew - that made invite wait never elapse.
                int anchor = pr.StartDay;
                if (pr.Workers != null && pr.Workers.Count > 0)
                    anchor = Mathf.Max(pr.StartDay, pr.LastWorkDay);
                int idleHands = day - anchor;
                bool needHands = pr.Progress >= 50 && pr.Progress < 100 && pr.Workers.Count == 0 && idleHands >= 1 &&
                                 (string.IsNullOrEmpty(ts.Wanted) || !ts.Wanted.Contains(need));
                if (pr.Progress < 100 && ((!pr.Invited && day - anchor >= wait) || awaiting || needHands))
                {
                    pr.Invited = true;
                    NpcMigration.Invite(t, ts, "builder", need);
                }
                if (pr.Funds <= 0 && pr.Progress < 100)
                {
                    // Reason: lean restart spent on materials then stalled next dawn before builders could return.
                    int idle = day - Mathf.Max(pr.LastWorkDay, pr.StartDay);
                    if (pr.Progress >= 50 && pr.Invited && idle <= 14)
                        continue;
                    pr.Status = "stalled";
                    NpcWorldStore.AddEvent(t, "Work on " + pr.Name + " stopped - the money ran out.");
                    continue;
                }
                // Reason: CapFolk / injury skipped assigned hands; Gothway roads sat Progress=0 LastWorkDay=-1 with Funds.
                // Reason: Invited roads with an empty crew (Cost=0 seat leftovers) also never moved without a free builder.
                // Reason: F-start-work - Blackfort cistern #1182 StartDay==LastDay=498; day>StartDay blocked Work forever
                // while StuckBuilding replayed the same dawn (Progress stayed 0, Invited stayed false).
                // Reason: F-road-hands - CapFolk often processed one labourer; Gothway roads stayed at prog 8/10 with
                // 49 builders in town. Town works take several distinct hands the same dawn.
                if (pr.Progress < 100 && pr.Funds > WorkPay && day >= pr.StartDay)
                {
                    // Reason: F-private-push - private houses sat at one hand/day while CapFolk skipped labourers.
                    int want = NpcPublicWorks.IsTown(pr) ? 4 : 2;
                    int added = 0;
                    // Reason: Workers listed before today may work again; keys already on the crew today are skipped.
                    var done = new HashSet<string>();
                    if (pr.LastWorkDay == day && pr.Workers != null)
                        foreach (string k in pr.Workers)
                            done.Add(k);
                    if (pr.Workers != null)
                        for (int wi = 0; wi < pr.Workers.Count && added < want; wi++)
                        {
                            string wk = pr.Workers[wi];
                            if (done.Contains(wk))
                                continue;
                            NpcProfile hand = NpcProfileStore.FindByKey(wk);
                            if (hand == null || !SocietySim.CanAct(hand))
                                continue;
                            int paid;
                            if (!Work(hand, NpcSimStore.Life(hand), ts, pr, out paid))
                                continue;
                            done.Add(wk);
                            added++;
                        }
                    foreach (NpcProfile f in NpcProfileStore.AllInTown(t.Region, t.Town))
                    {
                        if (added >= want || f == null || !SocietySim.CanAct(f) || done.Contains(f.Key))
                            continue;
                        string job = f.Occupation ?? "";
                        if (job != "builder" && job != "carpenter" && job != "labourer" && job != "miner")
                            continue;
                        int paid;
                        if (!Work(f, NpcSimStore.Life(f), ts, pr, out paid))
                            continue;
                        done.Add(f.Key);
                        added++;
                    }
                    // Reason: F-itinerant - Arkmoth shop sat at prog 96 with Funds and one inactive builder key.
                    // Pay from Funds for unnamed hired hands so a funded roof can finish.
                    if (added == 0 && pr.Funds >= WorkPay)
                    {
                        int steps = NpcPublicWorks.IsTown(pr) ? 2 : 1;
                        for (int s = 0; s < steps && pr.Progress < 100 && pr.Funds >= WorkPay; s++)
                        {
                            pr.Progress = Mathf.Min(100, pr.Progress + 8);
                            pr.Funds -= WorkPay;
                            pr.LastWorkDay = day;
                            added++;
                        }
                    }
                }
                // Reason: materials only after a work day - draining Funds every dawn starved wages before Progress moved.
                if (pr.Funds > 0 && pr.LastWorkDay == day)
                {
                    int bought = Mathf.Min(pr.Funds, Materials);
                    pr.Funds -= bought;
                    ts.Purse += bought;
                }
                if (pr.Progress < 100)
                    continue;
                CloseBuild(t, ts, pr, day);
            }
        }

        /// <summary>F-hire-finish: mark done and apply Finished/RewardHands (Building and HireStuck share this).</summary>
        public static void CloseBuild(TownState t, TownSim ts, Project pr, int day)
        {
            if (pr == null || ts == null)
                return;
            pr.Progress = 100;
            pr.Status = "done";
            pr.DoneDay = day;
            RewardHands(pr);
            if (NpcPublicWorks.IsTown(pr))
            {
                if (t != null)
                    NpcPublicWorks.Finished(t, ts, pr);
                return;
            }
            NpcProfile owner = NpcProfileStore.FindByKey(pr.OwnerKey);
            if (owner != null)
            {
                owner.Gold += pr.Funds;
                pr.Funds = 0;
                if (pr.Kind == "shop")
                {
                    owner.HasShop = true;
                    owner.ShopName = pr.Name;
                    NpcBusiness.Opened(owner);
                    SocietySim.Restock(owner);
                }
                else
                    MoveIn(pr, ts);
                NpcProfileStore.AddMemory(owner, pr.Name + " is finished at last - " +
                    (pr.Kind == "shop" ? "my own shop." : "my own house."));
                NpcFeelings.Feel(owner, 30, 0, 0, -10, 0, "what I built is finished");
                NpcTraits.Shape(owner, "ambition", 3, "hard work and saving pay off");
            }
            if (t == null)
                return;
            string text = pr.Name + " was finished" +
                (pr.Workers != null && pr.Workers.Count > 0 ? ", built by " + Names(pr.Workers) : "") + ".";
            NpcWorldStore.AddEvent(t, text);
            NpcWorldStore.AddNews(t.Region, t.Town, text);
            NpcSimStore.Remember(ts, "built", text);
        }

        /// <summary>Hands who really built something keep XP, a feeling and a lesson when it is done.</summary>
        static void RewardHands(Project pr)
        {
            if (pr == null || pr.Workers == null)
                return;
            foreach (string key in pr.Workers)
            {
                NpcProfile hand = NpcProfileStore.FindByKey(key);
                if (hand == null || !SocietySim.CanAct(hand))
                    continue;
                LifeState life = NpcSimStore.Life(hand);
                life.Xp = Mathf.Min(200, life.Xp + 8);
                NpcSkillMentor.Built(hand, pr.Name);
                NpcProfileStore.AddMemory(hand, "I helped finish " + pr.Name + " for " + pr.OwnerName + ".");
                NpcFeelings.Feel(hand, 10, 0, 0, -5, 0, "the works I laboured on are finished");
                NpcTraits.Shape(hand, "ambition", 1, "finishing a build is worth the hard days");
            }
        }

        /// <summary>
        /// A finished house gets its people: the owner, and the spouse and children who shared their old home, now live
        /// there (they are found inside it and walk home to it). The house's building key is only known once the site has
        /// been shown, so this runs again then. Reason: a finished house must support actual residents, not only a name.
        /// </summary>
        public static void MoveIn(Project pr, TownSim ts)
        {
            NpcProfile owner = NpcProfileStore.FindByKey(pr.OwnerKey);
            if (owner == null || !IsHome(pr) || pr.Status != "done")
                return;
            owner.HomeName = pr.Name;
            if (pr.TemplateKey == 0 || owner.HomeKey == pr.TemplateKey)
                return;
            int old = owner.HomeKey;
            var moved = new List<string>();
            foreach (NpcProfile p in NpcProfileStore.AllInTown(ts.Region, ts.Town))
            {
                // Reason: OT-A1/A2 - only real kin (parent/child/sibling/spouse) or prior co-residents move in — never invent family.
                bool household = p.Key == owner.Key ||
                                 (old != 0 && p.HomeKey == old && (NpcFamily.IsKin(p, owner) || p.Occupation == "child"));
                if (!household || p.Status == "dead")
                    continue;
                p.HomeKey = pr.TemplateKey;
                p.HomeName = pr.Name;
                moved.Add(p.Name);
                if (p.Key != owner.Key)
                    NpcProfileStore.AddMemory(p, "We moved into " + pr.Name + ", the house " + owner.Name + " built.");
            }
            // Reason: Save() of ~4MB profiles inside sites Tick was sites≈4s; dirty + SlowTick throttle.
            NpcProfileStore.MarkDirty();
            // Reason: OT-B1 - occupancy change updates the settlement registry.
            NpcCityRegistry.Refresh(ts, null, NpcWorldStore.Today());
            // Reason: door click + map must show this house's name, not the borrowed block's NameSeed.
            try
            {
                if (pr.TemplateKey != 0 && !string.IsNullOrEmpty(pr.Name))
                    NpcSiteDoors.Mark(pr);
            }
            catch { }
            // #region agent log
            NpcHandover.Dbg("H115", "moved in", "{\"house\":" + NpcHandover.Q(pr.Name) + ",\"key\":" + pr.TemplateKey + ",\"people\":" + NpcHandover.Q(string.Join(", ", moved.ToArray())) + "}");
            // #endregion
        }

        /// <summary>Where someone lives if it is a house the town built: walkers go to its door, not the borrowed one.</summary>
        public static Project BuiltHome(NpcProfile p)
        {
            if (p == null || p.HomeKey == 0)
                return null;
            // Reason: walkers used a second rule (the house name had to match exactly, and the owner did not count).
            // The door they live at is the one HomeDoor already chose. A house still going up is not a home.
            Project site = NpcSiteDoors.BuiltOn(p, p.HomeKey, true);
            return site != null && site.Status == "done" ? site : null;
        }

        static bool IsHome(Project pr)
        {
            return pr.Kind == "house" || pr.Kind == NpcPublicWorks.TownHouse;
        }

        /// <summary>A builder's day on the works that need hands; false when nothing in town is being built.</summary>
        public static bool Work(NpcProfile p, LifeState l, TownSim ts, out int paid)
        {
            return Work(p, l, ts, null, out paid);
        }

        /// <summary>Prefer a specific building (catch-up for that project) so free hands are not stolen by another Funds&gt;0 site.</summary>
        public static bool Work(NpcProfile p, LifeState l, TownSim ts, Project prefer, out int paid)
        {
            paid = 0;
            // Reason: someone hired or sent for to build one thing keeps at it before taking other works.
            // Reason: half-built roofs keep hands even when the purse is empty (town tops up later).
            Project pr = prefer;
            // Reason: F-build-site — near-done / already-on-site ranks ahead of first Funds>0 Find.
            if (pr == null || pr.Status != "building" || (pr.Funds <= 0 && pr.Progress < 50))
                pr = NpcBuildSitePick.Among(ts, p);
            if (pr == null)
                return false;
            pr.Progress = Mathf.Min(100, pr.Progress + 5 + Mathf.Min(10, l.Xp / 6) + NpcSkills.Edge(p, l, "build", 3));
            pr.LastWorkDay = NpcWorldStore.Today();
            paid = Mathf.Min(pr.Funds, WorkPay);
            pr.Funds -= paid;
            if (!pr.Workers.Contains(p.Key))
            {
                pr.Workers.Add(p.Key);
                NpcProfileStore.AddMemory(p, "I am working on " + pr.Name + " for " + pr.OwnerName + ".");
            }
            NpcEconomy.Doing(l, "building " + pr.Name, "hired by " + pr.OwnerName);
            return true;
        }

        /// <summary>Someone ambitious and settled decides to build: savings, a loan if the town trusts them, then a permit.</summary>
        static void Ambitions(TownState t, TownSim ts, List<NpcProfile> folk, int day, System.Random rng)
        {
            bool roll = rng.Next(100) < ApplyChance;
            // #region agent log
            roll |= NpcTestWarp.Ambition;
            // #endregion
            if (ts.Projects.Exists(x => x.Status == "permit" || x.Status == "building") || !roll)
                return;
            // Reason: F-build-ambition — Ambition*2+Xp ranks who asks first; list order burned the one permit.
            List<NpcProfile> ranked = NpcBuildAmbitionPick.Rank(folk, ts);
            for (int ri = 0; ri < ranked.Count; ri++)
            {
                NpcProfile p = ranked[ri];
                // Reason: F-refused-retry - a refused ask blocked Ambitions forever (Lysanna's new house #6).
                LifeState l = NpcSimStore.Life(p);
                bool shop = !p.HasShop && Trade(p.Occupation);
                int cost = shop ? ShopCost : HouseCost;
                int own = Mathf.Clamp(p.Gold - 20, 0, cost);
                int need = cost - own;
                bool trusted = !ts.Loans.Exists(x => x.BorrowerKey == p.Key && x.Missed > 0) && l.Honesty >= 30;
                if (need > 0 && (!trusted || ts.Purse < need + 100 || l.Caution >= 70))
                {
                    NpcSimStore.Lesson(l, "the town would not lend me enough to build");
                    continue;
                }
                p.Gold -= own;
                if (need > 0)
                {
                    ts.Purse -= need;
                    int owed = need * 110 / 100;
                    ts.Loans.Add(new Loan { BorrowerKey = p.Key, BorrowerName = p.Name, For = shop ? "a shop" : "a house", Principal = need, Owed = owed,
                                            PerWeek = Mathf.Max(5, owed / 10), NextDueDay = day + 7 });
                }
                // Reason: T8.07 - do not open another build when the town is already at its project cap.
                if (!NpcLimits.CanBuild(ts))
                    continue;
                var pr = new Project
                {
                    Id = NpcSimStore.NextId(), Kind = shop ? "shop" : "house", OwnerKey = p.Key, OwnerName = p.Name,
                    Name = p.Name.Split(' ')[0] + "'s " + (shop ? ShopWord(p.Occupation) : "new house"), Funds = cost, Cost = cost, StartDay = day,
                };
                ts.Projects.Add(pr);
                if (shop)
                {
                    p.HasShop = true;
                    p.ShopName = pr.Name;
                }
                NpcProfileStore.AddMemory(p, "I put " + own + " gold of my own" + (need > 0 ? " and borrowed " + need + " from the town" : "") +
                                             " into building " + pr.Name + ". The council must allow it.");
                NpcCouncil.AskPermit(ts, pr, p);
                NpcWorldStore.AddEvent(t, p.Name + " wants to build " + pr.Name + " and has asked the council for leave.");
                return;
            }
        }

        static bool Trade(string job)
        {
            return job == "smith" || job == "tailor" || job == "alchemist" || job == "herbalist" || job == "merchant" || job == "cook" ||
                   job == "jeweller" || job == "weaver" || job == "fisher" || job == "farmer" || job == "hunter";
        }

        static string ShopWord(string job)
        {
            switch (job)
            {
                case "smith": return "smithy";
                case "alchemist": case "herbalist": return "apothecary";
                case "cook": return "cookshop";
                case "fisher": return "fish stall";
                case "farmer": return "farm stall";
                case "tailor": case "weaver": return "cloth shop";
                default: return "shop";
            }
        }

        /// <summary>The council allowed it: the works start. Refused: the savings and the loan go back.</summary>
        public static void Permit(TownState t, TownSim ts, Project pr, bool allowed)
        {
            NpcProfile owner = NpcProfileStore.FindByKey(pr.OwnerKey);
            if (allowed)
            {
                pr.Status = "building";
                // Reason: works begin when leave is given, not on the day the owner asked - nothing is built before the vote.
                pr.StartDay = NpcWorldStore.Today();
                // Reason: keep-improve-63 - SiteX stayed 0 until the player visited; provisional plot now.
                NpcSitePlots.EnsureOffline(pr, t.Region, t.Town, ts);
                if (owner != null)
                    NpcFeelings.Feel(owner, 15, 0, 0, 0, 0, "the council let me build");
                NpcWorldStore.AddEvent(t, "Work began on " + pr.Name + ".");
                return;
            }
            pr.Status = "refused";
            Loan loan = ts.Loans.Find(x => x.BorrowerKey == pr.OwnerKey && !x.Closed);
            int back = pr.Funds;
            if (loan != null)
            {
                int toPurse = Mathf.Min(back, loan.Principal);
                ts.Purse += toPurse;
                back -= toPurse;
                loan.Closed = true;
            }
            if (owner != null)
            {
                owner.Gold += back;
                NpcFeelings.Feel(owner, 0, 20, 0, 10, 0, "the council would not let me build");
                NpcTraits.Shape(owner, "loyalty", -3, "the council does not favour people like me");
            }
            pr.Funds = 0;
        }

        static string Names(List<string> keys)
        {
            var names = new List<string>();
            foreach (string k in keys)
            {
                NpcProfile p = NpcProfileStore.FindByKey(k);
                if (p != null && names.Count < 4)
                    names.Add(p.Name);
            }
            return string.Join(", ", names.ToArray());
        }
    }
}
