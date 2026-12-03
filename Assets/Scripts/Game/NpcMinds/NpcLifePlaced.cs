// NPC Minds - two "-npclife" checks on the children the game itself places in a town's houses: they are townspeople
// before anyone has spoken to them, and the figure standing in their house is that very person - in at the hours of
// home, out of it at the hour of play. Nothing is made for the check; the town's own children are looked at.
using System;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcLifePlaced
    {
        const string Known = "the children the game places in the town's houses are townspeople before anyone speaks to them";
        const string Home = "a child the game placed is the figure standing in their house, and is out of it at the hour of play";

        static NpcProfile child;
        static StaticNPC face;
        static int house;
        static bool stands, same, picture, outAtNoon;
        static string seen = "";

        /// <summary>From the street: every child of the layout against the town's own records.</summary>
        public static void CheckKnown()
        {
            try
            {
                GameManager gm = GameManager.Instance;
                string region = NpcLifeLive.region, town = NpcLifeLive.town;
                BuildingDirectory dir = gm.StreamingWorld.GetCurrentBuildingDirectory();
                // Reason: a second look at the same town must find nobody new - a child is made a person once.
                int again = NpcTownChildren.Register(region, town, dir);
                int placed = 0, known = 0, grown = 0, pictured = 0;
                string missing = "", example = "";
                for (var type = DFLocation.BuildingTypes.House1; type <= DFLocation.BuildingTypes.House6; type++)
                    foreach (BuildingSummary b in dir.GetBuildingsOfType(type))
                    {
                        DFLocation where;
                        DFBlock.RmbBlockPeopleRecord[] people = NpcLookLayout.PeopleOf(region, town, b.buildingKey, out where);
                        if (people == null)
                            continue;
                        foreach (DFBlock.RmbBlockPeopleRecord o in people)
                        {
                            if (!NpcTownChildren.IsChild(o))
                                continue;
                            placed++;
                            int seed;
                            string key = NpcTownChildren.KeyOf(region, town, b.buildingKey, o, where.LocationIndex, out seed);
                            NpcProfile p = NpcProfileStore.FindByKey(key);
                            if (p == null)
                            {
                                if (missing == "")
                                    missing = "; NOT known: " + key;
                                continue;
                            }
                            known++;
                            if (!NpcLifeStage.IsChild(p))
                            {
                                grown++;
                                continue;
                            }
                            if (p.FlatArchive == o.TextureArchive && p.FlatRecord == o.TextureRecord)
                                pictured++;
                            if (example == "")
                                example = "; for one: " + p.Name + " (" + p.Age + "), " + NpcLook.Sig(p) + ", house " + b.buildingKey;
                        }
                    }
                bool ok = placed > 0 && again == 0 && known == placed && pictured == known - grown;
                NpcLifeLive.Check(Known, ok, "the layout places " + placed + " in the houses of " + town + "; townspeople: " + known + " (" + grown +
                                  " grown since); with the layout's own child picture: " + pictured + "; a second look made " + again + " new" + example + missing);
            }
            catch (Exception ex)
            {
                NpcLifeLive.Check(Known, false, ex.ToString());
            }
        }

        /// <summary>Step 1: nine in the morning by the town's own rule, and in by the door of the nearest such child's house.</summary>
        public static bool Enter()
        {
            child = null;
            face = null;
            house = 0;
            try
            {
                GameManager gm = GameManager.Instance;
                DaggerfallLocation loc = gm.StreamingWorld.CurrentPlayerLocationObject;
                if (loc == null || gm.PlayerEnterExit.IsPlayerInside)
                {
                    NpcLifeLive.Say("the check in the house of a child the game placed was NOT RUN - the player does not stand in the street");
                    return false;
                }
                Vector3 at = gm.PlayerObject.transform.position;
                DaggerfallStaticDoors owner = null;
                StaticDoor door = new StaticDoor();
                float best = float.MaxValue;
                foreach (NpcProfile p in NpcProfileStore.AllInTown(NpcLifeLive.region, NpcLifeLive.town))
                {
                    int building;
                    string place;
                    if (!NpcLifeStage.IsChild(p) || NpcLifeStage.IsBaby(p) || p.Status != "home" || p.StoryPerson ||
                        !NpcLookLayout.OfLayout(p, out building, out place) || !NpcSiteDoors.IsResidence(building) ||
                        (p.HomeKey != 0 && p.HomeKey != building))
                        continue;
                    foreach (DaggerfallStaticDoors collection in loc.StaticDoorCollections)
                    {
                        if (collection == null || collection.Doors == null)
                            continue;
                        foreach (StaticDoor d in collection.Doors)
                        {
                            if (d.buildingKey != building || d.doorType != DoorTypes.Building)
                                continue;
                            Vector3 pos = collection.transform.rotation * d.buildingMatrix.MultiplyPoint3x4(d.centre) + collection.transform.position;
                            if (Vector3.Distance(pos, at) >= best)
                                continue;
                            best = Vector3.Distance(pos, at);
                            owner = collection;
                            door = d;
                            child = p;
                            house = building;
                        }
                    }
                }
                PlayerGPS.DiscoveredBuilding db;
                if (child == null)
                {
                    NpcLifeLive.Say("the check in the house of a child the game placed was NOT RUN - no such child's door stands here");
                    return false;
                }
                // Reason: nothing is set by hand - the town's own rule for the hour decides where the child is.
                NpcLifeLive.SetClock(9, 0);
                NpcSchedule.Apply(child, NpcSimStore.Life(child), NpcSimStore.Town(NpcLifeLive.region, NpcLifeLive.town), 9);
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
                NpcLifeLive.Check(Home, false, ex.ToString());
                return false;
            }
        }

        /// <summary>Step 2, seconds later: who stands in the house at nine; then noon by the town's own rule.</summary>
        public static void AtHome()
        {
            try
            {
                PlayerEnterExit pee = GameManager.Instance.PlayerEnterExit;
                DaggerfallInterior interior = pee.Interior;
                if (interior != null)
                    foreach (StaticNPC n in interior.GetComponentsInChildren<StaticNPC>(true))
                        if (n != null && !NpcBody.IsFlatBody(n) && NpcTarget.KeyOf(n) == child.Key)
                        {
                            face = n;
                            break;
                        }
                stands = face != null && face.gameObject.activeInHierarchy;
                NpcTarget t = face != null ? NpcTarget.FromStatic(face) : null;
                same = t != null && face.IsChildNPC && t.Key == child.Key && t.Name == child.Name && t.Role == "Child";
                Billboard b = face != null ? face.GetComponent<Billboard>() : null;
                picture = b != null && b.Summary.Archive == child.FlatArchive && b.Summary.Record == child.FlatRecord;
                seen = face == null ? "no figure of theirs is in the house" : "the figure is named '" + face.DisplayName + "', drawn as " +
                       (b != null ? b.Summary.Archive + "_" + b.Summary.Record : "nothing");
                TownSim ts = NpcSimStore.Town(NpcLifeLive.region, NpcLifeLive.town);
                NpcLifeLive.SetClock(12, 0);
                NpcSchedule.Apply(child, NpcSimStore.Life(child), ts, 12);
                if (interior != null)
                    WorldPresence.HideHere(interior.transform);
                outAtNoon = face != null && !face.gameObject.activeSelf && NpcChildPlay.AtPlay(child);
                // Reason: the evening of the other checks; the town's own scan puts the child back in the room.
                NpcLifeLive.SetClock(18, 0);
                NpcSchedule.Apply(child, NpcSimStore.Life(child), ts, 18);
            }
            catch (Exception ex)
            {
                NpcLifeLive.Check(Home, false, ex.ToString());
                child = null;
            }
        }

        /// <summary>Step 3, seconds later: home again by the evening.</summary>
        public static void BackIn()
        {
            if (child == null)
                return;
            try
            {
                bool back = face != null && face.gameObject.activeInHierarchy;
                bool ok = stands && same && picture && outAtNoon && back;
                NpcLifeLive.Check(Home, ok, child.Name + " (" + child.Age + "), on record: " + NpcLook.Sig(child) + ", house " + house + "; at nine: " + seen +
                                  " (stands=" + stands + ", the same person=" + same + ", their own picture=" + picture + "); at noon out of the house=" +
                                  outAtNoon + "; in again by the evening=" + back);
            }
            catch (Exception ex)
            {
                NpcLifeLive.Check(Home, false, ex.ToString());
            }
        }
    }
}
