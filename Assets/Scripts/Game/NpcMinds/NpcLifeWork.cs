// NPC Minds - one more "-npclife" check in the world: where somebody who is at work is found.
// Reason: the staff of a shop or hall the town built are recorded on the key of the plan that building borrowed
// (D24). "Where is she?" and a plan's "talk to her" took that key for her workplace: the player was sent to the
// building the plan came from. The check makes somebody who works in a built shop or hall, and somebody who
// works in a shop of the game's own, and asks where each of them is. Nothing of it stays.
using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcLifeWork
    {
        const string What = "somebody looked for at work is found at the building they work in";

        static bool Workplace(Project pr)
        {
            if (pr == null)
                return false;
            string k = pr.Kind ?? "";
            return k == "shop" || k == NpcWorksPick.Hall || k == NpcWorksPick.Guildhall || k == NpcPublicWorks.Watchhouse;
        }

        static List<Vector3> Doors(Project site)
        {
            var at = new List<Vector3>();
            GameObject go = NpcSites.Shown(site);
            DaggerfallStaticDoors c = go != null ? go.GetComponent<DaggerfallStaticDoors>() : null;
            if (c == null || c.Doors == null)
                return at;
            foreach (StaticDoor one in c.Doors)
            {
                StaticDoor door = one;
                door.ownerPosition = go.transform.position;
                door.ownerRotation = go.transform.rotation;
                at.Add(DaggerfallStaticDoors.GetDoorPosition(door));
            }
            return at;
        }

        /// <summary>Asks the rules that send the player to this person's workplace; true when all name this door.</summary>
        static bool At(NpcProfile wkr, int door, int wrong, string place, Vector3 from, List<Vector3> realDoors, out string text)
        {
            NpcPeopleFinder.Reset();
            int of = NpcPlanDeeds.BuildingOf(wkr);
            NpcPeopleFinder.Whereabouts w = NpcPeopleFinder.Where(wkr);
            string said = NpcPeopleFinder.Locate(wkr);
            // Reason: a person who works in a building is marked on the map there. They are not also spawned inside
            // it (that copy is only for street folk sent to a house), so the sought-building record stays empty.
            int marked = NpcWaypoint.KeyFor(wkr.Name);
            Vector3 mark;
            bool hasDoor = NpcWaypoint.FindDoor(marked, from, out mark);
            float off = -1f;
            if (hasDoor && realDoors != null)
                foreach (Vector3 real in realDoors)
                    if (off < 0f || Vector3.Distance(mark, real) < off)
                        off = Vector3.Distance(mark, real);
            NpcWaypoint.Forget(wkr.Name);
            NpcPeopleFinder.Reset();
            var talk = new PlanStep { Do = "talk", Name = wkr.Name };
            var plan = new ActivePlan { Region = wkr.Region, Town = wkr.Town, OwnerName = "Check Owner" };
            plan.Steps.Add(talk);
            NpcPlanDeeds.PlaceTalk(plan, talk);
            // Reason: a built shop that is not standing in the town right now has no door to measure. The keys are still checked.
            bool doorsOk = realDoors == null || realDoors.Count == 0 || (hasDoor && off < 2f);
            bool ok = of == door && w.Building == door && !w.Home && w.Place == place && marked == door && doorsOk &&
                      talk.Building == door && talk.Place == place && (wrong == 0 || of != wrong);
            text = "her workplace is building " + of + " (the building the plan came from=" + (wrong != 0 && of == wrong) +
                   "); asked where she is: building " + w.Building + " '" + w.Place + "', told '" + said + "', marked building " + marked +
                   (off >= 0f ? " (" + off.ToString("0.0") + " m from the nearest of " + realDoors.Count + " real doors)" : " (no door measured)") +
                   "; a plan's 'talk to her' at building " + talk.Building + " '" + talk.Place + "'";
            return ok;
        }

        public static void Check()
        {
            GameManager gm = GameManager.Instance;
            PlayerGPS gps = gm.PlayerGPS;
            string region = NpcLifeLive.region, town = NpcLifeLive.town;
            NpcProfile wkr = null;
            int hadWork = 0;
            string hadName = "";
            try
            {
                BuildingDirectory dir = gm.StreamingWorld != null ? gm.StreamingWorld.GetCurrentBuildingDirectory() : null;
                TownSim ts = NpcSimStore.Town(region, town);
                if (dir == null || ts == null || ts.Projects == null)
                {
                    NpcLifeLive.Say("the check on where somebody at work is found was NOT RUN - the town's list of buildings is not there");
                    return;
                }
                Project site = null;
                foreach (Project pr in ts.Projects)
                {
                    BuildingSummary sum;
                    if (Workplace(pr) && pr.Status == "done" && pr.TemplateKey != 0 && !string.IsNullOrEmpty(pr.Name) &&
                        dir.GetBuildingSummary(NpcSiteDoors.KeyOf(pr), out sum))
                    {
                        site = pr;
                        break;
                    }
                }
                int gameShop = 0;
                foreach (BuildingSummary b in dir.GetBuildingsOfType(DFLocation.BuildingTypes.GeneralStore))
                    if (gameShop == 0 && !ts.Projects.Exists(x => x != null && x.TemplateKey == b.buildingKey))
                        gameShop = b.buildingKey;
                if (gameShop == 0)
                {
                    NpcLifeLive.Say("the check on where somebody at work is found was NOT RUN - no shop of the game's own here");
                    return;
                }
                wkr = NpcProfileStore.GetOrCreate(new NpcTarget
                {
                    Key = NpcTarget.StreetKeyOf(region, town, "Check Worker", 12, 1, "Female"), Name = "Check Worker", Race = "Breton",
                    Gender = "Female", Role = "Townsperson", Town = town, Region = region, Place = town
                });
                hadWork = wkr.WorkKey;
                hadName = wkr.WorkName ?? "";
                wkr.Occupation = "merchant";
                wkr.Status = "home";
                wkr.Age = 30;
                wkr.AgeDay = NpcWorldStore.Today();
                wkr.HomeKey = 0;
                wkr.HomeName = "";
                Vector3 from = gm.PlayerObject.transform.position;
                string builtText = "no built shop or hall with a door here - that part was NOT RUN";
                bool builtOk = true;
                if (site != null)
                {
                    int plan = site.TemplateKey, door = NpcSiteDoors.KeyOf(site);
                    NpcLifeSharedHome.Note(gps, plan);
                    NpcLifeSharedHome.Note(gps, door);
                    wkr.WorkKey = plan;
                    wkr.WorkName = site.Name;
                    string t1;
                    builtOk = At(wkr, door, plan, site.Name, from, Doors(site), out t1);
                    builtText = "she works in '" + site.Name + "' (built; plan " + plan + ", own door " + door + "): " + t1 + " (right=" + builtOk + ")";
                }
                NpcLifeSharedHome.Note(gps, gameShop);
                wkr.WorkKey = gameShop;
                wkr.WorkName = "the general store";
                string shopName = NpcPeopleFinder.BuildingName(gameShop, wkr);
                string t2;
                bool shopOk = At(wkr, gameShop, 0, shopName, from, null, out t2);
                NpcLifeLive.Check(What, builtOk && shopOk,
                    wkr.Name + ": " + builtText + "; she works in the game's general store (building " + gameShop + "): " + t2 + " (right=" + shopOk + ")");
            }
            catch (Exception ex)
            {
                NpcLifeLive.Check(What, false, ex.ToString());
            }
            NpcPeopleFinder.Reset();
            if (wkr != null)
            {
                NpcWaypoint.Forget(wkr.Name);
                wkr.WorkKey = hadWork;
                wkr.WorkName = hadName;
                wkr.Status = "exiled";
            }
            try
            {
                NpcLifeSharedHome.PutBack(gps);
            }
            catch (Exception ex)
            {
                NpcLifeLive.Say("the check on where somebody at work is found could not put the map back: " + ex.Message);
            }
        }
    }
}
