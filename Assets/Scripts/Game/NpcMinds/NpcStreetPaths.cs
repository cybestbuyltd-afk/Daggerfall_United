// NPC Minds - people walk where their day takes them. A known townsperson out in the street whose routine says "at the
// tavern", "at the temple", "home to sleep" or "building Rodore's smithy" finds a real path over the town's own walking
// grid (the one Daggerfall's street folk use) to that building's door or to the works, walks it, and goes in - or
// stays and works at the site. Everyone else keeps wandering as before. A few at a time, near the player only.
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Utility;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Utility;

namespace NpcMinds
{
    public static class NpcStreetPaths
    {
        // Reason: MaxExpand 8000 + List open.Contains hitch every ThinkEvery even while the player stands still.
        const int MaxWalkers = 4, MaxExpand = 1800, MaxPathTiles = 220;
        // Reason: workplace doors are often across town; 60 m left cooks with WorkKey never starting a work path (T2.04).
        const float Speed = 1.4f, ThinkEvery = 5f, ArriveMetres = 1.5f, MaxStartMetres = 60f, MaxWorkStartMetres = 220f;

        class Walk
        {
            public MobilePersonNPC Npc;
            public string Key, Goal;
            public bool IntoDoor;
            public List<Vector3> Path = new List<Vector3>();
            public int Next;
        }

        static readonly List<Walk> walks = new List<Walk>();
        static float nextThink;

        /// <summary>Every frame: walkers move along their paths; every few seconds, new ones may set off.</summary>
        public static void Tick()
        {
            if (!NpcEconomy.On || GameManager.IsGamePaused || GameManager.Instance.PlayerEnterExit.IsPlayerInside)
                return;
            try
            {
                Move(Time.deltaTime);
                if (Time.realtimeSinceStartup >= nextThink)
                {
                    nextThink = Time.realtimeSinceStartup + ThinkEvery;
                    Think();
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("NPC Minds paths: " + ex.Message);
                ReleaseAll();
            }
        }

        static void Think()
        {
            walks.RemoveAll(w => w.Npc == null || !w.Npc.gameObject.activeInHierarchy && !w.IntoDoor);
            DaggerfallLocation loc = GameManager.Instance.StreamingWorld.CurrentPlayerLocationObject;
            CityNavigation nav = loc != null ? loc.GetComponent<CityNavigation>() : null;
            if (nav == null)
                return;
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            foreach (Walk w in walks.ToArray())
            {
                // Reason: their day moved on (work ended, the site was finished) - they go back to wandering.
                NpcProfile p = NpcProfileStore.FindByKey(w.Key);
                if (p == null || Goal(p) != w.Goal)
                    Release(w);
            }
            if (walks.Count >= MaxWalkers)
                return;
            Vector3 player = GameManager.Instance.PlayerObject.transform.position;
            foreach (GameObject go in ActiveGameObjectDatabase.GetActiveCivilianMobileObjects())
            {
                if (walks.Count >= MaxWalkers)
                    return;
                MobilePersonNPC npc = go != null && go.activeInHierarchy ? go.GetComponent<MobilePersonNPC>() : null;
                if (npc == null || npc.IsGuard || npc.Motor == null || string.IsNullOrEmpty(npc.NameNPC) || NpcPartnerBody.IsBody(npc) || walks.Exists(x => x.Npc == npc))
                    continue;
                NpcProfile p = NpcProfileStore.FindByName(gps.CurrentRegionName, gps.CurrentLocation.Name, npc.NameNPC);
                if (p == null || !SocietySim.CanAct(p))
                    continue;
                string goal = Goal(p);
                if (goal.Length == 0)
                    continue;
                float reach = goal == "work" ? MaxWorkStartMetres : MaxStartMetres;
                if (Vector3.Distance(player, npc.Motor.transform.position) > reach)
                    continue;
                bool door;
                Vector3? target = Target(p, goal, loc, out door);
                if (!target.HasValue)
                {
                    // #region agent log
                    if (goal == "work")
                        NpcHandover.Dbg("H111", "work door missing", "{\"npc\":" + NpcHandover.Q(p.Name) +
                                        ",\"workKey\":" + p.WorkKey + ",\"job\":" + NpcHandover.Q(p.Occupation) + "}");
                    // #endregion
                    continue;
                }
                List<Vector3> path = FindPath(nav, npc.Motor.transform.position, target.Value);
                // Reason: WorkKey doors are sometimes off the walking grid; nearest trade door still reaches the workplace.
                if (path == null && goal == "work")
                {
                    DFLocation.BuildingTypes? kind = WorkDoorKind(p);
                    Vector3? alt = kind.HasValue ? Door(loc, 0, kind) : null;
                    if (alt.HasValue)
                    {
                        target = alt;
                        path = FindPath(nav, npc.Motor.transform.position, alt.Value);
                    }
                }
                // Reason: keep-improve-64 — per-walker Dbg on every path tick hitching while walking (F-hitch residual).
                if (path == null)
                    continue;
                npc.Motor.enabled = false;
                if (npc.Asset != null)
                    npc.Asset.IsIdle = false;
                walks.Add(new Walk { Npc = npc, Key = p.Key, Goal = goal, IntoDoor = door, Path = path });
            }
        }

        /// <summary>Where their schedule sends them: site/work/tavern/temple/home/square, from Activity+Place (T2.03).</summary>
        static string Goal(NpcProfile p)
        {
            return NpcSchedule.PathGoal(p);
        }

        static Vector3? Target(NpcProfile p, string goal, DaggerfallLocation loc, out bool door)
        {
            door = goal != "site" && goal != "square";
            switch (goal)
            {
                case "site":
                    TownSim ts = NpcSimStore.Town(p.Region, p.Town);
                    return NpcSites.SitePosition(ts.Projects.Find(x => x.Status == "building" && x.Workers.Contains(p.Key)));
                case "square":
                    RectOffset r = loc.LocationRect;
                    CityNavigation nav = loc.GetComponent<CityNavigation>();
                    return nav.WorldToScenePosition(new DaggerfallConnect.Utility.DFPosition((r.left + r.right) / 2, (r.top + r.bottom) / 2), true);
                case "home":
                    Project built = NpcProperty.BuiltHome(p);
                    if (built != null)
                        return NpcSites.DoorPosition(built) ?? NpcSites.SitePosition(built);
                    return Door(loc, p.HomeKey, null);
                case "tavern":
                    return Door(loc, 0, DFLocation.BuildingTypes.Tavern);
                case "work":
                    // Reason: someone who works in a shop the town built walks to that shop, not to the building its plan came from.
                    Project builtWork = NpcSiteDoors.BuiltOn(p, p.WorkKey, false);
                    if (builtWork != null && builtWork.Status == "done")
                    {
                        Vector3? atWork = NpcSites.DoorPosition(builtWork) ?? NpcSites.SitePosition(builtWork);
                        if (atWork.HasValue)
                            return atWork;
                    }
                    // Reason: prefer nearest trade door (same as tavern paths that already worked); WorkKey door can be off-grid.
                    DFLocation.BuildingTypes? kind = WorkDoorKind(p);
                    Vector3? byKind = kind.HasValue ? Door(loc, 0, kind) : null;
                    if (byKind.HasValue)
                        return byKind;
                    return Door(loc, NpcSiteDoors.WorkDoor(p), null);
                case "temple":
                    return Door(loc, 0, DFLocation.BuildingTypes.Temple);
                default:
                    return Door(loc, 0, DFLocation.BuildingTypes.Temple);
            }
        }

        /// <summary>Building kind for a workplace door when the stored WorkKey does not match a StaticDoor.</summary>
        static DFLocation.BuildingTypes? WorkDoorKind(NpcProfile p)
        {
            if (p == null)
                return null;
            switch (p.Occupation ?? "")
            {
                case "cook":
                case "innkeeper":
                    return DFLocation.BuildingTypes.Tavern;
                case "smith":
                    return DFLocation.BuildingTypes.Armorer;
                case "merchant":
                    return DFLocation.BuildingTypes.GeneralStore;
                case "weaver":
                case "tailor":
                    return DFLocation.BuildingTypes.ClothingStore;
                case "guild member":
                    return DFLocation.BuildingTypes.GuildHall;
                case "priest":
                    return DFLocation.BuildingTypes.Temple;
                case "alchemist":
                    return DFLocation.BuildingTypes.Alchemist;
                default:
                    return null;
            }
        }

        /// <summary>The door of this building (by key), or the nearest door of a building of this type.</summary>
        static Vector3? Door(DaggerfallLocation loc, int key, DFLocation.BuildingTypes? type)
        {
            BuildingDirectory dir = GameManager.Instance.StreamingWorld.GetCurrentBuildingDirectory();
            Vector3 player = GameManager.Instance.PlayerObject.transform.position;
            Vector3? best = null;
            float bestDist = float.MaxValue;
            foreach (DaggerfallStaticDoors c in loc.StaticDoorCollections)
            {
                if (c == null || c.Doors == null)
                    continue;
                for (int i = 0; i < c.Doors.Length; i++)
                {
                    StaticDoor d = c.Doors[i];
                    if (d.doorType != DoorTypes.Building)
                        continue;
                    BuildingSummary b;
                    bool match = key != 0 ? d.buildingKey == key
                               : dir != null && dir.GetBuildingSummary(d.buildingKey, out b) && type.HasValue && b.BuildingType == type.Value;
                    if (!match)
                        continue;
                    Vector3 at = c.GetDoorPosition(i);
                    float dist = Vector3.Distance(player, at);
                    if (dist < bestDist)
                    {
                        bestDist = dist;
                        best = at;
                    }
                }
            }
            return best;
        }

        /// <summary>A* over the town's walking grid (tiles the street folk may walk on), simplified into waypoints.</summary>
        static List<Vector3> FindPath(CityNavigation nav, Vector3 from, Vector3 to)
        {
            // Reason: known walkers often respawn a step off the nav grid; without snapping start, every work path was tiles=-1.
            DaggerfallConnect.Utility.DFPosition a = Walkable(nav, nav.WorldToNavGridPosition(nav.SceneToWorldPosition(from)));
            DaggerfallConnect.Utility.DFPosition b = Walkable(nav, nav.WorldToNavGridPosition(nav.SceneToWorldPosition(to)));
            if (a == null || b == null)
                return null;
            int w = nav.NavGridWidth;
            var cameFrom = new Dictionary<int, int>();
            var cost = new Dictionary<int, int>();
            var open = new List<int>();
            var inOpen = new HashSet<int>();
            int start = a.Y * w + a.X, goal = b.Y * w + b.X;
            cost[start] = 0;
            open.Add(start);
            inOpen.Add(start);
            int[] dx = { 1, -1, 0, 0 }, dy = { 0, 0, 1, -1 };
            int expanded = 0;
            while (open.Count > 0 && expanded++ < MaxExpand)
            {
                int bi = 0, bf = int.MaxValue;
                for (int i = 0; i < open.Count; i++)
                {
                    int n = open[i], f = cost[n] + Mathf.Abs(n % w - b.X) + Mathf.Abs(n / w - b.Y);
                    if (f < bf) { bf = f; bi = i; }
                }
                int cur = open[bi];
                open.RemoveAt(bi);
                inOpen.Remove(cur);
                if (cur == goal)
                    return Waypoints(nav, cameFrom, cur, w);
                for (int k = 0; k < 4; k++)
                {
                    int nx = cur % w + dx[k], ny = cur / w + dy[k];
                    int weight = nav.GetNavGridWeightLocal(nx, ny);
                    if (weight == 0 || NpcSites.Blocked(nx, ny))
                        continue;
                    // Reason: the grid's weight is how much folk like a tile (roads high) - prefer roads, avoid verges.
                    int next = ny * w + nx, c = cost[cur] + 1 + (15 - Mathf.Min(15, weight)) / 4;
                    int old;
                    if (cost.TryGetValue(next, out old) && old <= c)
                        continue;
                    cost[next] = c;
                    cameFrom[next] = cur;
                    if (inOpen.Add(next))
                        open.Add(next);
                }
            }
            return null;
        }

        static DaggerfallConnect.Utility.DFPosition Walkable(CityNavigation nav, DaggerfallConnect.Utility.DFPosition p)
        {
            for (int r = 0; r <= 6; r++)
                for (int x = p.X - r; x <= p.X + r; x++)
                    for (int y = p.Y - r; y <= p.Y + r; y++)
                        if (nav.GetNavGridWeightLocal(x, y) > 0 && !NpcSites.Blocked(x, y))
                            return new DaggerfallConnect.Utility.DFPosition(x, y);
            return null;
        }

        static List<Vector3> Waypoints(CityNavigation nav, Dictionary<int, int> cameFrom, int end, int w)
        {
            var tiles = new List<int> { end };
            int cur = end;
            while (cameFrom.TryGetValue(cur, out cur))
                tiles.Add(cur);
            tiles.Reverse();
            if (tiles.Count > MaxPathTiles)
                return null;
            var points = new List<Vector3>();
            // Reason: every tile is a waypoint - skipping one let a walker cut a corner straight through a wall.
            for (int i = 1; i < tiles.Count; i++)
                points.Add(nav.WorldToScenePosition(nav.NavGridToWorldPosition(new DaggerfallConnect.Utility.DFPosition(tiles[i] % w, tiles[i] / w)), true));
            return points;
        }

        static void Move(float dt)
        {
            foreach (Walk w in walks.ToArray())
            {
                if (w.Npc == null || w.Npc.Motor == null || !w.Npc.gameObject.activeInHierarchy)
                    continue;
                Transform t = w.Npc.Motor.transform;
                if (w.Next >= w.Path.Count)
                {
                    Arrive(w);
                    continue;
                }
                Vector3 target = w.Path[w.Next] + Vector3.up;
                Vector3 step = Vector3.MoveTowards(t.position, target, Speed * dt);
                t.position = step;
                if (Vector3.Distance(new Vector3(step.x, 0, step.z), new Vector3(target.x, 0, target.z)) < ArriveMetres * 0.3f)
                    w.Next++;
            }
        }

        static void Arrive(Walk w)
        {
            if (w.IntoDoor)
            {
                // #region agent log
                NpcHandover.Dbg("H111", "walker went inside", "{\"npc\":" + NpcHandover.Q(w.Npc.NameNPC) + ",\"goal\":" + NpcHandover.Q(w.Goal) + "}");
                // #endregion
                w.Npc.Motor.enabled = true;
                w.Npc.Motor.gameObject.SetActive(false);
                walks.Remove(w);
                return;
            }
            if (w.Npc.Asset != null && !w.Npc.Asset.IsIdle)
            {
                w.Npc.Asset.IsIdle = true;
                // #region agent log
                NpcHandover.Dbg("H111", "walker at work", "{\"npc\":" + NpcHandover.Q(w.Npc.NameNPC) + ",\"goal\":" + NpcHandover.Q(w.Goal) + "}");
                // #endregion
            }
        }

        static void Release(Walk w)
        {
            if (w.Npc != null && w.Npc.Motor != null)
            {
                w.Npc.Motor.enabled = true;
                w.Npc.Motor.InitMotor();
            }
            walks.Remove(w);
        }

        /// <summary>True when this walker is on one of our routes (it is steered, not left to the game).</summary>
        public static bool Steering(GameObject go)
        {
            return walks.Exists(w => w.Npc != null && (w.Npc.gameObject == go || w.Npc.Motor != null && w.Npc.Motor.gameObject == go));
        }

        public static void ReleaseAll()
        {
            foreach (Walk w in walks.ToArray())
                Release(w);
            walks.Clear();
        }
    }
}
