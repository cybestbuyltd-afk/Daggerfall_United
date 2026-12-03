// NPC Minds - one more "-npclife" check in the world: a grown person the game places in a house, who has no shop,
// hall or employer to go to, stands in that house in the working hours of the day (D33). Nothing is made for the
// check; one of the town's own people is looked at, by the town's own rule for the hour.
// Reason: the day they were given a record they were sent "to work" with nowhere to be shown, and every house stood
// empty in the day (user report, Dec 2 2026). No check looked at a grown person at home in the morning.
using System;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcLifeKeepsHouse
    {
        const string What = "a grown person of a house with nowhere to work stands in their house in the working day";
        const int Morning = 9;   // Reason: inside the working hours and before a feast day's gathering starts at ten

        static NpcProfile person;
        static int house, keepers, atHome;

        /// <summary>Step 1: nine in the morning by the town's own rule, and in by the nearest such person's door.</summary>
        public static bool Enter()
        {
            person = null;
            house = keepers = atHome = 0;
            try
            {
                GameManager gm = GameManager.Instance;
                DaggerfallLocation loc = gm.StreamingWorld.CurrentPlayerLocationObject;
                if (loc == null || gm.PlayerEnterExit.IsPlayerInside)
                {
                    NpcLifeLive.Say("the check of a grown person at home in the day was NOT RUN - the player does not stand in the street");
                    return false;
                }
                Vector3 at = gm.PlayerObject.transform.position;
                DaggerfallStaticDoors owner = null;
                StaticDoor door = new StaticDoor();
                float best = float.MaxValue;
                foreach (NpcProfile p in NpcProfileStore.AllInTown(NpcLifeLive.region, NpcLifeLive.town))
                {
                    if (p.Status != "home" || p.StoryPerson || !NpcTownCensus.Placed(p) || !NpcTownCensus.KeepsHouse(p) ||
                        !NpcSiteDoors.IsResidence(p.HomeKey))
                        continue;
                    // Reason: the whole town is counted by the same rule the room is then looked at with.
                    keepers++;
                    if (NpcRoutine.Usual(p, Morning) == NpcRoutine.Home)
                        atHome++;
                    foreach (DaggerfallStaticDoors collection in loc.StaticDoorCollections)
                    {
                        if (collection == null || collection.Doors == null)
                            continue;
                        foreach (StaticDoor d in collection.Doors)
                        {
                            if (d.buildingKey != p.HomeKey || d.doorType != DoorTypes.Building)
                                continue;
                            Vector3 pos = collection.transform.rotation * d.buildingMatrix.MultiplyPoint3x4(d.centre) + collection.transform.position;
                            if (Vector3.Distance(pos, at) >= best)
                                continue;
                            best = Vector3.Distance(pos, at);
                            owner = collection;
                            door = d;
                            person = p;
                            house = p.HomeKey;
                        }
                    }
                }
                if (person == null)
                {
                    NpcLifeLive.Say("the check of a grown person at home in the day was NOT RUN - no such person's door stands here (" +
                                    keepers + " such people in town)");
                    return false;
                }
                NpcLifeLive.SetClock(Morning, 0);
                NpcSchedule.Apply(person, NpcSimStore.Life(person), NpcSimStore.Town(NpcLifeLive.region, NpcLifeLive.town), Morning);
                PlayerGPS.DiscoveredBuilding db;
                gm.PlayerGPS.DiscoverBuilding(door.buildingKey);
                if (!gm.PlayerGPS.GetDiscoveredBuilding(door.buildingKey, out db))
                    return false;
                gm.PlayerEnterExit.BuildingDiscoveryData = db;
                gm.PlayerEnterExit.IsPlayerInsideOpenShop = false;
                gm.PlayerEnterExit.IsPlayerInsideTavern = false;
                gm.PlayerEnterExit.IsPlayerInsideResidence = true;
                gm.PlayerEnterExit.TransitionInterior(owner.transform, door, true, false);
                return true;
            }
            catch (Exception ex)
            {
                NpcLifeLive.Check(What, false, ex.ToString());
                return false;
            }
        }

        /// <summary>Step 2, seconds later: is their own figure standing in the room, and does the record say home.</summary>
        public static void Check()
        {
            if (person == null)
                return;
            try
            {
                PlayerEnterExit pee = GameManager.Instance.PlayerEnterExit;
                DaggerfallInterior interior = pee.Interior;
                StaticNPC face = null;
                if (interior != null)
                    foreach (StaticNPC n in interior.GetComponentsInChildren<StaticNPC>(true))
                        if (n != null && !NpcBody.IsFlatBody(n) && NpcTarget.KeyOf(n) == person.Key)
                        {
                            face = n;
                            break;
                        }
                bool inside = pee.IsPlayerInsideBuilding && pee.BuildingDiscoveryData.buildingKey == house;
                bool stands = face != null && face.gameObject.activeInHierarchy;
                LifeState l = NpcSimStore.Life(person);
                bool home = NpcFamilyLife.OughtToBeHome(person);
                bool ok = inside && stands && home && keepers > 0 && atHome == keepers;
                NpcLifeLive.Check(What, ok, person.Name + " (" + person.Age + ", " + person.Occupation + "), house " + house + ", at " +
                                  Morning + ":00: in that house=" + inside + ", their own figure " +
                                  (face == null ? "is not in the house" : "'" + face.DisplayName + "' stands=" + stands) +
                                  ", the record says '" + l.Activity + "' / '" + l.Doing + "' (ought to be home=" + home + "); in the whole town " +
                                  atHome + " of " + keepers + " such people are at home at that hour");
                // Reason: the evening of the other checks.
                NpcLifeLive.SetClock(18, 0);
                NpcSchedule.Apply(person, l, NpcSimStore.Town(NpcLifeLive.region, NpcLifeLive.town), 18);
            }
            catch (Exception ex)
            {
                NpcLifeLive.Check(What, false, ex.ToString());
            }
        }
    }
}
