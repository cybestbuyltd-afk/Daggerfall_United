// NPC Minds - visible town works: plots (NpcSitePlots), models, materials while building, enterable when done.
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Utility;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Utility;
using DaggerfallWorkshop.Game.Utility;

namespace NpcMinds
{
    public static class NpcSites
    {
        const int NearMetres = 18;
        // Reason: one full Refresh rebuilt every house (sites≈4s); drip FindTemplate/Build across ticks.
        const int MaxNewPerTick = 1;
        static readonly Dictionary<int, GameObject> shown = new Dictionary<int, GameObject>();
        static DaggerfallLocation shownIn;
        static readonly HashSet<int> near = new HashSet<int>();   // sites the player stands by now (told once per visit)
        static readonly HashSet<int> checkedPlots = new HashSet<int>();
        static float nextFullRefresh;
        static int newThisTick;

        /// <summary>Every couple of seconds: the works of the town the player is in stand where they belong.</summary>
        public static void Tick()
        {
            try
            {
                // Reason: full Refresh every SlowTick froze the street while standing; light ticks only shoo walkers.
                bool full = Time.realtimeSinceStartup >= nextFullRefresh;
                if (full)
                    nextFullRefresh = Time.realtimeSinceStartup + 6f;
                Refresh(full);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("NPC Minds sites: " + ex.Message);
            }
        }

        static void Refresh(bool full)
        {
            GameManager gm = GameManager.Instance;
            DaggerfallLocation loc = gm.StreamingWorld.CurrentPlayerLocationObject;
            // Reason: the house the player walked into must still stand (and own its door) when they walk out again.
            if (gm.PlayerEnterExit.IsPlayerInside)
                return;
            if (!NpcEconomy.On || loc == null || !gm.PlayerGPS.CurrentLocation.Loaded)
            {
                Clear();
                return;
            }
            if (loc != shownIn)
            {
                Clear();
                shownIn = loc;
                // Reason: first SlowTick after load rebuilt every house (sites=4s hitch); give light ticks first.
                nextFullRefresh = Time.realtimeSinceStartup + 3f;
                // Reason: Heal+labels on the same tick as mass Build stacked sites≈4s; run Heal later.
                nextStaffHeal = Time.realtimeSinceStartup + 30f;
                full = false;
            }
            TownSim ts = NpcSimStore.Town(gm.PlayerGPS.CurrentRegionName, gm.PlayerGPS.CurrentLocation.Name);
            CityNavigation nav = loc.GetComponent<CityNavigation>();
            if (nav == null)
                return;
            // Reason: light SlowTicks only shoo; Diversify/Heal belonged on full (was every tick → stand-still hitch).
            if (!full)
            {
                // Reason: falling through to Find/Place for unset SiteX every SlowTick → sites=2s; HealUnset places offline.
                if (shown.Count == 0)
                    NpcSiteBuild.Buildings(loc);
                ShooOut(nav);
                return;
            }
            // Reason: F6 leftovers stood as done monuments; sweep once per full refresh (history/memories kept).
            NpcMaintain.SweepTestSites(ts);
            newThisTick = 0;
            // Reason: Diversify Forget mid-drip forced mass rebuild; vary only once houses already stand.
            if (!PendingShow(ts))
                Diversify(ts);
            // Reason: mesh-only must not keep a door key; clearing the key is enough — Forget rebuilt meshes every 6s (sites≈2s).
            foreach (Project strip in ts.Projects)
            {
                if (strip == null || strip.TemplateKey == 0 || NpcSiteModel.Enterable(strip))
                    continue;
                if (strip.Status != "done" && strip.Status != "building" && strip.Status != "stalled")
                    continue;
                strip.TemplateKey = 0;
                NpcSimStore.MarkDirty();
            }
            foreach (Project pr in ts.Projects)
            {
                bool visible = pr.Status == "building" || pr.Status == "stalled" || pr.Status == "done";
                if (!visible)
                    continue;
                // Reason: repair projects have no map plot; Place was inventing SiteX and feeding HealUnset.
                if (!NpcSitePlots.NeedsPlot(pr))
                    continue;
                if (pr.SiteX == 0 && pr.SiteY == 0)
                    Place(pr, loc, nav, ts);
                else if (checkedPlots.Add(pr.Id) && !NpcSitePlots.Clear(pr, loc, nav, ts))
                {
                    // Reason: plots chosen by the old fixed row can stand inside a town building or on another plot.
                    Place(pr, loc, nav, ts);
                    Forget(pr.Id);
                }
                bool done = pr.Status == "done";
                GameObject go;
                shown.TryGetValue(pr.Id, out go);
                Vector3 ground = nav.WorldToScenePosition(new DaggerfallConnect.Utility.DFPosition(pr.SiteX, pr.SiteY), true);
                if (!done)
                {
                    // Reason: keep-improve-65 - lock the varied model while materials are up, not only at finish.
                    if (pr.ModelId == 0 || (NpcSiteModel.Enterable(pr) && pr.TemplateKey == 0))
                        PickModel(pr);
                    // Reason: a half-built house sunk into the ground looked like a roof lying in the street. The plot shows
                    // the builders' materials instead (more as the work goes on); the building stands whole once finished.
                    if (go != null && !NpcWorksView.IsMaterials(go, pr))
                    {
                        UnityEngine.Object.Destroy(go);
                        go = null;
                    }
                    if (go == null)
                    {
                        if (!AllowNew())
                            continue;
                        shown[pr.Id] = go = NpcWorksView.Materials(pr, loc.transform);
                    }
                    go.transform.position = ground;
                    if (go.transform.childCount > 0)
                        Tell(pr, go.transform.GetChild(0).gameObject);
                    continue;
                }
                bool slot = false;
                if (go != null && NpcSiteDoors.DoorMismatch(go, pr))
                {
                    // Reason: old meshes still wear a vanilla shop key, so the town hall opened a herbalist's rooms.
                    if (!AllowNew())
                        continue;
                    UnityEngine.Object.Destroy(go);
                    shown.Remove(pr.Id);
                    go = null;
                    slot = true;
                }
                if (go != null && NpcWorksView.IsPlot(go))
                {
                    UnityEngine.Object.Destroy(go);
                    shown.Remove(pr.Id);
                    go = null;
                }
                if (NpcWorksView.Is(pr))
                {
                    ShowFlats(pr, loc, nav);
                    continue;
                }
                if (pr.ModelId == 0 || (NpcSiteModel.Enterable(pr) && (pr.TemplateKey == 0 || !NpcSiteModel.FitsKey(pr, pr.TemplateKey))))
                    PickModel(pr);
                if (pr.ModelId == 0)
                    continue;
                // Reason: FindTemplate only on first build; budget MaxNewPerTick so load does not sites≈4s once.
                if (go == null)
                {
                    if (!slot && !AllowNew())
                        continue;
                    StaticBuilding template = new StaticBuilding();
                    List<StaticDoor> doors = null;
                    // Reason: granary/market mesh-only - doors would open a borrowed house/granary interior.
                    bool wantDoors = done && NpcSiteModel.Enterable(pr) && pr.TemplateKey != 0 && NpcSiteModel.FitsKey(pr, pr.TemplateKey);
                    bool hasTemplate = wantDoors && NpcSiteBuild.FindTemplate(loc, pr.TemplateKey, out template, out doors) &&
                                       doors != null && doors.Count > 0;
                    // Reason: TemplateKey set but scene has no door hitboxes → painted door you cannot enter; re-pick.
                    if (wantDoors && !hasTemplate)
                    {
                        pr.ModelId = 0;
                        pr.TemplateKey = 0;
                        PickModel(pr);
                        wantDoors = pr.TemplateKey != 0 && NpcSiteModel.FitsKey(pr, pr.TemplateKey);
                        hasTemplate = wantDoors && NpcSiteBuild.FindTemplate(loc, pr.TemplateKey, out template, out doors) &&
                                      doors != null && doors.Count > 0;
                        // Reason: a key kept without doors made DoorMismatch tear this mesh down every refresh, and
                        // that rebuild took the one build slot, so no site after it in the list ever appeared.
                        if (!hasTemplate && pr.TemplateKey != 0)
                        {
                            pr.TemplateKey = 0;
                            NpcSimStore.MarkDirty();
                        }
                    }
                    go = NpcSiteBuild.Build(pr, loc, hasTemplate ? template : (StaticBuilding?)null, doors);
                    if (go == null)
                        continue;
                    shown[pr.Id] = go;
                    Debug.Log("NPC Minds site up " + pr.Id + " " + pr.Kind + " key=" + pr.TemplateKey + " doors=" + hasTemplate);
                    // Reason: MoveIn once when the house first appears, not every refresh (AllInTown + profile Save).
                    NpcProperty.MoveIn(pr, ts);
                }
                Transform mesh = go.transform.GetChild(0);
                Renderer r = mesh.GetComponent<Renderer>();
                // Reason: the owner sits where the borrowed building's block would be, so its own door and room records
                // land on this plot.
                go.transform.position = ground - mesh.localPosition;
                Tell(pr, mesh.gameObject);
                Occupy(pr.Id, nav, r);
            }
            ShooOut(nav);
            var gone = new List<int>();
            foreach (KeyValuePair<int, GameObject> kv in shown)
                if (!ts.Projects.Exists(x => x.Id == kv.Key && (x.Status == "building" || x.Status == "stalled" || x.Status == "done")))
                    gone.Add(kv.Key);
            foreach (int id in gone)
            {
                if (shown[id] != null)
                    UnityEngine.Object.Destroy(shown[id]);
                shown.Remove(id);
            }
        }

        /// <summary>A monument or the road's lamps on its plot, rising with the work done.</summary>
        static void ShowFlats(Project pr, DaggerfallLocation loc, CityNavigation nav)
        {
            GameObject go;
            if (!shown.TryGetValue(pr.Id, out go) || go == null)
            {
                if (!AllowNew())
                    return;
                go = NpcWorksView.Build(pr, loc.transform);
                shown[pr.Id] = go;
            }
            go.transform.position = nav.WorldToScenePosition(new DaggerfallConnect.Utility.DFPosition(pr.SiteX, pr.SiteY), true);
            if (go.transform.childCount > 0)
                Tell(pr, go.transform.GetChild(0).gameObject);
        }

        /// <summary>A free plot near the town's edge, clear of its buildings and of the other plots.</summary>
        static void Place(Project pr, DaggerfallLocation loc, CityNavigation nav, TownSim ts)
        {
            int x, y;
            if (NpcSitePlots.Find(pr, loc, nav, ts, out x, out y))
            {
                pr.SiteX = x;
                pr.SiteY = y;
            }
            else
            {
                // Reason: Find failed in a packed town - still take a provisional offline edge plot (Clear relocates).
                TownSim town = ts;
                PlayerGPS gps = GameManager.Instance.PlayerGPS;
                if (gps != null && gps.CurrentLocation.Loaded)
                    NpcSitePlots.EnsureOffline(pr, gps.CurrentRegionName, gps.CurrentLocation.Name, town);
                return;
            }
            NpcSimStore.MarkDirty();
        }

        /// <summary>Remove a standing mesh (test sweep / tear-down).</summary>
        public static void Drop(int id)
        {
            Forget(id);
        }

        static void Forget(int id)
        {
            GameObject go;
            if (shown.TryGetValue(id, out go) && go != null)
                UnityEngine.Object.Destroy(go);
            shown.Remove(id);
        }

        static readonly HashSet<string> diversified = new HashSet<string>();

        static float nextStaffHeal;

        static bool PendingShow(TownSim ts)
        {
            foreach (Project p in ts.Projects)
                if ((p.Status == "building" || p.Status == "stalled" || p.Status == "done") && !shown.ContainsKey(p.Id))
                    return true;
            return false;
        }

        static bool AllowNew()
        {
            if (newThisTick < MaxNewPerTick) { newThisTick++; return true; }
            // Reason: +0.45s made almost every SlowTick "full" while dripping → sites=2s spikes; keep 6s cadence.
            float soon = Time.realtimeSinceStartup + 2.5f;
            if (nextFullRefresh > soon) nextFullRefresh = soon;
            return false;
        }

        /// <summary>Vary mesh once per town; heal wrong tavern/house keys every few seconds.</summary>
        static void Diversify(TownSim ts)
        {
            if (ts == null)
                return;
            int changed = 0;
            // Reason: mass Forget on first Add → sites≈2s; drip one Forget/pass until varied.
            if (!diversified.Contains(ts.Key))
            {
                int forgot = 0;
                bool more = false;
                foreach (Project pr in ts.Projects)
                {
                    if (pr.Status != "done" && pr.Status != "building" && pr.Status != "stalled")
                        continue;
                    if (pr.Kind != "house" && pr.Kind != "shop" && pr.Kind != "townhouse")
                        continue;
                    if (pr.TemplateKey != 0 && NpcSiteModel.FitsKey(pr, pr.TemplateKey))
                        continue;
                    if (forgot > 0) { more = true; continue; }
                    uint oldM = pr.ModelId;
                    int oldKey = pr.TemplateKey;
                    pr.ModelId = 0;
                    pr.TemplateKey = 0;
                    PickModel(pr);
                    if (pr.ModelId != 0 && NpcSiteModel.Enterable(pr) && pr.TemplateKey != 0 && NpcSiteModel.FitsKey(pr, pr.TemplateKey))
                    {
                        Forget(pr.Id);
                        forgot++; changed++;
                        if (pr.Status == "done")
                            NpcProperty.MoveIn(pr, ts);
                    }
                    else { pr.ModelId = oldM; pr.TemplateKey = oldKey; }
                }
                if (!more)
                    diversified.Add(ts.Key);
            }
            // Reason: staff-heal Forget-all was sites≈2s — at most one rebuild/pass.
            if (Time.realtimeSinceStartup >= nextStaffHeal)
            {
                nextStaffHeal = Time.realtimeSinceStartup + 30f;
                int forgot = 0;
                System.Action<int> oneForget = id => { if (forgot == 0) { Forget(id); forgot++; } };
                int healed = NpcSiteModel.Heal(ts, oneForget);
                bool named = NpcSiteModel.HealNames(ts);
                int staff = NpcSiteStaff.Heal(ts);
                int strangers = NpcResidence.HealStrangers(ts);
                NpcHouseholds.HealOnce(ts);
                int doorsFixed = 0;
                foreach (Project pr in ts.Projects)
                {
                    if (pr == null || pr.Status != "done" || !NpcSiteModel.Enterable(pr) || pr.TemplateKey != 0)
                        continue;
                    PickModel(pr);
                    if (pr.TemplateKey != 0)
                    {
                        Forget(pr.Id);
                        doorsFixed++;
                        break;
                    }
                }
                // Reason: Publish every 30s re-DiscoverBuilding×N; only when something actually changed.
                int labels = 0;
                if (changed > 0 || healed > 0 || staff > 0 || named || strangers > 0 || doorsFixed > 0)
                    labels = NpcSiteLabels.Publish(ts);
                if (changed > 0 || healed > 0 || staff > 0 || named || strangers > 0 || labels > 0 || doorsFixed > 0)
                    Debug.Log("NPC Minds design vary: " + changed + " healTpl=" + healed + " names=" + named + " staff=" + staff +
                              " strangers=" + strangers + " labels=" + labels + " doors=" + doorsFixed +
                              " homes=" + NpcSiteModel.HomeTypeSummary(ts) + " in " + ts.Town);
            }
            else if (changed > 0)
                Debug.Log("NPC Minds design vary: " + changed + " in " + ts.Town);
        }

        /// <summary>Kind-matched model; enterable sites get a unique TemplateKey for rooms.</summary>
        static void PickModel(Project pr)
        {
            TownSim ts = null;
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            if (gps != null && gps.CurrentLocation.Loaded)
                ts = NpcSimStore.Town(gps.CurrentRegionName, gps.CurrentLocation.Name);
            NpcSiteModel.Pick(pr, ts);
        }

        static void Tell(Project pr, GameObject go)
        {
            if (GameManager.Instance.PlayerObject == null)
                return;
            // Reason: one remembered site made two sites side by side take turns - each refresh told both again.
            if (Vector3.Distance(GameManager.Instance.PlayerObject.transform.position, go.transform.position) > NearMetres)
            {
                near.Remove(pr.Id);
                return;
            }
            if (!near.Add(pr.Id))
                return;
            string state = pr.Status == "done" ? "finished" : pr.Status == "stalled" ? "work has stopped (" + pr.Progress + "%) - the money ran out"
                         : pr.Progress + "% built";
            // Reason: mesh-only sites look like buildings but have no door - say so instead of leaving the player stuck.
            string doorHint = "";
            if (pr.Status == "done" && !NpcSiteModel.Enterable(pr))
                doorHint = " (no door - storage/works only)";
            else if (pr.Status == "done" && pr.TemplateKey == 0)
                doorHint = " (door not ready yet)";
            NpcHud.Say(pr.Name + " - " + state + doorHint +
                       (pr.Workers.Count > 0 && pr.Status != "done" ? ", " + pr.Workers.Count + " at work on it" : "") + ".", 5f);
        }

        /// <summary>Where the works stand in the scene (for builders walking to them), or null when not shown.</summary>
        public static Vector3? SitePosition(Project pr)
        {
            GameObject go;
            if (pr == null || !shown.TryGetValue(pr.Id, out go) || go == null)
                return null;
            CityNavigation nav = shownIn != null ? shownIn.GetComponent<CityNavigation>() : null;
            return nav != null ? nav.WorldToScenePosition(new DaggerfallConnect.Utility.DFPosition(pr.SiteX, pr.SiteY), true) : go.transform.position;
        }

        const float FootprintInset = 0.4f;
        static readonly Dictionary<int, RectInt> footprints = new Dictionary<int, RectInt>();
        static float nextShoo;
        const float ShooEvery = 4f;

        /// <summary>
        /// The ground a building stands on is not a street. Daggerfall's walkers step from tile to tile of the town's
        /// navigation grid and treat "occupied" tiles as walls, so the footprint is marked occupied - again every refresh,
        /// because a walker clears the flag of a tile it leaves. Reason: walkers walked straight through the new houses.
        /// </summary>
        static void Occupy(int id, CityNavigation nav, Renderer r)
        {
            if (r == null)
                return;
            Bounds b = r.bounds;
            Vector3 lo = b.min + new Vector3(FootprintInset, 0, FootprintInset), hi = b.max - new Vector3(FootprintInset, 0, FootprintInset);
            DaggerfallConnect.Utility.DFPosition a = nav.WorldToNavGridPosition(nav.SceneToWorldPosition(lo));
            DaggerfallConnect.Utility.DFPosition c = nav.WorldToNavGridPosition(nav.SceneToWorldPosition(hi));
            var rect = new RectInt(Mathf.Min(a.X, c.X), Mathf.Min(a.Y, c.Y), Mathf.Abs(a.X - c.X) + 1, Mathf.Abs(a.Y - c.Y) + 1);
            // Reason: re-stamping Occupied every SlowTick for every done house hitch while walking a built-up town.
            RectInt old;
            if (footprints.TryGetValue(id, out old) && old.Equals(rect))
                return;
            for (int x = rect.xMin; x < rect.xMax; x++)
                for (int y = rect.yMin; y < rect.yMax; y++)
                    nav.SetFlags(x, y, CityNavigation.TileFlags.Occupied);
            footprints[id] = rect;
        }

        /// <summary>True when this navigation tile is under one of the new buildings.</summary>
        public static bool Blocked(int x, int y)
        {
            foreach (RectInt f in footprints.Values)
                if (x >= f.xMin && x < f.xMax && y >= f.yMin && y < f.yMax)
                    return true;
            return false;
        }

        /// <summary>A walker already inside the walls when they rose (or spawned there) goes away; the game sends
        /// another out on a real street.</summary>
        static void ShooOut(CityNavigation nav)
        {
            if (footprints.Count == 0 || Time.realtimeSinceStartup < nextShoo)
                return;
            nextShoo = Time.realtimeSinceStartup + ShooEvery;
            foreach (GameObject go in ActiveGameObjectDatabase.GetActiveCivilianMobileObjects())
            {
                if (go == null || !go.activeInHierarchy || NpcStreetPaths.Steering(go))
                    continue;
                DaggerfallConnect.Utility.DFPosition p = nav.WorldToNavGridPosition(nav.SceneToWorldPosition(go.transform.position));
                if (!Blocked(p.X, p.Y))
                    continue;
                go.SetActive(false);
            }
        }

        public static GameObject Shown(Project pr)
        {
            GameObject go;
            return pr != null && shown.TryGetValue(pr.Id, out go) ? go : null;
        }

        /// <summary>F-house-sites: remember a mesh built outside the drip Refresh (chord TryEnter).</summary>
        public static void Remember(Project pr, GameObject go)
        {
            if (pr != null && go != null)
                shown[pr.Id] = go;
        }

        public static Vector3? DoorPosition(Project pr) { return NpcSiteEnter.DoorPosition(pr); }
        public static bool TryEnter(Project pr) { return NpcSiteEnter.TryEnter(pr); }

        public static void Clear()
        {
            CityNavigation nav = shownIn != null ? shownIn.GetComponent<CityNavigation>() : null;
            if (nav != null)
                foreach (RectInt f in footprints.Values)
                    for (int x = f.xMin; x < f.xMax; x++)
                        for (int y = f.yMin; y < f.yMax; y++)
                            nav.ClearFlags(x, y, CityNavigation.TileFlags.Occupied);
            footprints.Clear();
            near.Clear();
            NpcSiteBuild.ClearCache();
            NpcSitePlots.InvalidateOccupied();
            foreach (GameObject go in shown.Values)
                if (go != null)
                    UnityEngine.Object.Destroy(go);
            shown.Clear();
            checkedPlots.Clear();
            shownIn = null;
        }
    }
}
