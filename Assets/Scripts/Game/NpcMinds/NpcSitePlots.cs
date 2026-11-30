// NPC Minds - where a new house or shop may stand: open ground inside the town, clear of the town's own buildings
// and of every plot the townsfolk already build on. Reason: plots were laid out in a fixed row along one edge, so a
// new house could stand inside a town building, and one whose neighbour's project was dropped took the same plot.
// When the location rect is packed, Search grows outward (ExpandRings) so the city expands without moving finished builds.
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Utility;

namespace NpcMinds
{
    public static class NpcSitePlots
    {
        const int Step = 400, FineStep = 250, Margin = 500;
        const float SiteRadius = 10f, Gap = 3f;
        // Reason: CityNavigation GetTileWeight — Road=15, Stone cobbles=4. Houses were landing mid-street.
        const int RoadWeight = 15, StoneWeight = 4;
        // Reason: keep-improve-66 - packed towns claim ground beyond LocationRect instead of failing Find.
        const int MaxOuterRings = 8;
        static float nextHeal;
        // Reason: HealUnset hitch 119–240ms — GetLocation per unset project + rescan every 8s after work done.
        static readonly Dictionary<string, Rect> offlineRect = new Dictionary<string, Rect>();
        // Reason: ContentReader miss left one unset forever → AnyUnset cleared healDone every 60s.
        static readonly HashSet<string> healFailTowns = new HashSet<string>();
        static bool healDone;

        struct Taken
        {
            public Vector3 At;
            public float Radius;
        }

        /// <summary>New project may need a plot; resume HealUnset after it was idle.</summary>
        public static void NeedHeal()
        {
            healDone = false;
            nextHeal = 0f;
        }

        /// <summary>Repairs are funded work with no map plot; HealUnset must not treat them as unset sites.</summary>
        public static bool NeedsPlot(Project pr)
        {
            return pr != null && pr.Kind != NpcMaintain.RepairKind;
        }

        /// <summary>The first free plot from the town's edge inward, then beyond the rect when packed.</summary>
        public static bool Find(Project pr, DaggerfallLocation loc, CityNavigation nav, TownSim ts, out int siteX, out int siteY)
        {
            // Reason: prefer grass/dirt off the road; if that fails (dense paved towns) allow stone yards but never Road.
            if (Search(pr, loc, nav, ts, true, out siteX, out siteY))
                return true;
            if (Search(pr, loc, nav, ts, false, out siteX, out siteY))
                return true;
            // Reason: city grows past its old bounds; finished houses keep their plots (Find only for unset/relocating).
            if (SearchOuter(pr, loc, nav, ts, true, out siteX, out siteY))
                return true;
            return SearchOuter(pr, loc, nav, ts, false, out siteX, out siteY);
        }

        /// <summary>True when this plot is clear of every town building, other plots, and the street.</summary>
        public static bool Clear(Project pr, DaggerfallLocation loc, CityNavigation nav, TownSim ts)
        {
            if (pr.SiteX == 0 && pr.SiteY == 0)
                return false;
            var world = new DaggerfallConnect.Utility.DFPosition(pr.SiteX, pr.SiteY);
            return IsFree(world, nav.WorldToScenePosition(world, true), Occupied(loc, nav, ts, pr), nav, loc.LocationRect, true);
        }

        static bool Search(Project pr, DaggerfallLocation loc, CityNavigation nav, TownSim ts, bool strictStreet, out int siteX, out int siteY)
        {
            siteX = siteY = 0;
            List<Taken> taken = Occupied(loc, nav, ts, pr);
            RectOffset rect = loc.LocationRect;
            int lo = Mathf.Min(rect.top, rect.bottom), hi = Mathf.Max(rect.top, rect.bottom);
            int left = rect.left, right = rect.right;
            int step = strictStreet ? Step : FineStep;
            // Reason: rows nearest the edge first - the town grows outward, not in the middle of its streets.
            for (int ring = 0; Margin + ring * step < (hi - lo) / 2 + step; ring++)
            {
                int yHi = hi - Margin - ring * step, yLo = lo + Margin + ring * step;
                int xL = left + Margin + ring * step, xR = right - Margin - ring * step;
                foreach (int y in new[] { yHi, yLo })
                    for (int x = left + Margin; x <= right - Margin; x += step)
                        if (Try(nav, taken, rect, x, y, strictStreet, out siteX, out siteY))
                            return true;
                // Reason: also walk the side edges so a packed north/south belt does not leave SiteX=0.
                for (int y = lo + Margin; y <= hi - Margin; y += step)
                    foreach (int x in new[] { xL, xR })
                        if (Try(nav, taken, rect, x, y, strictStreet, out siteX, out siteY))
                            return true;
            }
            return false;
        }

        /// <summary>Plots on rings outside LocationRect; bumps ExpandRings and town history once per new ring.</summary>
        static bool SearchOuter(Project pr, DaggerfallLocation loc, CityNavigation nav, TownSim ts, bool strictStreet, out int siteX, out int siteY)
        {
            siteX = siteY = 0;
            List<Taken> taken = Occupied(loc, nav, ts, pr);
            RectOffset rect = loc.LocationRect;
            int lo = Mathf.Min(rect.top, rect.bottom), hi = Mathf.Max(rect.top, rect.bottom);
            int left = rect.left, right = rect.right;
            int step = strictStreet ? Step : FineStep;
            for (int ring = 1; ring <= MaxOuterRings; ring++)
            {
                int pad = Margin + ring * step;
                int yHi = hi + pad, yLo = lo - pad;
                int xL = left - pad, xR = right + pad;
                foreach (int y in new[] { yHi, yLo })
                    for (int x = xL; x <= xR; x += step)
                        if (Try(nav, taken, rect, x, y, strictStreet, out siteX, out siteY))
                        {
                            NoteExpand(ts, ring, loc.Summary.LocationName);
                            return true;
                        }
                for (int y = yLo + step; y <= yHi - step; y += step)
                    foreach (int x in new[] { xL, xR })
                        if (Try(nav, taken, rect, x, y, strictStreet, out siteX, out siteY))
                        {
                            NoteExpand(ts, ring, loc.Summary.LocationName);
                            return true;
                        }
            }
            return false;
        }

        static void NoteExpand(TownSim ts, int ring, string town)
        {
            if (ts == null || ring <= ts.ExpandRings)
                return;
            ts.ExpandRings = ring;
            NpcSimStore.Remember(ts, "grow", (town ?? ts.Town) + " grows beyond its old bounds (ring " + ring + ")");
            Debug.Log("NPC Minds town expand: ring " + ring + " in " + (town ?? ts.Town));
            NpcSimStore.MarkDirty();
        }

        static bool Try(CityNavigation nav, List<Taken> taken, RectOffset rect, int x, int y, bool strictStreet, out int siteX, out int siteY)
        {
            siteX = siteY = 0;
            // Reason: F12 in a dungeon can pass a CityNavigation whose WorldToScenePosition NREs.
            if (nav == null)
                return false;
            var world = new DaggerfallConnect.Utility.DFPosition(x, y);
            Vector3 at;
            try { at = nav.WorldToScenePosition(world, true); }
            catch { return false; }
            if (!IsFree(world, at, taken, nav, rect, strictStreet))
                return false;
            siteX = x;
            siteY = y;
            return true;
        }

        static bool IsFree(DaggerfallConnect.Utility.DFPosition world, Vector3 at, List<Taken> taken, CityNavigation nav, RectOffset rect, bool strictStreet)
        {
            if (OnStreet(nav, world, rect, strictStreet))
                return false;
            foreach (Taken t in taken)
            {
                float dx = at.x - t.At.x, dz = at.z - t.At.z;
                if (Mathf.Sqrt(dx * dx + dz * dz) < t.Radius + SiteRadius + Gap)
                    return false;
            }
            return true;
        }

        /// <summary>True when this plot sits on a road (always) or cobbles (strict pass only). Outside the rect is wilds.</summary>
        static bool OnStreet(CityNavigation nav, DaggerfallConnect.Utility.DFPosition world, RectOffset rect, bool strictStreet)
        {
            // Reason: GetNavGridWeightWorld clamps to the edge - outer plots would look like the rim road forever.
            if (OutsideRect(rect, world.X, world.Y))
                return false;
            if (nav == null)
                return false;
            int tile = CityNavigation.DaggerfallUnitsPerTile;
            int[] ox = { 0, tile * 4, -tile * 4, 0, 0 };
            int[] oy = { 0, 0, 0, tile * 4, -tile * 4 };
            int roadHits = 0, stoneHits = 0;
            for (int i = 0; i < ox.Length; i++)
            {
                int w = nav.GetNavGridWeightWorld(new DaggerfallConnect.Utility.DFPosition(world.X + ox[i], world.Y + oy[i]));
                if (w == RoadWeight)
                    roadHits++;
                else if (w == StoneWeight)
                    stoneHits++;
            }
            // Reason: never build on a road tile; cobbles only blocked on the strict pass so dense towns still get a yard.
            if (roadHits > 0)
                return true;
            if (strictStreet && stoneHits >= 2)
                return true;
            return false;
        }

        public static bool OutsideRect(RectOffset rect, int x, int y)
        {
            int lo = Mathf.Min(rect.top, rect.bottom), hi = Mathf.Max(rect.top, rect.bottom);
            return x < rect.left || x > rect.right || y < lo || y > hi;
        }

        // Reason: Clear/Find called Occupied per project; each GetComponentsInChildren walked the town → sites≈4s.
        static DaggerfallLocation occLoc;
        static List<Taken> occBuildings;
        static float occAt;

        /// <summary>Drop cached town building footprints (location change / sites Clear).</summary>
        public static void InvalidateOccupied()
        {
            occLoc = null;
            occBuildings = null;
        }

        /// <summary>The ground already used: the town's buildings (from its block records) and the other plots.</summary>
        static List<Taken> Occupied(DaggerfallLocation loc, CityNavigation nav, TownSim ts, Project self)
        {
            if (loc != occLoc || occBuildings == null || Time.realtimeSinceStartup - occAt > 2f)
            {
                occBuildings = new List<Taken>();
                // Reason: share NpcSiteBuild.Buildings cache — a second GetComponentsInChildren was another ~2s hitch.
                foreach (DaggerfallStaticBuildings sb in NpcSiteBuild.Buildings(loc))
                {
                    // Reason: a finished mod house carries a copy of its template's record; that is this plot, not a town building.
                    if (sb == null || sb.Buildings == null || sb.gameObject.name.StartsWith("NpcMinds site"))
                        continue;
                    foreach (StaticBuilding b in sb.Buildings)
                        occBuildings.Add(new Taken
                        {
                            At = sb.transform.TransformPoint(b.modelMatrix.MultiplyPoint3x4(b.centre)),
                            Radius = 0.5f * Mathf.Sqrt(b.size.x * b.size.x + b.size.z * b.size.z),
                        });
                }
                occLoc = loc;
                occAt = Time.realtimeSinceStartup;
            }
            var list = new List<Taken>(occBuildings.Count + ts.Projects.Count);
            list.AddRange(occBuildings);
            foreach (Project o in ts.Projects)
                if (o != self && (o.SiteX != 0 || o.SiteY != 0) && (o.Status == "building" || o.Status == "stalled" || o.Status == "done"))
                    list.Add(new Taken { At = nav.WorldToScenePosition(new DaggerfallConnect.Utility.DFPosition(o.SiteX, o.SiteY), true), Radius = SiteRadius });
            return list;
        }

        /// <summary>When the player is not in town, still pick a provisional world plot on the location's south
        /// edge so SiteX stays 0 forever. Overflow rows expand south beyond the rect.</summary>
        public static bool EnsureOffline(Project pr, string region, string town, TownSim ts)
        {
            if (pr == null || (pr.SiteX != 0 || pr.SiteY != 0))
                return pr != null && (pr.SiteX != 0 || pr.SiteY != 0);
            Rect r;
            if (!OfflineRect(region, town, out r))
                return false;
            int slot = 0;
            foreach (Project o in ts.Projects)
                if (o != pr && o.Id < pr.Id && (o.Status == "building" || o.Status == "stalled" || o.Status == "done"))
                    slot++;
            PlaceOffline(pr, ts, town, r, slot);
            return true;
        }

        static bool OfflineRect(string region, string town, out Rect r)
        {
            r = new Rect();
            if (string.IsNullOrEmpty(region) || string.IsNullOrEmpty(town))
                return false;
            string key = region + "|" + town;
            if (offlineRect.TryGetValue(key, out r))
                return true;
            DFLocation loc;
            if (!DaggerfallUnity.Instance.ContentReader.GetLocation(region, town, out loc))
                return false;
            r = DaggerfallLocation.GetLocationRect(loc);
            offlineRect[key] = r;
            return true;
        }

        static void PlaceOffline(Project pr, TownSim ts, string town, Rect r, int slot)
        {
            int width = Mathf.Max(Step, (int)(r.width) - Margin * 2);
            int cols = Mathf.Max(1, width / Step);
            int yMin = (int)r.yMin + Margin;
            int yMax = (int)r.yMax - Margin;
            int rowsInside = Mathf.Max(1, (yMax - yMin) / Step + 1);
            int maxInside = cols * rowsInside;
            int x, y, ring = 0;
            if (slot < maxInside)
            {
                x = (int)r.xMin + Margin + (slot % cols) * Step;
                y = yMin + (slot / cols) * Step;
                if (y > yMax)
                    y = yMax;
            }
            else
            {
                // Reason: keep-improve-66 - unvisited packed towns still claim ground south of the old rect.
                int over = slot - maxInside;
                ring = 1 + over / cols;
                x = (int)r.xMin + Margin + (over % cols) * Step;
                y = (int)r.yMax + Margin + (over / cols) * Step;
                NoteExpand(ts, ring, town);
            }
            pr.SiteX = x;
            pr.SiteY = y;
            NpcSimStore.MarkDirty();
        }

        // Reason: 40 PlaceOffline/call → heal≈84–124ms with ~100 unset done houses; drip 8 across SlowTicks.
        const int HealPerCall = 8;

        /// <summary>Fills SiteX/Y for finished or building works that never got a plot (unvisited towns).</summary>
        public static void HealUnset()
        {
            if (Time.realtimeSinceStartup < nextHeal)
                return;
            // Reason: after all plots set, only a cheap unset scan every 60s (new Projects.Add) — not GetLocation.
            if (healDone)
            {
                nextHeal = Time.realtimeSinceStartup + 60f;
                if (!AnyUnset())
                    return;
                // Reason: AnyUnset + full place in one SlowTick stacked heal≈124ms; resume next cadence.
                healDone = false;
                return;
            }
            int n = 0, fail = 0, unset = 0;
            foreach (TownSim ts in NpcSimStore.State.Towns)
            {
                if (string.IsNullOrEmpty(ts.Region) || string.IsNullOrEmpty(ts.Town))
                    continue;
                Rect r;
                // Reason: one GetLocation per town, one slot pass — not GetLocation+O(projects) per unset.
                var need = new List<Project>();
                int earlier = 0;
                foreach (Project pr in ts.Projects)
                {
                    if (pr.Status != "building" && pr.Status != "stalled" && pr.Status != "done")
                        continue;
                    // Reason: repairs keep SiteX=0 forever; counting them re-ran GetLocation every 60s (heal≈74ms).
                    if (!NeedsPlot(pr))
                        continue;
                    if (pr.SiteX != 0 || pr.SiteY != 0)
                    {
                        earlier++;
                        continue;
                    }
                    need.Add(pr);
                }
                if (need.Count == 0)
                    continue;
                unset += need.Count;
                string townKey = ts.Region + "|" + ts.Town;
                if (healFailTowns.Contains(townKey))
                {
                    fail += need.Count;
                    continue;
                }
                if (!OfflineRect(ts.Region, ts.Town, out r))
                {
                    // Reason: ContentReader has no rect (test towns / renamed places). Sentinel SiteX=-1 so
                    // HealUnset stops recounting them every SlowTick (was set=0 fail=1 left=1 forever).
                    healFailTowns.Add(townKey);
                    foreach (Project bad in need)
                    {
                        if (bad.SiteX == 0 && bad.SiteY == 0)
                        {
                            bad.SiteX = -1;
                            bad.SiteY = -1;
                        }
                    }
                    NpcSimStore.MarkDirty();
                    fail += need.Count;
                    continue;
                }
                for (int i = 0; i < need.Count && n < HealPerCall; i++)
                {
                    PlaceOffline(need[i], ts, ts.Town, r, earlier + i);
                    n++;
                }
                if (n >= HealPerCall)
                    break;
            }
            // Reason: while backlog remains, drip every SlowTick (~2.5s); idle 60s when clear.
            bool backlog = unset - n > fail;
            nextHeal = Time.realtimeSinceStartup + (backlog ? 2.5f : 60f);
            if (!backlog)
                healDone = true;
            if (n > 0 || fail > 0)
                Debug.Log("NPC Minds site heal: set=" + n + " fail=" + fail + " left=" + (unset - n));
        }

        static bool AnyUnset()
        {
            foreach (TownSim ts in NpcSimStore.State.Towns)
            {
                if (healFailTowns.Contains(ts.Region + "|" + ts.Town))
                    continue;
                foreach (Project pr in ts.Projects)
                    if (NeedsPlot(pr) && (pr.Status == "building" || pr.Status == "stalled" || pr.Status == "done") &&
                        pr.SiteX == 0 && pr.SiteY == 0)
                        return true;
            }
            return false;
        }

        /// <summary>Ctrl+Alt+Shift+F12 chord: outer plot found, ExpandRings set, finished houses keep SiteX/Y.</summary>
        public static string TestExpand(DaggerfallLocation loc, CityNavigation nav, TownSim ts)
        {
            if (loc == null || nav == null || ts == null)
                return "expand ok=False";
            try
            {
                var doneSites = new Dictionary<int, int>();
                foreach (Project p in ts.Projects)
                    if (p.Status == "done" && (p.SiteX != 0 || p.SiteY != 0))
                        doneSites[p.Id] = p.SiteX ^ (p.SiteY << 1);
                var ghost = new Project { Id = -99, Status = "building" };
                int x, y;
                bool found = SearchOuter(ghost, loc, nav, ts, false, out x, out y);
                bool moved = false;
                if (found)
                {
                    foreach (Project p in ts.Projects)
                    {
                        if (p.Status != "building" && p.Status != "stalled")
                            continue;
                        if (p.Kind != "house" && p.Kind != "shop" && p.Kind != "townhouse" && p.Kind != "farm")
                            continue;
                        p.SiteX = x;
                        p.SiteY = y;
                        moved = true;
                        NpcSimStore.MarkDirty();
                        break;
                    }
                }
                bool kept = true;
                foreach (Project p in ts.Projects)
                    if (p.Status == "done" && doneSites.ContainsKey(p.Id) && doneSites[p.Id] != (p.SiteX ^ (p.SiteY << 1)))
                        kept = false;
                bool outside = found && OutsideRect(loc.LocationRect, x, y);
                return "expand ok=" + (found && outside && kept) + " ring=" + ts.ExpandRings + " out=" + outside +
                       " kept=" + kept + " moved=" + moved + " x=" + x + " y=" + y;
            }
            catch (System.Exception)
            {
                // Reason: dungeon F12 must not abort the living-society chord before loot/expire tests.
                return "expand ok=False dungeonNav";
            }
        }
    }
}
