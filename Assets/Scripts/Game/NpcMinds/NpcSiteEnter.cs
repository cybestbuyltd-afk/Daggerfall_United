// NPC Minds - enter a finished town site through its borrowed door record.
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using FullSerializer;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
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
    public static class NpcSiteEnter
    {
        /// <summary>Just outside the door of a finished building nearest the player, or null.</summary>
        public static Vector3? DoorPosition(Project pr)
        {
            GameManager gm = GameManager.Instance;
            Vector3 from = gm != null && gm.PlayerObject != null ? gm.PlayerObject.transform.position : Vector3.zero;
            return DoorPosition(pr, from);
        }

        /// <summary>Just outside the door nearest <paramref name="from"/>, or null. A building can have two doors;
        /// the map mark and a walk to the door use this same choice.</summary>
        public static Vector3? DoorPosition(Project pr, Vector3 from)
        {
            GameObject go = NpcSites.Shown(pr);
            if (go == null)
                return null;
            DaggerfallStaticDoors d = go.GetComponent<DaggerfallStaticDoors>();
            if (d == null || d.Doors == null || d.Doors.Length == 0)
                return null;
            bool any = false;
            float best = 0f;
            Vector3 picked = Vector3.zero;
            foreach (StaticDoor one in d.Doors)
            {
                // Reason: the first door and the nearest door are different doors on some houses. Walking in
                // and the mark on the map have to be the same door.
                StaticDoor door = one;
                door.ownerPosition = go.transform.position;
                door.ownerRotation = go.transform.rotation;
                Vector3 at = DaggerfallStaticDoors.GetDoorPosition(door) + DaggerfallStaticDoors.GetDoorNormal(door) * 1.5f;
                float dist = (at - from).sqrMagnitude;
                if (!any || dist < best)
                {
                    any = true;
                    best = dist;
                    picked = at;
                }
            }
            return any ? (Vector3?)picked : null;
        }

        /// <summary>Test: stand at the door and enter (unique name applied). False when no doors on the site.</summary>
        public static bool TryEnter(Project pr)
        {
            GameObject go = NpcSites.Shown(pr);
            // Reason: F-house-sites — chord often runs before drip MaxNewPerTick shows the house → wentIn=False.
            if (go == null)
                go = EnsureShown(pr);
            if (go == null)
                return false;
            DaggerfallStaticDoors d = go.GetComponent<DaggerfallStaticDoors>();
            if (d == null || d.Doors == null || d.Doors.Length == 0)
                return false;
            StaticDoor door = d.Doors[0];
            PlayerEnterExit pee = GameManager.Instance.PlayerEnterExit;
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            if (pee == null || gps == null || pee.IsPlayerInside)
                return false;
            if (!string.IsNullOrEmpty(pr.Name))
                NpcSiteDoors.Mark(pr);
            PlayerGPS.DiscoveredBuilding db;
            int doorKey = NpcSiteDoors.KeyOf(pr);
            if (!gps.GetDiscoveredBuilding(doorKey, out db))
            {
                NpcSiteDoors.Mark(pr);
                if (!gps.GetDiscoveredBuilding(doorKey, out db))
                    return false;
            }
            if (!string.IsNullOrEmpty(pr.Name))
                db.displayName = pr.Name;
            pee.BuildingDiscoveryData = db;
            pee.IsPlayerInsideTavern = false;
            pee.IsPlayerInsideResidence = pr.Kind == "house" || pr.Kind == NpcPublicWorks.TownHouse;
            pee.IsPlayerInsideOpenShop = false;
            Vector3? outside = DoorPosition(pr);
            if (outside.HasValue)
                GameManager.Instance.PlayerObject.transform.position = outside.Value;
            pee.TransitionInterior(go.transform, door, true, false);
            return true;
        }

        /// <summary>Build one done enterable mesh now (bypasses sites drip budget).</summary>
        static GameObject EnsureShown(Project pr)
        {
            if (pr == null || pr.Status != "done" || pr.ModelId == 0)
                return null;
            DaggerfallLocation loc = GameManager.Instance.StreamingWorld.CurrentPlayerLocationObject;
            if (loc == null)
                return null;
            StaticBuilding template = new StaticBuilding();
            System.Collections.Generic.List<StaticDoor> doors = null;
            bool has = pr.TemplateKey != 0 &&
                       NpcSiteBuild.FindTemplate(loc, pr.TemplateKey, out template, out doors) &&
                       doors != null && doors.Count > 0;
            GameObject go = NpcSiteBuild.Build(pr, loc, has ? (StaticBuilding?)template : null, doors);
            if (go == null)
                return null;
            NpcSites.Remember(pr, go);
            CityNavigation nav = loc.GetComponent<CityNavigation>();
            if (nav != null && (pr.SiteX != 0 || pr.SiteY != 0) && go.transform.childCount > 0)
            {
                Vector3 ground = nav.WorldToScenePosition(
                    new DaggerfallConnect.Utility.DFPosition(pr.SiteX, pr.SiteY), true);
                go.transform.position = ground - go.transform.GetChild(0).localPosition;
            }
            return go;
        }
    }
}
