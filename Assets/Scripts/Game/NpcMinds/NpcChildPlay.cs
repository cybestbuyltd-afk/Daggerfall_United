// NPC Minds - children at play (Request M). At the hours a child's day says "play" they are really out of the house:
// their own picture stands in the street by their home door, and they can be talked to like anyone. The same child
// is then not in the house (WorldPresence takes the game's stock child away for those hours), and is home again later.
// Babies are never shown: Daggerfall has no picture of one, and no stand-in body is invented for them.
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcChildPlay
    {
        const int MaxBodies = 6, Scene = -4;
        const float ThinkInterval = 2f, ShowRange = 70f, KeepRange = 90f;

        static readonly List<NpcBody> bodies = new List<NpcBody>();
        static float nextThink;

        /// <summary>True while this child's day has them playing out of doors.</summary>
        public static bool AtPlay(NpcProfile p)
        {
            if (!NpcLifeStage.IsChild(p) || NpcLifeStage.IsBaby(p) || p.Status != "home")
                return false;
            string act = NpcSimStore.Life(p).Activity ?? "";
            if (act.Length > 0)
                return act == "play";
            int hour = NpcRoutine.Hour();
            return hour >= 11 && hour < 16;
        }

        /// <summary>The children shown out of doors right now (for the checks and the log).</summary>
        public static List<string> Out()
        {
            var names = new List<string>();
            foreach (NpcBody b in bodies)
                if (b.Shown && b.Key != null)
                    names.Add(b.Key);
            return names;
        }

        public static void Reset()
        {
            foreach (NpcBody b in bodies)
                b.Hide();
            nextThink = 0f;
        }

        /// <summary>Every two seconds: the children at play whose door is near stand outside it; the others are taken in.</summary>
        public static void Tick()
        {
            if (GameManager.IsGamePaused || GameManager.Instance.PlayerObject == null || Time.realtimeSinceStartup < nextThink)
                return;
            nextThink = Time.realtimeSinceStartup + ThinkInterval;
            GameManager gm = GameManager.Instance;
            var wanted = new List<NpcProfile>();
            var spots = new List<Vector3>();
            if (NpcMindsConfig.Settings.SocietySim && gm.PlayerGPS.CurrentLocation.Loaded && !gm.PlayerEnterExit.IsPlayerInside)
            {
                Vector3 at = gm.PlayerObject.transform.position;
                // Reason: the town's doors are gathered once per look, not once per child.
                DaggerfallLocation loc = gm.StreamingWorld.CurrentPlayerLocationObject;
                DaggerfallStaticDoors[] collections = loc != null ? loc.StaticDoorCollections : null;
                foreach (NpcProfile p in NpcProfileStore.AllInTown(gm.PlayerGPS.CurrentRegionName, gm.PlayerGPS.CurrentLocation.Name))
                {
                    if (wanted.Count >= MaxBodies)
                        break;
                    Vector3 spot;
                    if (!AtPlay(p) || !NpcLook.CanShow(p) || !Spot(p, collections, out spot))
                        continue;
                    bool shown = bodies.Exists(b => b.Shown && b.Key == p.Key);
                    if (Vector3.Distance(spot, at) > (shown ? KeepRange : ShowRange))
                        continue;
                    wanted.Add(p);
                    spots.Add(spot);
                }
            }
            foreach (NpcBody b in bodies)
                if (b.Shown && !wanted.Exists(p => p.Key == b.Key))
                    b.Hide();
            for (int i = 0; i < wanted.Count; i++)
            {
                NpcProfile p = wanted[i];
                if (bodies.Exists(b => b.Shown && b.Key == p.Key))
                    continue;
                NpcBody free = bodies.Find(b => !b.Shown);
                if (free == null)
                {
                    free = new NpcBody();
                    bodies.Add(free);
                }
                if (!free.Ensure())
                    continue;
                free.ShowAt(p, Scene, spots[i]);
                Debug.Log("NPC Minds: " + p.Name + " (" + p.Age + ") is out at play by the door of " + p.HomeName + " - " + NpcLook.Sig(p) + ".");
            }
        }

        /// <summary>For the checks: every condition that decides whether this child stands outside right now.</summary>
        public static string Why(NpcProfile p)
        {
            GameManager gm = GameManager.Instance;
            DaggerfallLocation loc = gm.StreamingWorld.CurrentPlayerLocationObject;
            Vector3 spot = Vector3.zero;
            bool door = loc != null && Spot(p, loc.StaticDoorCollections, out spot);
            int up = bodies.FindAll(b => b.Shown).Count;
            return "status " + p.Status + ", day says '" + (NpcSimStore.Life(p).Activity ?? "") + "', at play=" + AtPlay(p) + ", may be shown=" +
                   NpcLook.CanShow(p) + ", their door stands=" + door +
                   (door ? ", their place by it is " + (int)Vector3.Distance(spot, gm.PlayerObject.transform.position) + " m from the player" : "") +
                   ", children out now=" + up + " of " + MaxBodies + ", player in the street=" + !gm.PlayerEnterExit.IsPlayerInside +
                   ", game paused=" + GameManager.IsGamePaused + ", the town lives=" + NpcMindsConfig.Settings.SocietySim;
        }

        /// <summary>The home a child plays in front of: where they live, else the house the game drew them in.</summary>
        public static int HomeOf(NpcProfile p)
        {
            if (p.HomeKey != 0)
                return p.HomeKey;
            string[] parts = p.Key.Split('|');
            int key;
            return parts.Length == 4 && int.TryParse(parts[2], out key) ? key : 0;
        }

        /// <summary>The house the town built that this child lives in, or null when they live in one of the game's own.</summary>
        public static Project BuiltHome(NpcProfile p)
        {
            TownSim ts = NpcSimStore.Town(p.Region, p.Town);
            string id = NpcHouseholds.HomeId(p, ts);
            int n;
            if (ts == null || ts.Projects == null || !id.StartsWith("site:") || !int.TryParse(id.Substring(5), out n))
                return null;
            return ts.Projects.Find(x => x != null && x.Id == n);
        }

        /// <summary>The child's own front door in the world: where it is and which way is out. False when it does not stand.</summary>
        public static bool Door(NpcProfile p, DaggerfallStaticDoors[] collections, out Vector3 door, out Vector3 outward)
        {
            door = outward = Vector3.zero;
            int home = HomeOf(p);
            if (home == 0)
                return false;
            // Reason: a house the town built stands on a borrowed plan - the family's key is the plan's, which is also
            // the key of the building the plan came from. The children play at their own door, not at that one.
            Project site = BuiltHome(p);
            if (site != null)
            {
                GameObject mesh = NpcSites.Shown(site);
                DaggerfallStaticDoors own = mesh != null ? mesh.GetComponent<DaggerfallStaticDoors>() : null;
                if (own != null && own.Doors != null && own.Doors.Length > 0)
                {
                    StaticDoor d = own.Doors[0];
                    d.ownerPosition = mesh.transform.position;
                    d.ownerRotation = mesh.transform.rotation;
                    door = DaggerfallStaticDoors.GetDoorPosition(d);
                    outward = DaggerfallStaticDoors.GetDoorNormal(d);
                    return true;
                }
                // Reason: until their own house stands they have no door of their own; the door that carries the same
                // key belongs to the house the plan was borrowed from - another family's.
                return false;
            }
            if (collections == null)
                return false;
            foreach (DaggerfallStaticDoors collection in collections)
            {
                if (collection == null || collection.Doors == null)
                    continue;
                Transform t = collection.transform;
                foreach (StaticDoor d in collection.Doors)
                {
                    if (d.buildingKey != home || d.doorType != DoorTypes.Building)
                        continue;
                    // Reason: doors read from a collection have no owner position; the collection's transform places them.
                    door = t.rotation * d.buildingMatrix.MultiplyPoint3x4(d.centre) + t.position;
                    outward = t.rotation * d.buildingMatrix.MultiplyVector(d.normal);
                    return true;
                }
            }
            return false;
        }

        /// <summary>A spot in the street a few steps out from the child's own door, the same for the same child all day.</summary>
        static bool Spot(NpcProfile p, DaggerfallStaticDoors[] collections, out Vector3 spot)
        {
            spot = Vector3.zero;
            Vector3 door, outward;
            if (!Door(p, collections, out door, out outward))
                return false;
            outward.y = 0f;
            if (outward.sqrMagnitude < 0.01f)
                return false;
            outward.Normalize();
            int h = NpcLook.FlatHash(p) + NpcWorldStore.Today();
            Vector3 side = Vector3.Cross(Vector3.up, outward);
            spot = door + outward * (3f + h % 3) + side * (h / 7 % 5 - 2);
            return true;
        }
    }
}
