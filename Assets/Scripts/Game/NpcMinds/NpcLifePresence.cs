// NPC Minds - one "-npclife" check inside a house: the door and the people in the room agree,
// and closing a talk does not remove the person.
// Reason: the door said "no one home" while a resident was standing there, and they vanished when the
// talk closed. The schedule hid them a moment later. Nothing of the check stays.
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcLifePresence
    {
        const string What = "the door and the person inside agree, and a talk leaves them in the room";

        public static void Check()
        {
            PlayerEnterExit pee = GameManager.Instance != null ? GameManager.Instance.PlayerEnterExit : null;
            NpcProfile who = null;
            StaticNPC face = null;
            string wasAct = null, wasStatus = null, hadName = null;
            int hadHome = -1;
            bool made = false, wasActive = true, wasProtected = false;
            try
            {
                if (pee == null || !pee.IsPlayerInsideBuilding || pee.Interior == null)
                {
                    NpcLifeLive.Check(What, false, "asked while standing in the street");
                    return;
                }
                int key = pee.BuildingDiscoveryData.buildingKey;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(NpcLifeLive.region, NpcLifeLive.town);
                bool someone = false;
                if (folk != null)
                    foreach (NpcProfile p in folk)
                        if (p != null && p.Status != "dead" && p.Status != "exiled" &&
                            NpcSiteDoors.LivesHere(p, key) && NpcFamilyLife.OughtToBeHome(p))
                            someone = true;
                bool door = NpcEmptyHomeDoor.AnyoneHome(key) == someone;
                foreach (StaticNPC n in pee.Interior.GetComponentsInChildren<StaticNPC>(true))
                {
                    if (n == null || n.IsChildNPC)
                        continue;
                    face = n;
                    break;
                }
                if (face == null)
                {
                    NpcLifeLive.Check(What, door, "door matches who is home (" + door + "); this house has no grown standing picture, so a talk was not opened");
                    return;
                }
                who = NpcProfileStore.FindByKey(NpcTarget.KeyOf(face));
                wasActive = face.gameObject.activeSelf;
                if (who == null)
                {
                    made = true;
                    who = NpcProfileStore.GetOrCreate(new NpcTarget
                    {
                        Key = NpcTarget.KeyOf(face), Name = face.name, Race = "Breton", Gender = "Female",
                        Role = "Townsperson", Town = NpcLifeLive.town, Region = NpcLifeLive.region, Place = NpcLifeLive.town
                    });
                }
                hadHome = who.HomeKey;
                hadName = who.HomeName ?? "";
                wasStatus = who.Status;
                wasProtected = who.Protected;
                LifeState life = NpcSimStore.Life(who);
                wasAct = life.Activity;
                who.Status = "home";
                who.Protected = false;
                who.HomeKey = key;
                who.HomeName = "the house of this check";
                if (who.Occupation == "child")
                    who.Occupation = "worker";
                life.Activity = "work";
                WorldPresence.HideHere(pee.Interior.transform);
                bool sentOut = !face.gameObject.activeSelf;
                face.gameObject.SetActive(true);
                WorldPresence.Stay(who);
                WorldPresence.HideHere(pee.Interior.transform);
                bool stayed = face.gameObject.activeSelf;
                WorldPresence.Stay(null);
                who.HomeKey = hadHome;
                who.HomeName = hadName;
                who.Protected = wasProtected;
                who.Status = made ? "exiled" : wasStatus;
                life.Activity = wasAct;
                hadHome = -1;
                wasAct = null;
                wasStatus = null;
                WorldPresence.Release(face);
                face.gameObject.SetActive(wasActive);
                bool ok = door && sentOut && stayed;
                NpcLifeLive.Check(What, ok, (string.IsNullOrEmpty(who.Name) ? "the resident" : who.Name) +
                    ": door matches who is home (" + door + "); sent out of the room while away (" + sentOut +
                    "); stays after a talk (" + stayed + ")");
            }
            catch (System.Exception ex)
            {
                NpcLifeLive.Check(What, false, ex.ToString());
            }
            if (who != null && hadHome >= 0)
            {
                who.HomeKey = hadHome;
                who.HomeName = hadName ?? "";
                who.Protected = wasProtected;
                if (face != null)
                {
                    WorldPresence.Release(face);
                    face.gameObject.SetActive(wasActive);
                }
            }
            if (who != null && wasStatus != null)
                who.Status = made ? "exiled" : wasStatus;
            if (who != null && wasAct != null)
                NpcSimStore.Life(who).Activity = wasAct;
            WorldPresence.Stay(null);
        }
    }
}
