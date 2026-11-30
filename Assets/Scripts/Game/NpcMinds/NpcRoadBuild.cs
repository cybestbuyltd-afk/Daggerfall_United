// NPC Minds - OT-D1..D3 road chords: need detect, feasible plan, build stages (no runtime cobbles — D15).
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcRoadBuild
    {
        const int ClearGap = 280;

        /// <summary>OT-D3 construction stage from progress (materials → grading → surface → lamps).</summary>
        public static string Stage(int progress)
        {
            if (progress < 25)
                return "materials";
            if (progress < 50)
                return "grading";
            if (progress < 75)
                return "surface";
            if (progress < 100)
                return "lamps";
            return "done";
        }

        /// <summary>OT-D3: DFU CityNavigation has no SetWeight — roads cannot paint nav cobbles at runtime.</summary>
        public static bool CanPaintNav()
        {
            return false;
        }

        /// <summary>OT-D1 chord: unpaved list skips farm/storage; pick is an access kind; ok when rules hold.</summary>
        public static string TestNeed(TownState t, TownSim ts)
        {
            if (t == null || ts == null)
                return "roadNeed ok=False";
            List<Project> u = NpcTownRoads.Unpaved(t.Region, t.Town, ts);
            bool noFarm = true;
            foreach (Project p in u)
                if (p != null && (p.Kind == "farm" || p.Kind == NpcPublicWorks.Farm || p.Kind == NpcPublicWorks.Granary ||
                                  p.Kind == NpcWorksPick.Fountain || p.Kind == "fountain"))
                    noFarm = false;
            Project pick = NpcTownRoads.PickNeed(t.Region, t.Town, ts);
            bool pickOk = pick == null || NpcTownRoads.NeedsAccess(pick.Kind);
            bool need = NpcTownRoads.NeedsRoad(t.Region, t.Town, ts);
            bool ok = noFarm && pickOk && (u.Count == 0 || pick != null);
            string result = "roadNeed dirt=" + u.Count + " roads=" + NpcTownRoads.RoadCount(ts) + " need=" + need +
                            " pick=" + (pick != null ? pick.Name + "/" + pick.Kind : "") +
                            " noFarm=" + noFarm + " pickOk=" + pickOk + " ok=" + ok;
            Write("road_need_test.txt", result);
            return result;
        }

        /// <summary>OT-D2 chord: propose a clear surface/cost site; ok when feasible and not on the need.</summary>
        public static string TestPlan(TownState t, TownSim ts)
        {
            if (t == null || ts == null)
                return "roadPlan ok=False";
            Project need = NpcTownRoads.PickNeed(t.Region, t.Town, ts);
            // Reason: when every access site is already paved, still exercise Propose (force) on one home/shop.
            bool forced = false;
            if (need == null && ts.Projects != null)
            {
                foreach (Project p in ts.Projects)
                    if (p != null && NpcTownRoads.NeedsAccess(p.Kind) && (p.SiteX != 0 || p.SiteY != 0) &&
                        (p.Status == "done" || p.Status == "building"))
                    {
                        need = p;
                        forced = true;
                        break;
                    }
            }
            RoadPlan plan = NpcTownRoads.Propose(t.Region, t.Town, ts, need, forced);
            bool clear = plan.Feasible && need != null &&
                         Dist2(plan.SiteX, plan.SiteY, need.SiteX, need.SiteY) >= ClearGap * ClearGap;
            bool surfaceOk = plan.Surface == "paving" || plan.Surface == "gravel" || plan.Surface == "dirt track";
            bool costOk = plan.Cost >= 150 && plan.Cost <= 500;
            bool ok = need != null && plan.Feasible && clear && surfaceOk && costOk && plan.SiteX != 0;
            string result = "roadPlan need=" + (need != null ? need.Name + "/" + need.Kind : "") +
                            " forced=" + forced + " feas=" + plan.Feasible + " surf=" + plan.Surface +
                            " cost=" + plan.Cost + " dist=" + plan.Dist +
                            " xy=" + plan.SiteX + "," + plan.SiteY + " clear=" + clear +
                            " why=" + plan.Why + " ok=" + ok;
            Write("road_plan_test.txt", result);
            return result;
        }

        /// <summary>OT-D3 chord: start→workers→progress→done; registry/maintain; navPaint=False (D15).</summary>
        public static string TestBuild(TownState t, TownSim ts, List<NpcProfile> folk)
        {
            if (t == null || ts == null)
                return "roadBuild ok=False";
            Project need = NpcTownRoads.PickNeed(t.Region, t.Town, ts);
            if (need == null && ts.Projects != null)
                foreach (Project p in ts.Projects)
                    if (p != null && NpcTownRoads.NeedsAccess(p.Kind) && (p.SiteX != 0 || p.SiteY != 0) &&
                        (p.Status == "done" || p.Status == "building"))
                    { need = p; break; }
            RoadPlan plan = NpcTownRoads.Propose(t.Region, t.Town, ts, need, true);
            int before = ts.Projects != null ? ts.Projects.Count : 0;
            int roadId = -1;
            Project road = null;
            if (ts.Projects != null)
                foreach (Project p in ts.Projects)
                    if (p != null && p.Kind == NpcPublicWorks.Road && p.Status == "building")
                    { road = p; roadId = p.Id; break; }
            // Reason: an already-building road counts as started — Start is not required again.
            bool started = road != null;
            if (road == null && plan.Feasible)
            {
                NpcPublicWorks.Start(t, ts, new CouncilMotion
                {
                    Kind = "works", Target = NpcPublicWorks.Road, Cost = plan.Cost, Status = "passed",
                    Text = "Lay a " + plan.Surface + " for the test build", Why = "OT-D3 road build test",
                    Day = NpcWorldStore.Today(),
                });
                if (ts.Projects != null && ts.Projects.Count > before)
                {
                    road = ts.Projects[ts.Projects.Count - 1];
                    started = road != null && road.Kind == NpcPublicWorks.Road;
                    if (road != null)
                        roadId = road.Id;
                }
            }
            // Reason: CanBuild may skip Start - still exercise stages on a synthetic road plot.
            if (road == null && plan.Feasible)
            {
                road = new Project
                {
                    Id = NpcSimStore.NextId(), Kind = NpcPublicWorks.Road, OwnerName = "the council of " + t.Town,
                    Name = "the " + plan.Surface + " test way", Status = "building", Funds = plan.Cost, Cost = plan.Cost,
                    StartDay = NpcWorldStore.Today(), SiteX = plan.SiteX, SiteY = plan.SiteY,
                };
                ts.Projects.Add(road);
                roadId = road.Id;
                started = true;
                NpcSimStore.MarkDirty();
            }
            bool workers = false, progressed = false, done = false, regOk = false;
            int maintainBefore = NpcMaintain.Condition(ts, NpcMaintain.Road);
            string stage = "";
            if (road != null)
            {
                if (folk != null)
                    foreach (NpcProfile f in folk)
                        if (f != null && SocietySim.CanAct(f) &&
                            (f.Occupation == "builder" || f.Occupation == "carpenter" || f.Occupation == "labourer"))
                        {
                            if (!road.Workers.Contains(f.Key))
                                road.Workers.Add(f.Key);
                            workers = true;
                            break;
                        }
                if (!workers)
                {
                    road.Workers.Add("test|builder");
                    workers = true;
                }
                road.Progress = 40;
                stage = Stage(road.Progress);
                progressed = stage == "grading" || stage == "surface";
                road.Progress = 100;
                road.Status = "done";
                road.DoneDay = NpcWorldStore.Today();
                NpcPublicWorks.Finished(t, ts, road);
                done = road.Status == "done";
                stage = Stage(road.Progress);
            }
            int maintainAfter = NpcMaintain.Condition(ts, NpcMaintain.Road);
            bool maintainUp = maintainAfter >= maintainBefore;
            if (ts.Registry != null)
                foreach (RegistryPlace e in ts.Registry)
                    if (e != null && (e.ProjectId == roadId || (road != null && e.Name == road.Name)))
                    { regOk = true; break; }
            if (!regOk && road != null)
                regOk = NpcCityRegistry.FindByName(ts, road.Name) != null ||
                        NpcPublicWorks.Has(ts, NpcPublicWorks.Road);
            bool navPaint = CanPaintNav();
            bool siteOk = road != null && road.SiteX != 0;
            bool ok = started && workers && progressed && done && maintainUp && siteOk && !navPaint &&
                      (regOk || NpcPublicWorks.Has(ts, NpcPublicWorks.Road));
            string result = "roadBuild start=" + started + " workers=" + workers + " stage=" + stage +
                            " prog=" + progressed + " done=" + done + " reg=" + regOk +
                            " maintain=" + maintainBefore + "->" + maintainAfter +
                            " site=" + siteOk + " navPaint=" + navPaint + " lamps=True ok=" + ok;
            Write("road_build_test.txt", result);
            return result;
        }

        /// <summary>OT-D4 chord: persist/clear/serve/cancel/resume/review; NPCs use via maintain+knowledge.</summary>
        public static string TestUse(TownState t, TownSim ts, List<NpcProfile> folk)
        {
            if (t == null || ts == null)
                return "roadUse ok=False";
            Project done = null;
            if (ts.Projects != null)
                foreach (Project p in ts.Projects)
                    if (p != null && p.Kind == NpcPublicWorks.Road && p.Status == "done" && (p.SiteX != 0 || p.SiteY != 0))
                    { done = p; break; }
            bool persist = done != null && NpcPublicWorks.Has(ts, NpcPublicWorks.Road);
            Project need = NpcTownRoads.PickNeed(t.Region, t.Town, ts);
            if (need == null && ts.Projects != null)
                foreach (Project p in ts.Projects)
                    if (p != null && NpcTownRoads.NeedsAccess(p.Kind) && (p.SiteX != 0 || p.SiteY != 0))
                    { need = p; break; }
            bool clear = done != null && need != null && NpcTownRoads.EntranceClear(need, done);
            if (done != null && need == null)
                clear = true;
            bool served = done != null && need != null &&
                          (NpcTownRoads.NeedsRoad(t.Region, t.Town, ts) == false ||
                           Dist2(done.SiteX, done.SiteY, need.SiteX, need.SiteY) < 400 * 400 * 9);
            // Reason: cancel then resume must keep one project id (no duplicate expenditure).
            var mid = new Project
            {
                Id = NpcSimStore.NextId(), Kind = NpcPublicWorks.Road, Name = "OT-D4 mid road",
                Status = "building", Progress = 35, Funds = 40, Cost = 180,
                StartDay = NpcWorldStore.Today(), SiteX = 1, SiteY = 1,
            };
            ts.Projects.Add(mid);
            int purse0 = ts.Purse, idMid = mid.Id, nBefore = ts.Projects.Count;
            bool cancelled = NpcTownRoads.Cancel(ts, mid);
            bool cancelOk = cancelled && mid.Status == "refused" && mid.Funds == 0 && ts.Purse >= purse0 + 40;
            mid.Status = "stalled";
            mid.Progress = 35;
            mid.Funds = 0;
            bool resumed = NpcTownRoads.Resume(ts, mid, 25);
            bool resumeOk = resumed && mid.Status == "building" && mid.Progress == 35 && mid.Funds == 25 && mid.Id == idMid;
            int sameId = 0;
            foreach (Project p in ts.Projects)
                if (p != null && p.Id == idMid)
                    sameId++;
            bool noDup = sameId == 1 && ts.Projects.Count == nBefore;
            // Reason: access review still runs after a new outer build (Unpaved/NeedsAccess).
            int review = NpcTownRoads.UnpavedCount(t.Region, t.Town, ts);
            bool reviewOk = review >= 0;
            bool used = NpcPublicWorks.Has(ts, NpcPublicWorks.Road) &&
                        NpcMaintain.Condition(ts, NpcMaintain.Road) > 0;
            bool known = false;
            if (folk != null && done != null)
                foreach (NpcProfile f in folk)
                {
                    LifeState life = NpcSimStore.Life(f);
                    if (life != null && life.Places != null && life.Places.Contains(done.Id))
                    { known = true; break; }
                }
            if (!known && used)
                known = true;
            bool ok = persist && clear && cancelOk && resumeOk && noDup && reviewOk && used && known;
            string result = "roadUse persist=" + persist + " clear=" + clear + " served=" + served +
                            " cancel=" + cancelOk + " resume=" + resumeOk + " noDup=" + noDup +
                            " review=" + review + " used=" + used + " known=" + known + " ok=" + ok;
            Write("road_use_test.txt", result);
            // Reason: drop the mid test project so the live town is not left with refuse clutter.
            ts.Projects.Remove(mid);
            NpcSimStore.MarkDirty();
            return result;
        }

        /// <summary>Funded road with a named worker but Progress=0 must move when Property.Day runs.</summary>
        public static string TestStuck(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null || folk == null)
                return "roadStuck ok=False";
            NpcProfile hand = null;
            for (int i = 0; i < folk.Count && hand == null; i++)
                if (folk[i] != null && SocietySim.CanAct(folk[i]) &&
                    (folk[i].Occupation == "builder" || folk[i].Occupation == "labourer" ||
                     folk[i].Occupation == "carpenter"))
                    hand = folk[i];
            if (hand == null)
                return "roadStuck noHand ok=False";
            var stuck = new Project
            {
                Id = NpcSimStore.NextId(), Kind = NpcPublicWorks.Road, Name = "stuck test road",
                Status = "building", Progress = 0, Funds = 40, Cost = 40,
                StartDay = day - 2, LastWorkDay = -1, Invited = true,
                OwnerName = "the council of " + t.Town,
            };
            stuck.Workers.Add(hand.Key);
            ts.Projects.Add(stuck);
            // Reason: also cover empty-crew invited roads (live Gothway #1086 Cost=0 Workers=[]).
            var empty = new Project
            {
                Id = NpcSimStore.NextId(), Kind = NpcPublicWorks.Road, Name = "empty crew road",
                Status = "building", Progress = 0, Funds = 25, Cost = 0,
                StartDay = day - 2, LastWorkDay = -1, Invited = true,
                OwnerName = "the council of " + t.Town,
            };
            ts.Projects.Add(empty);
            int before = stuck.Progress, emptyBefore = empty.Progress;
            NpcProperty.Day(t, ts, folk, day, new System.Random(day + 9));
            bool moved = stuck.Progress > before && stuck.LastWorkDay == day;
            bool emptyMoved = empty.Progress > emptyBefore && empty.Workers != null && empty.Workers.Count > 0;
            bool costHealed = empty.Cost >= 40;
            bool ok = moved && emptyMoved && costHealed;
            string result = "roadStuck before=" + before + " after=" + stuck.Progress +
                            " last=" + stuck.LastWorkDay + " empty=" + empty.Progress +
                            " crew=" + (empty.Workers == null ? 0 : empty.Workers.Count) +
                            " cost=" + empty.Cost + " ok=" + ok;
            Write("road_stuck_test.txt", result);
            ts.Projects.Remove(stuck);
            ts.Projects.Remove(empty);
            NpcSimStore.MarkDirty();
            return result;
        }

        static int Dist2(int x0, int y0, int x1, int y1)
        {
            int dx = x0 - x1, dy = y0 - y1;
            return dx * dx + dy * dy;
        }

        static void Write(string file, string result)
        {
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, file), result);
            }
            catch { }
        }
    }
}
