// NPC Minds - the indoor part of the "-npclife" checks (Request M): the same children who played in the street are
// followed home. The boy turns sixteen by the town's own birthday rule; the player walks into the family's house;
// the girl must stand there as her own picture, the boy in his one grown body, the baby nowhere. The people the
// game itself drew in that house must be on record with the picture they are drawn with.
using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static class NpcLifeIndoor
    {
        static string boyBefore = "";

        /// <summary>Step 1: the boy's sixteenth birthday, the children's day says home, and the player goes in by their door.</summary>
        public static bool Enter()
        {
            try
            {
                NpcProfile girl = NpcLifeLive.girl, boy = NpcLifeLive.boy, baby = NpcLifeLive.baby;
                int home = NpcLifeLive.homeKey;
                GameManager gm = GameManager.Instance;
                DaggerfallLocation loc = gm.StreamingWorld.CurrentPlayerLocationObject;
                if (home == 0 || girl == null || boy == null || baby == null || loc == null)
                {
                    NpcLifeLive.Say("the checks inside the house were NOT RUN - the street checks found no house for the children");
                    return false;
                }
                TownState t = NpcWorldStore.Town(NpcLifeLive.region, NpcLifeLive.town);
                List<NpcProfile> folk = NpcProfileStore.AllInTown(NpcLifeLive.region, NpcLifeLive.town);
                int day = NpcWorldStore.Today();
                boyBefore = NpcLook.Sig(boy);
                boy.Age = NpcLifeStage.ComeOfAge - 1;
                boy.AgeDay = day - NpcLifeStage.Year;       // a year went by: today is his birthday
                NpcLifeStage.Birthday(boy, t, folk, day, new System.Random(3));
                Hold();
                string told = boy.Name + " had his sixteenth birthday by the town's own rule - before: " + boyBefore + ", now: " + NpcLook.Sig(boy) +
                              ", " + NpcLifeStage.Name(boy) + ", trade '" + boy.Occupation + "'";
                // Reason: a house the town built is entered through its borrowed door record, as a click on it does.
                Project site = NpcLifeHouse.Site;
                if (site != null)
                {
                    if (!NpcSiteEnter.TryEnter(site))
                    {
                        NpcLifeLive.Say("the checks inside the house were NOT RUN - the built house '" + site.Name + "' could not be entered");
                        return false;
                    }
                    FaceRoom();
                    NpcLifeLive.Say("inside: the player walked into the children's house (" + site.Name + ", a house the town built); " + told);
                    return true;
                }
                foreach (DaggerfallStaticDoors collection in loc.StaticDoorCollections)
                {
                    if (collection == null || collection.Doors == null)
                        continue;
                    foreach (StaticDoor d in collection.Doors)
                    {
                        if (d.buildingKey != home || d.doorType != DoorTypes.Building)
                            continue;
                        // Reason: the same steps as a click on the door (see NpcTestVisit.Enter).
                        PlayerGPS.DiscoveredBuilding db;
                        gm.PlayerGPS.DiscoverBuilding(home);
                        if (!gm.PlayerGPS.GetDiscoveredBuilding(home, out db))
                        {
                            NpcLifeLive.Say("the checks inside the house were NOT RUN - the game does not know building " + home);
                            return false;
                        }
                        gm.PlayerEnterExit.BuildingDiscoveryData = db;
                        gm.PlayerEnterExit.IsPlayerInsideOpenShop = false;
                        gm.PlayerEnterExit.IsPlayerInsideTavern = false;
                        gm.PlayerEnterExit.IsPlayerInsideResidence = true;
                        gm.PlayerEnterExit.TransitionInterior(collection.transform, d, true, false);
                        FaceRoom();
                        NpcLifeLive.Say("inside: the player walked into the children's house (building " + home + ", one of the game's own); " + told);
                        return true;
                    }
                }
                NpcLifeLive.Say("the checks inside the house were NOT RUN - the door of building " + home + " is not standing");
                return false;
            }
            catch (Exception ex)
            {
                NpcLifeLive.Check("the house of the children could be entered", false, ex.ToString());
                return false;
            }
        }

        // Reason: a player who clicks a door comes in facing the room; the check came in by code and would face
        // wherever it faced in the street - the household is placed before the player.
        static void FaceRoom()
        {
            GameManager gm = GameManager.Instance;
            DaggerfallInterior interior = gm.PlayerEnterExit.Interior;
            Vector3 doorAt, doorNormal;
            if (interior != null && interior.FindClosestInteriorDoor(gm.PlayerObject.transform.position, out doorAt, out doorNormal))
                gm.PlayerMouseLook.SetFacing(doorNormal);
        }

        /// <summary>The three stay at home while the check looks: the town's clock would send the new farmer to the
        /// fields or the tavern in the seconds between, and "not at home" would be right - but not what is asked here.</summary>
        public static void Hold()
        {
            foreach (NpcProfile c in new[] { NpcLifeLive.girl, NpcLifeLive.boy, NpcLifeLive.baby })
            {
                if (c == null)
                    continue;
                c.Status = "home";
                NpcSimStore.Life(c).Activity = NpcRoutine.Home;
            }
        }

        internal static MobilePersonNPC WalkerOf(NpcProfile p)
        {
            foreach (GameObject go in ActiveGameObjectDatabase.GetActiveCivilianMobileObjects())
            {
                MobilePersonNPC m = go != null && go.activeInHierarchy ? go.GetComponent<MobilePersonNPC>() : null;
                NpcProfile who = m != null && NpcPartnerBody.IsBody(m) ? NpcPartnerBody.ProfileOf(m) : null;
                if (who != null && who.Key == p.Key)
                    return m;
            }
            return null;
        }

        /// <summary>For the picture: where the girl stands in the house, or zero.</summary>
        public static Vector3 LookAt()
        {
            StaticNPC g = NpcLifeLive.girl != null ? NpcLifeLive.BodyOf(NpcLifeLive.girl) : null;
            return g != null ? g.transform.position : Vector3.zero;
        }

        /// <summary>Step 2, seconds later: who really stands in the house, and as what.</summary>
        public static void Check()
        {
            try
            {
                NpcProfile girl = NpcLifeLive.girl, boy = NpcLifeLive.boy, baby = NpcLifeLive.baby;
                GameManager gm = GameManager.Instance;
                // Reason: a built house stands on a borrowed door record - what counts is that the children live where the player stands.
                bool inside = gm.PlayerEnterExit.IsPlayerInsideBuilding && NpcSiteDoors.LivesHere(girl, NpcPartnerBody.CurrentBuilding());

                StaticNPC g = NpcLifeLive.BodyOf(girl);
                Billboard gb = g != null ? g.GetComponent<Billboard>() : null;
                NpcTarget gt = g != null ? NpcTarget.FromStatic(g) : null;
                bool girlOk = inside && gb != null && gb.Summary.Archive == girl.FlatArchive && gb.Summary.Record == girl.FlatRecord &&
                              g.IsChildNPC && gt.Key == girl.Key && gt.Name == girl.Name && WalkerOf(girl) == null;
                // Reason: a body that stands behind a wall is there for the code and not for the player.
                Vector3 eyes = gm.MainCamera.transform.position;
                RaycastHit hit;
                bool seen = g != null && (!Physics.Linecast(eyes, g.transform.position, out hit) || hit.transform == g.transform);
                girlOk &= seen;
                NpcLifeLive.Check("at home a child stands with the household as their own picture", girlOk,
                    girl.Name + " (" + girl.Age + "): inside the house=" + inside + " (in a building=" + gm.PlayerEnterExit.IsPlayerInsideBuilding +
                    ", building " + NpcPartnerBody.CurrentBuilding() + ", theirs " + NpcLifeLive.homeKey + "), shown as " +
                    (gb != null ? "picture " + gb.Summary.Archive + "_" + gb.Summary.Record : "nothing") + ", on record: " + NpcLook.Sig(girl) +
                    ", a walking sprite of her=" + (WalkerOf(girl) != null) +
                    (g != null ? ", " + Vector3.Distance(eyes, g.transform.position).ToString("0.0") + " m from the player's eyes, nothing in between=" + seen : "") + (gt != null ? ", talked to as '" + gt.Name + "', " + gt.Role : ""));

                MobilePersonNPC b = WalkerOf(boy);
                bool boyOk = inside && b != null && NpcLifeLive.BodyOf(boy) == null && !NpcLook.HasFlat(boy) && !NpcLifeStage.IsChild(boy) &&
                             b.PersonOutfitVariant == boy.Outfit && boyBefore.StartsWith("picture ") && b.NameNPC == boy.Name;
                NpcLifeLive.Check("the child of this morning stands at home in his one grown body after his sixteenth birthday", boyOk,
                    boy.Name + ": in the street as " + boyBefore + "; now " + NpcLifeStage.Name(boy) + " (" + boy.Age + "), on record: " + NpcLook.Sig(boy) +
                    "; in the house: " + (b != null ? "walking body, outfit " + b.PersonOutfitVariant + ", face " + b.PersonFaceRecordId + ", named '" + b.NameNPC + "'" : "no walking body") +
                    ", his child picture still standing=" + (NpcLifeLive.BodyOf(boy) != null) + "; his day says " + boy.Status + "/" +
                    NpcSimStore.Life(boy).Activity + ", lives here=" + NpcSiteDoors.LivesHere(boy, NpcPartnerBody.CurrentBuilding()) +
                    ", ought to be home=" + NpcFamilyLife.OughtToBeHome(boy) + ", may be shown=" + NpcLook.CanShow(boy));

                NpcLifeLive.Check("a baby is not shown in the house either", NpcLifeLive.BodyOf(baby) == null && WalkerOf(baby) == null,
                    baby.Name + " (" + baby.Age + "): a picture stands=" + (NpcLifeLive.BodyOf(baby) != null) + ", a walking body=" + (WalkerOf(baby) != null));

                // The game's own people of this house: on record with the very picture they are drawn with.
                int own = 0, wrong = 0, unknown = 0;
                string example = "";
                foreach (StaticNPC n in ActiveGameObjectDatabase.GetActiveStaticNPCs())
                {
                    if (n == null || !n.gameObject.activeInHierarchy || NpcBody.IsFlatBody(n))
                        continue;
                    NpcProfile p = NpcProfileStore.FindByKey(NpcTarget.KeyOf(n));
                    Billboard nb = n.GetComponent<Billboard>();
                    if (p == null || nb == null)
                    {
                        unknown++;
                        continue;
                    }
                    own++;
                    bool same = NpcLook.HasFlat(p) && p.FlatArchive == nb.Summary.Archive && p.FlatRecord == nb.Summary.Record;
                    if (!same)
                        wrong++;
                    if (example == "" || !same)
                        example = p.Name + " drawn as " + nb.Summary.Archive + "_" + nb.Summary.Record + ", on record: " + NpcLook.Sig(p);
                }
                NpcLifeLive.Check("the people the game drew in this house are on record with that same picture", wrong == 0,
                    own + " of the game's own people stand here with a record, " + wrong + " differ" +
                    (own > 0 ? " (" + example + ")" : " (nobody of the game's own stands in this house now)") +
                    "; faces without a record: " + unknown);
            }
            catch (Exception ex)
            {
                NpcLifeLive.Check("at home a child stands with the household as their own picture", false, ex.ToString());
            }
        }

        /// <summary>Step 3: out of the house again.</summary>
        public static bool Leave()
        {
            try
            {
                PlayerEnterExit pee = GameManager.Instance.PlayerEnterExit;
                if (!pee.IsPlayerInsideBuilding)
                    return false;
                pee.TransitionExterior(true);
                return true;
            }
            catch (Exception ex)
            {
                NpcLifeLive.Check("the layout names the picture the game draws", false, ex.ToString());
                return false;
            }
        }

        static int peopled;

        /// <summary>Step 4: into the nearest building in which the game's layout places people (a shop, a tavern, a house).</summary>
        public static bool EnterPeopled()
        {
            try
            {
                GameManager gm = GameManager.Instance;
                DaggerfallLocation loc = gm.StreamingWorld.CurrentPlayerLocationObject;
                if (loc == null)
                    return false;
                Vector3 at = gm.PlayerObject.transform.position;
                DaggerfallStaticDoors owner = null;
                StaticDoor door = new StaticDoor();
                float best = float.MaxValue;
                foreach (DaggerfallStaticDoors collection in loc.StaticDoorCollections)
                {
                    if (collection == null || collection.Doors == null)
                        continue;
                    foreach (StaticDoor d in collection.Doors)
                    {
                        if (d.doorType != DoorTypes.Building || d.buildingKey == NpcLifeLive.homeKey || NpcSiteLabels.Find(d.buildingKey) != null)
                            continue;
                        DaggerfallConnect.DFLocation where;
                        DaggerfallConnect.DFBlock.RmbBlockPeopleRecord[] people =
                            NpcLookLayout.PeopleOf(NpcLifeLive.region, NpcLifeLive.town, d.buildingKey, out where);
                        if (people == null || people.Length == 0)
                            continue;
                        Vector3 pos = collection.transform.rotation * d.buildingMatrix.MultiplyPoint3x4(d.centre) + collection.transform.position;
                        if (Vector3.Distance(pos, at) < best)
                        {
                            best = Vector3.Distance(pos, at);
                            owner = collection;
                            door = d;
                        }
                    }
                }
                PlayerGPS.DiscoveredBuilding db;
                if (owner == null)
                {
                    NpcLifeLive.Say("the layout check was NOT RUN - no building near the player has people of the game's own");
                    return false;
                }
                gm.PlayerGPS.DiscoverBuilding(door.buildingKey);
                if (!gm.PlayerGPS.GetDiscoveredBuilding(door.buildingKey, out db))
                    return false;
                gm.PlayerEnterExit.BuildingDiscoveryData = db;
                gm.PlayerEnterExit.IsPlayerInsideOpenShop = false;
                gm.PlayerEnterExit.IsPlayerInsideTavern = false;
                gm.PlayerEnterExit.IsPlayerInsideResidence = false;
                gm.PlayerEnterExit.TransitionInterior(owner.transform, door, true, false);
                peopled = door.buildingKey;
                return true;
            }
            catch (Exception ex)
            {
                NpcLifeLive.Check("the layout names the picture the game draws", false, ex.ToString());
                return false;
            }
        }

        /// <summary>Step 5: every person the game put up in this building against what the layout reader says of them.</summary>
        public static void CheckLayout()
        {
            try
            {
                GameManager gm = GameManager.Instance;
                DaggerfallInterior interior = gm.PlayerEnterExit.Interior;
                int all = 0, same = 0, children = 0;
                string example = "", wrong = "";
                if (interior != null)
                    foreach (StaticNPC n in interior.GetComponentsInChildren<StaticNPC>(true))
                    {
                        if (n == null || NpcBody.IsFlatBody(n))
                            continue;
                        Billboard b = n.GetComponent<Billboard>();
                        if (b == null)
                            continue;
                        all++;
                        var who = new NpcProfile { Key = NpcTarget.KeyOf(n), Region = NpcLifeLive.region, Town = NpcLifeLive.town, Name = n.DisplayName };
                        int archive, record;
                        bool got = NpcLookLayout.Find(who, out archive, out record);
                        bool ok = got && archive == b.Summary.Archive && record == b.Summary.Record;
                        if (ok)
                            same++;
                        if (n.IsChildNPC)
                            children++;
                        if (ok && example == "")
                            example = n.DisplayName + ": drawn as " + b.Summary.Archive + "_" + b.Summary.Record + ", the layout says " + archive + "_" + record;
                        if (!ok && wrong == "")
                            wrong = n.DisplayName + " (" + who.Key + "): drawn as " + b.Summary.Archive + "_" + b.Summary.Record +
                                    ", the layout says " + (got ? archive + "_" + record : "nothing");
                    }
                NpcLifeLive.Check("for the people the game placed in a building the layout names the very picture the game draws", all > 0 && same == all,
                    "building " + peopled + ": " + same + " of " + all + " people match (" + children + " of them children)" +
                    (example != "" ? "; " + example : "") + (wrong != "" ? "; NOT matching: " + wrong : ""));
            }
            catch (Exception ex)
            {
                NpcLifeLive.Check("for the people the game placed in a building the layout names the very picture the game draws", false, ex.ToString());
            }
        }
    }
}
