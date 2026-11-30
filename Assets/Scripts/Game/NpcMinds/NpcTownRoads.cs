// NPC Minds - OT-D1/D2: detect access gaps; propose a clear paved/gravel/dirt route beside the need.
// Finished builds keep their plots; roads are extra works with lamps (NpcWorksView — no runtime cobbles).
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    /// <summary>OT-D2 - one feasible road connection (site, surface, cost) before the council funds it.</summary>
    public class RoadPlan
    {
        public Project Need;
        public int SiteX, SiteY, Dist, Cost = 220;
        public string Surface = "paving";
        public bool Feasible;
        public string Why = "";
    }

    public static class NpcTownRoads
    {
        const int Beside = 400, ClearGap = 280;

        /// <summary>Done/building access sites outside the location rect that still lack a nearby road.</summary>
        public static int UnpavedCount(string region, string town, TownSim ts)
        {
            return Unpaved(region, town, ts).Count;
        }

        public static int RoadCount(TownSim ts)
        {
            int n = 0;
            if (ts == null || ts.Projects == null)
                return 0;
            foreach (Project p in ts.Projects)
                if (p != null && p.Kind == NpcPublicWorks.Road && (p.Status == "done" || p.Status == "building"))
                    n++;
            return n;
        }

        /// <summary>True when access sites on dirt outnumber paved/building road works.</summary>
        public static bool NeedsRoad(string region, string town, TownSim ts)
        {
            return UnpavedCount(region, town, ts) > RoadCount(ts);
        }

        public static List<Project> Unpaved(string region, string town, TownSim ts)
        {
            var list = new List<Project>();
            if (ts == null || ts.Projects == null)
                return list;
            Rect r;
            if (!LocationRect(region, town, out r))
                return list;
            foreach (Project pr in ts.Projects)
            {
                if (pr == null || (pr.SiteX == 0 && pr.SiteY == 0))
                    continue;
                if (pr.Status != "done" && pr.Status != "building" && pr.Status != "stalled")
                    continue;
                // Reason: OT-D1 - dirt alone is not a road need; skip farm/garden/storage/fountains.
                if (!NeedsAccess(pr.Kind))
                    continue;
                if (!Outside(r, pr.SiteX, pr.SiteY))
                    continue;
                if (HasRoadNear(ts, pr.SiteX, pr.SiteY))
                    continue;
                list.Add(pr);
            }
            return list;
        }

        /// <summary>Kinds that must reach the public way (homes, shops, market, civic) — not farmland alone.</summary>
        public static bool NeedsAccess(string kind)
        {
            if (string.IsNullOrEmpty(kind))
                return false;
            return kind == "house" || kind == "shop" || kind == "townhouse" ||
                   kind == NpcPublicWorks.TownHouse || kind == NpcPublicWorks.Market ||
                   kind == NpcPublicWorks.Watchhouse ||
                   kind == NpcWorksPick.Hall || kind == NpcWorksPick.Guildhall;
        }

        static bool HasRoadNear(TownSim ts, int x, int y)
        {
            foreach (Project r in ts.Projects)
            {
                if (r == null || r.Kind != NpcPublicWorks.Road || (r.Status != "done" && r.Status != "building"))
                    continue;
                if (r.SiteX == 0 && r.SiteY == 0)
                    continue;
                int dx = r.SiteX - x, dy = r.SiteY - y;
                if (dx * dx + dy * dy < Beside * Beside * 4)
                    return true;
            }
            return false;
        }

        /// <summary>Highest-priority unpaved access site (homes/shops with residents beat empty civic).</summary>
        public static Project PickNeed(string region, string town, TownSim ts)
        {
            List<Project> u = Unpaved(region, town, ts);
            if (u.Count == 0)
                return null;
            Rect r;
            bool haveR = LocationRect(region, town, out r);
            float cx = haveR ? (r.xMin + r.xMax) * 0.5f : 0f;
            float cy = haveR ? (r.yMin + r.yMax) * 0.5f : 0f;
            Project best = u[0];
            float bestScore = -1f;
            foreach (Project p in u)
            {
                float score = Priority(p, ts);
                if (haveR)
                {
                    float dx = p.SiteX - cx, dy = p.SiteY - cy;
                    // Reason: OT-D1 - prefer far edge plots (real access gap) after kind/resident weight.
                    score += Mathf.Sqrt(dx * dx + dy * dy) * 0.00001f;
                }
                if (score > bestScore)
                {
                    bestScore = score;
                    best = p;
                }
            }
            return best;
        }

        static float Priority(Project pr, TownSim ts)
        {
            float s = 10f;
            string k = pr.Kind ?? "";
            if (k == "house" || k == "townhouse" || k == NpcPublicWorks.TownHouse)
                s = 100f;
            else if (k == "shop" || k == NpcPublicWorks.Market)
                s = 80f;
            else if (k == NpcWorksPick.Hall || k == NpcWorksPick.Guildhall || k == NpcPublicWorks.Watchhouse)
                s = 60f;
            // Reason: OT-D1 - frequently used: count residents / workers tied to this TemplateKey.
            if (pr.TemplateKey != 0 && ts != null)
            {
                int folk = 0;
                foreach (NpcProfile p in NpcProfileStore.AllInTown(ts.Region, ts.Town))
                    if (p != null && (p.HomeKey == pr.TemplateKey || p.WorkKey == pr.TemplateKey))
                        folk++;
                s += folk * 15f;
            }
            if (pr.Status == "done")
                s += 5f;
            return s;
        }

        /// <summary>OT-D2 - pick a clear site beside the need (prefer toward centre / existing roads).</summary>
        public static RoadPlan Propose(string region, string town, TownSim ts, Project need, bool force = false)
        {
            var plan = new RoadPlan { Need = need, Cost = 220, Surface = "paving", Feasible = false };
            if (need == null || (need.SiteX == 0 && need.SiteY == 0))
            {
                plan.Why = "no need site";
                return plan;
            }
            if (!force && HasRoadNear(ts, need.SiteX, need.SiteY))
            {
                plan.Why = "already served";
                return plan;
            }
            Rect r;
            bool haveR = LocationRect(region, town, out r);
            float cx = haveR ? (r.xMin + r.xMax) * 0.5f : need.SiteX;
            float cy = haveR ? (r.yMin + r.yMax) * 0.5f : need.SiteY;
            int bestX = 0, bestY = 0;
            float best = -1f;
            // Reason: OT-D2 - try toward centre first, then compass rings; skip sites on other builds.
            int[] ox = { 0, Beside, -Beside, 0, Beside, -Beside, Beside, -Beside, Beside * 2, -Beside * 2, 0, 0 };
            int[] oy = { Beside, 0, 0, -Beside, Beside, Beside, -Beside, -Beside, 0, 0, Beside * 2, -Beside * 2 };
            if (haveR)
            {
                ox[0] = need.SiteX > cx ? -Beside : Beside;
                oy[0] = need.SiteY > cy ? -Beside : Beside;
            }
            for (int i = 0; i < ox.Length; i++)
            {
                int x = need.SiteX + ox[i], y = need.SiteY + oy[i];
                if (Overlaps(ts, x, y, need, null))
                    continue;
                float score = 50f;
                float dx = x - cx, dy = y - cy;
                // Reason: prefer the side facing the old town (shorter public connection).
                score -= Mathf.Sqrt(dx * dx + dy * dy) * 0.00002f;
                if (NearRoad(ts, x, y))
                    score += 40f;
                if (i == 0)
                    score += 15f;
                if (score > best)
                {
                    best = score;
                    bestX = x;
                    bestY = y;
                }
            }
            if (bestX == 0 && bestY == 0)
            {
                plan.Why = "no clear site";
                return plan;
            }
            int dist = System.Math.Abs(bestX - need.SiteX) + System.Math.Abs(bestY - need.SiteY);
            float fromCentre = Mathf.Sqrt((bestX - cx) * (bestX - cx) + (bestY - cy) * (bestY - cy));
            plan.SiteX = bestX;
            plan.SiteY = bestY;
            plan.Dist = dist;
            plan.Surface = fromCentre > Beside * 6 ? "dirt track" : fromCentre > Beside * 3 ? "gravel" : "paving";
            plan.Cost = plan.Surface == "paving" ? 220 : plan.Surface == "gravel" ? 180 : 150;
            plan.Cost += dist / 20;
            plan.Feasible = true;
            plan.Why = plan.Surface + " beside " + (need.Name ?? "site");
            return plan;
        }

        /// <summary>Park the road work on the proposed clear site (fallback: simple centre offset).</summary>
        public static void PlaceBeside(Project road, Project need, string region, string town, TownSim ts)
        {
            if (road == null || need == null)
                return;
            RoadPlan plan = Propose(region, town, ts, need);
            if (plan.Feasible)
            {
                road.SiteX = plan.SiteX;
                road.SiteY = plan.SiteY;
                if (plan.Cost > 0)
                    road.Cost = plan.Cost;
                if (!string.IsNullOrEmpty(need.Name))
                    road.Name = "the " + plan.Surface + " to " + need.Name;
                NpcSimStore.MarkDirty();
                return;
            }
            Rect r;
            if (!LocationRect(region, town, out r))
            {
                road.SiteX = need.SiteX + Beside;
                road.SiteY = need.SiteY;
                return;
            }
            float cx = (r.xMin + r.xMax) * 0.5f, cy = (r.yMin + r.yMax) * 0.5f;
            int sx = need.SiteX > cx ? -Beside : Beside;
            int sy = need.SiteY > cy ? -Beside : Beside;
            road.SiteX = need.SiteX + sx;
            road.SiteY = need.SiteY + sy;
            NpcSimStore.MarkDirty();
        }

        static bool Overlaps(TownSim ts, int x, int y, Project need, Project self)
        {
            if (need != null)
            {
                int dx = x - need.SiteX, dy = y - need.SiteY;
                if (dx * dx + dy * dy < ClearGap * ClearGap)
                    return true;
            }
            if (ts == null || ts.Projects == null)
                return false;
            foreach (Project p in ts.Projects)
            {
                if (p == null || p == need || p == self || (p.SiteX == 0 && p.SiteY == 0))
                    continue;
                if (p.Status != "done" && p.Status != "building" && p.Status != "stalled")
                    continue;
                int dx = x - p.SiteX, dy = y - p.SiteY;
                if (dx * dx + dy * dy < ClearGap * ClearGap)
                    return true;
            }
            return false;
        }

        static bool NearRoad(TownSim ts, int x, int y)
        {
            if (ts == null || ts.Projects == null)
                return false;
            foreach (Project r in ts.Projects)
            {
                if (r == null || r.Kind != NpcPublicWorks.Road || (r.Status != "done" && r.Status != "building"))
                    continue;
                if (r.SiteX == 0 && r.SiteY == 0)
                    continue;
                int dx = r.SiteX - x, dy = r.SiteY - y;
                if (dx * dx + dy * dy < Beside * Beside * 9)
                    return true;
            }
            return false;
        }

        static bool LocationRect(string region, string town, out Rect r)
        {
            r = new Rect();
            DFLocation loc;
            if (string.IsNullOrEmpty(region) || string.IsNullOrEmpty(town) ||
                !DaggerfallUnity.Instance.ContentReader.GetLocation(region, town, out loc))
                return false;
            r = DaggerfallLocation.GetLocationRect(loc);
            return true;
        }

        static bool Outside(Rect r, int x, int y)
        {
            return x < (int)r.xMin || x > (int)r.xMax || y < (int)r.yMin || y > (int)r.yMax;
        }

        /// <summary>OT-D4: stop a building/stalled road without duplicating it; leftover funds return to the purse.</summary>
        public static bool Cancel(TownSim ts, Project road)
        {
            if (ts == null || road == null || road.Kind != NpcPublicWorks.Road)
                return false;
            if (road.Status != "building" && road.Status != "stalled")
                return false;
            ts.Purse += road.Funds;
            road.Funds = 0;
            road.Status = "refused";
            NpcSimStore.MarkDirty();
            return true;
        }

        /// <summary>OT-D4: stalled road resumes building with the same Progress (no second project).</summary>
        public static bool Resume(TownSim ts, Project road, int topUp)
        {
            if (ts == null || road == null || road.Kind != NpcPublicWorks.Road || road.Status != "stalled")
                return false;
            if (topUp > 0)
                road.Funds += topUp;
            road.Status = "building";
            NpcSimStore.MarkDirty();
            return true;
        }

        /// <summary>True when a done/building road stands clear of the need (entrances stay free).</summary>
        public static bool EntranceClear(Project need, Project road)
        {
            if (need == null || road == null || (road.SiteX == 0 && road.SiteY == 0))
                return false;
            int dx = road.SiteX - need.SiteX, dy = road.SiteY - need.SiteY;
            return dx * dx + dy * dy >= ClearGap * ClearGap;
        }

        /// <summary>Chord: dirt need, road count; starts one pave beside the neediest dirt build.</summary>
        public static string TestPave(TownState t, TownSim ts)
        {
            if (t == null || ts == null)
                return "pave ok=False";
            int dirt = UnpavedCount(t.Region, t.Town, ts);
            int roads = RoadCount(ts);
            bool need = NeedsRoad(t.Region, t.Town, ts);
            Project pick = PickNeed(t.Region, t.Town, ts);
            bool started = false;
            string name = "";
            if (need && pick != null && !ts.Projects.Exists(x => x.Kind == NpcPublicWorks.Road && x.Status == "building"))
            {
                var m = new CouncilMotion
                {
                    Kind = "works", Target = NpcPublicWorks.Road, Cost = 220, Status = "passed",
                    Text = "Pave and light a road to the dirt plots", Why = "dirt plots need a paved way", Day = NpcWorldStore.Today(),
                };
                NpcPublicWorks.Start(t, ts, m);
                started = true;
            }
            Project road = null;
            for (int i = ts.Projects.Count - 1; i >= 0; i--)
                if (ts.Projects[i].Kind == NpcPublicWorks.Road)
                {
                    road = ts.Projects[i];
                    break;
                }
            if (road != null)
                name = road.Name;
            bool beside = road != null && pick != null && road.SiteX != 0 &&
                          (System.Math.Abs(road.SiteX - pick.SiteX) + System.Math.Abs(road.SiteY - pick.SiteY) < Beside * 4);
            return "pave dirt=" + dirt + " roads=" + RoadCount(ts) + " need=" + need +
                   " pick=" + (pick != null ? pick.Name : "") + " start=" + started +
                   " name=" + name + " beside=" + beside + " ok=" + (need && (started || beside) || (!need && roads >= 0));
        }

    }
}
