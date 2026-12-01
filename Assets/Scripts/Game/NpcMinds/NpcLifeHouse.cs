// NPC Minds - which house the family of the "-npclife" checks lives in (Request M). Two kinds are asked for, never
// left to chance: a house of the game's own (the default) and a house the town built ("-builthouse"). The two differ
// in every key that matters: a built house stands on a borrowed plan, its family carries the plan's key and the
// house's name, its door carries a key of its own - and the house the plan was borrowed from stands elsewhere.
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcLifeHouse
    {
        const float OwnRange = 60f, WalkTo = 40f, Stand = 10f;

        /// <summary>The house the town built that the check family lives in; null when they live in one of the game's own.</summary>
        public static Project Site;
        /// <summary>Why no house was found, or what was done to reach one.</summary>
        public static string Why = "";

        /// <summary>True when this person lives in the check's house (and not in the other house that shares its plan).</summary>
        public static bool Lives(NpcProfile p, int doorKey)
        {
            Project theirs = NpcChildPlay.BuiltHome(p);
            return Site != null ? theirs == Site : theirs == null && p.HomeKey == doorKey;
        }

        /// <summary>What the town's own children (not the ones made for the check) are doing this minute, and whether
        /// what stands in the street agrees with it: out when their day says play and their door is near, and only then.</summary>
        public static string TownChildren(string region, string town, out bool ok)
        {
            GameManager gm = GameManager.Instance;
            DaggerfallLocation loc = gm.StreamingWorld.CurrentPlayerLocationObject;
            DaggerfallStaticDoors[] collections = loc != null ? loc.StaticDoorCollections : null;
            Vector3 at = gm.PlayerObject.transform.position;
            List<string> outNow = NpcChildPlay.Out();
            var told = new List<string>();
            int wrong = 0, children = 0;
            foreach (NpcProfile p in NpcProfileStore.AllInTown(region, town))
            {
                if (!NpcLifeStage.IsChild(p) || p.Status == "dead" || p.Name.StartsWith("Check "))
                    continue;
                children++;
                NpcLook.Ensure(p);      // the look they would be shown with (written once; the same on every run)
                Vector3 door, outward;
                bool has = NpcChildPlay.Door(p, collections, out door, out outward);
                bool play = NpcChildPlay.AtPlay(p), shown = outNow.Contains(p.Key);
                // Reason: six children at most are put up at once, and only near the player - as in play.
                if (play && has && Vector3.Distance(door, at) <= 60f && NpcLook.CanShow(p) && !shown && outNow.Count < 6)
                    wrong++;
                if (shown && (!play || NpcLifeStage.IsBaby(p)))
                    wrong++;
                if (told.Count < 8)
                    told.Add(p.Name + " (" + p.Age + ", " + NpcLifeStage.Name(p) + ", " + NpcLook.Sig(p) + "): status " + p.Status + ", day says '" +
                             (NpcSimStore.Life(p).Activity ?? "") + "', " +
                             (has ? "their door stands " + (int)Vector3.Distance(door, at) + " m away" : "no door of theirs stands here (home " + p.HomeKey + " '" + p.HomeName + "')") +
                             ", out at play now=" + shown);
            }
            ok = wrong == 0;
            return children + " children of the town's own, " + wrong + " shown wrongly" + (told.Count > 0 ? ": " + string.Join("; ", told.ToArray()) : "");
        }

        /// <summary>Puts the player ten metres out from a door, on the ground, and says so. For the checks only.</summary>
        public static string StandBefore(Vector3 door, Vector3 outward)
        {
            outward.y = 0f;
            outward = outward.sqrMagnitude < 0.01f ? Vector3.forward : outward.normalized;
            GameManager gm = GameManager.Instance;
            gm.PlayerObject.transform.position = door + outward * Stand + Vector3.up * 0.5f;
            // Reason: a door at the edge of town can face rising ground - a player put under it falls out of the
            // world and is then nowhere near the door. The game's own helper sets them on what lies below.
            bool onGround = gm.PlayerMotor.FixStanding(6f, 6f);
            return "the player was put " + (int)Stand + " m in front of the door (set on the ground=" + onGround + ")";
        }

        /// <summary>The nearest house of the asked kind: the key on its door, where the door is, how far.</summary>
        public static bool Pick(bool built, DaggerfallLocation loc, TownSim ts, out int key, out Vector3 door, out float far)
        {
            Site = null;
            Why = "";
            key = 0;
            door = Vector3.zero;
            far = float.MaxValue;
            if (loc == null)
            {
                Why = "no town is loaded around the player";
                return false;
            }
            Vector3 at = GameManager.Instance.PlayerObject.transform.position;
            return built ? Built(ts, at, out key, out door, out far) : Own(loc, at, out key, out door, out far);
        }

        static bool Own(DaggerfallLocation loc, Vector3 at, out int key, out Vector3 door, out float far)
        {
            key = 0;
            door = Vector3.zero;
            far = OwnRange;
            foreach (DaggerfallStaticDoors collection in loc.StaticDoorCollections)
            {
                if (collection == null || collection.Doors == null)
                    continue;
                foreach (StaticDoor d in collection.Doors)
                {
                    if (d.doorType != DoorTypes.Building || NpcSiteDoors.IsSiteKey(d.buildingKey) || !NpcSiteDoors.IsResidence(d.buildingKey))
                        continue;
                    Vector3 pos = collection.transform.rotation * d.buildingMatrix.MultiplyPoint3x4(d.centre) + collection.transform.position;
                    float dist = Vector3.Distance(pos, at);
                    if (dist < far)
                    {
                        far = dist;
                        key = d.buildingKey;
                        door = pos;
                    }
                }
            }
            if (key == 0)
                Why = "the save must stand within sixty metres of a house door of the game's own";
            return key != 0;
        }

        static bool Built(TownSim ts, Vector3 at, out int key, out Vector3 door, out float far)
        {
            key = 0;
            door = Vector3.zero;
            far = float.MaxValue;
            int houses = 0, standing = 0;
            Vector3 outward = Vector3.forward;
            if (ts != null && ts.Projects != null)
                foreach (Project pr in ts.Projects)
                {
                    if (pr == null || pr.Status != "done" || (pr.Kind != "house" && pr.Kind != NpcPublicWorks.TownHouse))
                        continue;
                    houses++;
                    GameObject go = NpcSites.Shown(pr);
                    DaggerfallStaticDoors own = go != null ? go.GetComponent<DaggerfallStaticDoors>() : null;
                    if (own == null || own.Doors == null || own.Doors.Length == 0)
                        continue;
                    standing++;
                    StaticDoor d = own.Doors[0];
                    Vector3 pos = go.transform.rotation * d.buildingMatrix.MultiplyPoint3x4(d.centre) + go.transform.position;
                    float dist = Vector3.Distance(pos, at);
                    if (dist >= far)
                        continue;
                    far = dist;
                    key = d.buildingKey;
                    door = pos;
                    Site = pr;
                    outward = go.transform.rotation * d.buildingMatrix.MultiplyVector(d.normal);
                }
            if (Site == null)
            {
                Why = "no house the town built stands with a door here (built houses on record: " + houses + ", standing with a door: " + standing + ")";
                return false;
            }
            Why = "'" + Site.Name + "', " + (int)far + " m from where the save stands (" + standing + " of " + houses + " built houses stand with a door)";
            if (far > WalkTo)
            {
                // Reason: children at play are only shown near the player (as in play); the check walks up to the
                // house instead of asking for a save that happens to stand next to one. A test window never saves.
                Why += "; " + StandBefore(door, outward);
                far = Stand;
            }
            return true;
        }
    }
}
