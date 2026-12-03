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
            string wasAct = null, wasStatus = null, hadName = null, hadPlace = null;
            int hadHome = -1, hadRefuse = -1;
            bool made = false, wasActive = true, wasProtected = false;
            var touched = new List<NpcProfile>();
            var savedActs = new List<string>();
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
                hadPlace = life.Place ?? "";
                hadRefuse = who.RefuseUntil;
                if (folk == null)
                    folk = new List<NpcProfile>();
                if (!folk.Contains(who))
                    folk.Add(who);
                HoldDays(folk, key, "work", touched, savedActs);
                bool empty = !NpcEmptyHomeDoor.AnyoneHome(key) && NpcEmptyHomeDoor.DoorNote(key) == " (no one home)";
                PutDays(touched, savedActs);
                life.Activity = NpcRoutine.Home;
                face.gameObject.SetActive(true);
                WorldPresence.HideHere(pee.Interior.transform);
                bool atHome = face.gameObject.activeSelf && NpcEmptyHomeDoor.AnyoneHome(key) && NpcEmptyHomeDoor.DoorNote(key) == "";
                int minute = NpcProfileStore.CurrentMinute();
                var refused = new List<NpcProfile>();
                var oldRefuse = new List<int>();
                HoldRefuse(folk, key, minute + 10000, refused, oldRefuse);
                bool declines = NpcEmptyHomeDoor.AnyoneHome(key) && NpcProfileStore.Refuses(who) &&
                                NpcEmptyHomeDoor.DoorNote(key) == " (they will not answer)";
                PutRefuse(refused, oldRefuse);
                HoldDays(folk, key, "work", touched, savedActs);
                who.HomeKey = 0;
                WorldPresence.MarkVisit(who, key);
                face.gameObject.SetActive(true);
                WorldPresence.HideHere(pee.Interior.transform);
                bool visitor = face.gameObject.activeSelf && !NpcEmptyHomeDoor.AnyoneHome(key) &&
                               NpcEmptyHomeDoor.DoorNote(key) == "";
                WorldPresence.MarkVisit(who, 0);
                who.HomeKey = key;
                life.Activity = "work";
                face.gameObject.SetActive(true);
                WorldPresence.Stay(who);
                WorldPresence.HideHere(pee.Interior.transform);
                bool during = face.gameObject.activeSelf;
                WorldPresence.TalkEnded();
                WorldPresence.HideHere(pee.Interior.transform);
                bool closed = face.gameObject.activeSelf;
                WorldPresence.Stay(null);
                WorldPresence.HideHere(pee.Interior.transform);
                bool left = !face.gameObject.activeSelf;
                PutDays(touched, savedActs);
                who.HomeKey = hadHome;
                who.HomeName = hadName;
                who.Protected = wasProtected;
                who.RefuseUntil = hadRefuse;
                life.Place = hadPlace;
                who.Status = made ? "exiled" : wasStatus;
                life.Activity = wasAct;
                hadHome = -1;
                wasAct = null;
                wasStatus = null;
                WorldPresence.Release(face);
                face.gameObject.SetActive(wasActive);
                bool ok = door && empty && atHome && declines && visitor && during && closed && left;
                NpcLifeLive.Check(What, ok,
                    "door matches who is home (" + door + "); residents out (" + empty + "); resident in (" + atHome +
                    "); will not answer (" + declines + "); a visitor while they are out (" + visitor +
                    "); still there through the talk (" + during + "); still there after the window closes (" + closed +
                    "); gone once you have left (" + left + ")");
            }
            catch (System.Exception ex)
            {
                NpcLifeLive.Check(What, false, ex.ToString());
            }
            PutDays(touched, savedActs);
            if (who != null && hadHome >= 0)
            {
                who.HomeKey = hadHome;
                who.HomeName = hadName ?? "";
                who.Protected = wasProtected;
                who.RefuseUntil = hadRefuse;
                if (hadPlace != null)
                    NpcSimStore.Life(who).Place = hadPlace;
                WorldPresence.MarkVisit(who, 0);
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

        static void HoldDays(List<NpcProfile> folk, int key, string activity, List<NpcProfile> touched, List<string> saved)
        {
            touched.Clear();
            saved.Clear();
            if (folk == null)
                return;
            foreach (NpcProfile p in folk)
            {
                if (p == null || p.Status == "dead" || p.Status == "exiled" || !NpcSiteDoors.LivesHere(p, key))
                    continue;
                touched.Add(p);
                saved.Add(NpcSimStore.Life(p).Activity);
                NpcSimStore.Life(p).Activity = activity;
            }
        }

        static void PutDays(List<NpcProfile> touched, List<string> saved)
        {
            for (int i = 0; i < touched.Count && i < saved.Count; i++)
                NpcSimStore.Life(touched[i]).Activity = saved[i];
            touched.Clear();
            saved.Clear();
        }

        static void HoldRefuse(List<NpcProfile> folk, int key, int until, List<NpcProfile> touched, List<int> saved)
        {
            if (folk == null)
                return;
            foreach (NpcProfile p in folk)
            {
                if (p == null || p.Status == "dead" || p.Status == "exiled" || !NpcSiteDoors.LivesHere(p, key))
                    continue;
                if (!NpcFamilyLife.OughtToBeHome(p))
                    continue;
                touched.Add(p);
                saved.Add(p.RefuseUntil);
                p.RefuseUntil = until;
            }
        }

        static void PutRefuse(List<NpcProfile> touched, List<int> saved)
        {
            for (int i = 0; i < touched.Count && i < saved.Count; i++)
                touched[i].RefuseUntil = saved[i];
        }
    }
}
