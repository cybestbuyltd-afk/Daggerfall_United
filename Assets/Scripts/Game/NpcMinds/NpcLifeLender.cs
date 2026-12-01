// NPC Minds - one more "-npclife" check in the world: the house a built house borrowed its plan from is still itself.
// A house the town built stands on the plan of one of the game's houses and its family carries that plan's key. The
// game's house keeps its own door, its own name and its own family: a click on its door must not lead into the built
// house, and neither family may be shown in the other's rooms (a child of that house is at home THERE).
using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcLifeLender
    {
        const string What = "the house a built house borrowed its plan from is still itself, with its own family";
        static Project site;
        static int plan;

        static bool Alive(NpcProfile p)
        {
            return p != null && p.Status != "dead" && p.Status != "exiled";
        }

        /// <summary>Step 1: walk in by the game's own door of a house whose plan a built house uses.</summary>
        public static bool Enter()
        {
            site = null;
            plan = 0;
            try
            {
                GameManager gm = GameManager.Instance;
                DaggerfallLocation loc = gm.StreamingWorld.CurrentPlayerLocationObject;
                TownSim ts = NpcSimStore.Town(NpcLifeLive.region, NpcLifeLive.town);
                if (loc == null || ts == null || ts.Projects == null || gm.PlayerEnterExit.IsPlayerInside)
                {
                    NpcLifeLive.Say("the check on a house whose plan was borrowed was NOT RUN - the player does not stand in the street of a town");
                    return false;
                }
                List<NpcProfile> folk = NpcProfileStore.AllInTown(NpcLifeLive.region, NpcLifeLive.town);
                DaggerfallStaticDoors owner = null;
                StaticDoor door = new StaticDoor();
                bool peopled = false;
                foreach (Project pr in ts.Projects)
                {
                    if (pr == null || pr.Status != "done" || pr.TemplateKey == 0 || (pr.Kind != "house" && pr.Kind != NpcPublicWorks.TownHouse))
                        continue;
                    // Reason: the check says most where both families exist - the built one and the one of the game's house.
                    bool both = folk.Exists(p => Alive(p) && p.HomeKey == pr.TemplateKey && NpcSiteDoors.BuiltOn(p, pr.TemplateKey, true) == null) &&
                                folk.Exists(p => Alive(p) && p.HomeKey == pr.TemplateKey && NpcSiteDoors.BuiltOn(p, pr.TemplateKey, true) == pr);
                    if (site != null && (peopled || !both))
                        continue;
                    foreach (DaggerfallStaticDoors collection in loc.StaticDoorCollections)
                    {
                        if (collection == null || collection.Doors == null)
                            continue;
                        foreach (StaticDoor d in collection.Doors)
                        {
                            if (d.buildingKey != pr.TemplateKey || d.doorType != DoorTypes.Building)
                                continue;
                            site = pr;
                            plan = pr.TemplateKey;
                            owner = collection;
                            door = d;
                            peopled = both;
                        }
                    }
                }
                if (site == null)
                {
                    NpcLifeLive.Say("the check on a house whose plan was borrowed was NOT RUN - no built house here stands on the plan of a house whose door stands");
                    return false;
                }
                // Reason: the same steps as a click on the door (see NpcTestVisit.Enter) - nothing here names the built house.
                PlayerGPS.DiscoveredBuilding db;
                gm.PlayerGPS.DiscoverBuilding(plan);
                if (!gm.PlayerGPS.GetDiscoveredBuilding(plan, out db))
                {
                    NpcLifeLive.Say("the check on a house whose plan was borrowed was NOT RUN - the game does not know building " + plan);
                    return false;
                }
                gm.PlayerEnterExit.BuildingDiscoveryData = db;
                gm.PlayerEnterExit.IsPlayerInsideOpenShop = false;
                gm.PlayerEnterExit.IsPlayerInsideTavern = false;
                gm.PlayerEnterExit.IsPlayerInsideResidence = true;
                gm.PlayerEnterExit.TransitionInterior(owner.transform, door, true, false);
                NpcLifeLive.Say("a house whose plan was borrowed: the player walked in by the game's own door of building " + plan + "; '" + site.Name +
                                "' (built, door key " + NpcSiteDoors.KeyOf(site) + ") stands on its plan");
                return true;
            }
            catch (Exception ex)
            {
                NpcLifeLive.Check(What, false, ex.ToString());
                return false;
            }
        }

        /// <summary>Step 2, seconds later: where the player is, and who counts as living where.</summary>
        public static void Check()
        {
            try
            {
                PlayerEnterExit pee = GameManager.Instance.PlayerEnterExit;
                int inside = NpcPartnerBody.CurrentBuilding(), siteDoor = NpcSiteDoors.KeyOf(site);
                string name = pee.BuildingDiscoveryData.displayName ?? "";
                bool itself = pee.IsPlayerInsideBuilding && inside == plan && name != site.Name && NpcSiteLabels.Find(plan) == null;
                int built = 0, builtWrong = 0, own = 0, ownWrong = 0, shownWrong = 0;
                string builtWho = "", ownWho = "";
                foreach (NpcProfile p in NpcProfileStore.AllInTown(NpcLifeLive.region, NpcLifeLive.town))
                {
                    if (!Alive(p) || p.HomeKey != plan)
                        continue;
                    if (NpcSiteDoors.BuiltOn(p, plan, true) != null)
                    {
                        built++;
                        if (builtWho == "") builtWho = p.Name + " ('" + p.HomeName + "')";
                        if (NpcSiteDoors.LivesHere(p, plan) || !NpcSiteDoors.LivesHere(p, siteDoor))
                            builtWrong++;
                        // nobody of the built house's family stands in these rooms
                        if (NpcLifeLive.BodyOf(p) != null || NpcLifeIndoor.WalkerOf(p) != null)
                            shownWrong++;
                    }
                    else
                    {
                        own++;
                        if (ownWho == "") ownWho = p.Name + " ('" + p.HomeName + "')";
                        if (!NpcSiteDoors.LivesHere(p, plan) || NpcSiteDoors.LivesHere(p, siteDoor))
                            ownWrong++;
                    }
                }
                // Reason: the rooms go by the name of the household that lives there now, not by a name left from before.
                string theirs = NpcHouseName.Of(plan, NpcProfileStore.AllInTown(NpcLifeLive.region, NpcLifeLive.town),
                                                NpcSimStore.Town(NpcLifeLive.region, NpcLifeLive.town));
                bool named = theirs == "" || name == theirs;
                NpcLifeLive.Check(What, itself && named && builtWrong == 0 && ownWrong == 0 && shownWrong == 0,
                    "in a building=" + pee.IsPlayerInsideBuilding + ", building " + inside + " (the plan's key " + plan + ", the built house's door " + siteDoor +
                    "), named '" + name + "' (its household's name: '" + theirs + "'; the built house: '" + site.Name + "'); its own family: " + own + (ownWho != "" ? ", e.g. " + ownWho : "") +
                    ", counted wrongly " + ownWrong + "; the built house's family: " + built + (builtWho != "" ? ", e.g. " + builtWho : "") +
                    ", counted wrongly " + builtWrong + ", standing in these rooms " + shownWrong);
            }
            catch (Exception ex)
            {
                NpcLifeLive.Check(What, false, ex.ToString());
            }
        }
    }
}
