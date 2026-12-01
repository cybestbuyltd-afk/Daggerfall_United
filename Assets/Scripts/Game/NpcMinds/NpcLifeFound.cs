// NPC Minds - one more "-npclife" check in the world: where somebody who is at home is found.
// Reason: the family of a house the town built is recorded on the key of the plan that house borrowed (D24).
// "Where is she?", a plan's "talk to her", "go to her", "report to her" and a job giver waiting at home all took
// that key for her house: the player was sent to - and the mark stood on - the house the plan came from, another
// family's home, and she was to be shown inside it. The check makes somebody who lives in a built house and asks
// every one of those rules where she is; then the same for a house of the game's own. Nothing of it stays.
using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcLifeFound
    {
        const string What = "somebody looked for at home is found at the house they live in";

        static bool Alive(NpcProfile p)
        {
            return p != null && p.Status != "dead" && p.Status != "exiled";
        }

        /// <summary>Asks every rule that sends the player to this person's home; true when all name this door.</summary>
        /// <summary>Where the doors of a built house really are (a house may have more than one).</summary>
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

        static bool At(NpcProfile d, int door, int wrong, string house, NpcProfile owner, Vector3 from, List<Vector3> realDoors, out string text)
        {
            // the finder: "where is she?"
            NpcPeopleFinder.Reset();
            NpcPeopleFinder.Whereabouts w = NpcPeopleFinder.Where(d);
            string said = NpcPeopleFinder.Locate(d);
            int marked = NpcPeopleFinder.LastSoughtBuilding;
            bool shown = NpcPeopleFinder.SoughtAt(door) == d && (wrong == 0 || NpcPeopleFinder.SoughtAt(wrong) != d);
            Vector3 mark;
            bool hasDoor = NpcWaypoint.FindDoor(marked, from, out mark);
            // Reason: the mark stands on the door of the house nearest to the player - any of its doors is right.
            float off = -1f;
            if (hasDoor && realDoors != null)
                foreach (Vector3 real in realDoors)
                    if (off < 0f || Vector3.Distance(mark, real) < off)
                        off = Vector3.Distance(mark, real);
            NpcWaypoint.Forget(d.Name);
            NpcPeopleFinder.Reset();
            string named = NpcPeopleFinder.BuildingName(door, d);
            // a plan: "talk to her", "go to her", and where she waits for the report
            var talk = new PlanStep { Do = "talk", Name = d.Name };
            var plan = new ActivePlan { Region = d.Region, Town = d.Town, OwnerName = "Check Owner" };
            plan.Steps.Add(talk);
            NpcPlanDeeds.PlaceTalk(plan, talk);
            var go = new PlanStep { Do = "go", Place = d.Name };
            var plan2 = new ActivePlan { Region = d.Region, Town = d.Town, OwnerKey = owner.Key, OwnerName = owner.Name };
            plan2.Steps.Add(go);
            NpcPlanReach.ToPeople(plan2, owner, false);
            int report = NpcPlanTrack.OwnerBuilding(d);
            // a job giver marked at home is there when the player walks in
            bool giver = NpcJobs.AtHome(d, door) && (wrong == 0 || !NpcJobs.AtHome(d, wrong));
            bool ok = w.Building == door && w.Home && w.Place == house && marked == door && shown && hasDoor && off < 2f &&
                      named == house && talk.Building == door && talk.Place == house && go.Building == door && go.Place == house &&
                      report == door && giver;
            text = "asked where she is: building " + w.Building + " '" + w.Place + "', told '" + said + "', marked building " + marked +
                   " (a door to stand the mark on=" + hasDoor + (off >= 0f ? ", " + off.ToString("0.0") + " m from the nearest of the house's " + realDoors.Count + " real doors" : "") +
                   "), shown inside that house and no other=" + shown + ", the building's name for her '" + named + "'; a plan's 'talk to her' at building " +
                   talk.Building + " '" + talk.Place + "', 'go to her' at building " + go.Building + " '" + go.Place + "', her report waits at building " +
                   report + "; as a job giver she is at home there and nowhere else=" + giver;
            return ok;
        }

        public static void Check()
        {
            GameManager gm = GameManager.Instance;
            PlayerGPS gps = gm.PlayerGPS;
            string region = NpcLifeLive.region, town = NpcLifeLive.town;
            NpcProfile d = null;
            try
            {
                BuildingDirectory dir = gm.StreamingWorld != null ? gm.StreamingWorld.GetCurrentBuildingDirectory() : null;
                TownSim ts = NpcSimStore.Town(region, town);
                if (dir == null || ts == null || ts.Projects == null)
                {
                    NpcLifeLive.Say("the check on where somebody at home is found was NOT RUN - the town's list of buildings is not there");
                    return;
                }
                List<NpcProfile> folk = NpcProfileStore.AllInTown(region, town);
                Project site = null;
                foreach (Project pr in ts.Projects)
                {
                    BuildingSummary sum;
                    if (pr != null && pr.Status == "done" && pr.TemplateKey != 0 && pr.Kind == "house" && !string.IsNullOrEmpty(pr.Name) &&
                        dir.GetBuildingSummary(NpcSiteDoors.KeyOf(pr), out sum) && NpcBuiltHomes.Family(folk, pr).Count > 0)
                    {
                        site = pr;
                        break;
                    }
                }
                int own = 0;
                foreach (int k in NpcHomes.AllHouses(dir))
                    if (own == 0 && NpcHomes.Occupants(folk, k) == 0 && !ts.Projects.Exists(x => x != null && x.TemplateKey == k))
                        own = k;
                NpcProfile owner = folk.Find(Alive);
                if (own == 0 || owner == null)
                {
                    NpcLifeLive.Say("the check on where somebody at home is found was NOT RUN - no empty house or nobody alive here");
                    return;
                }
                // Reason: a street person's key names no building - their own house is the only place they are found.
                d = NpcProfileStore.GetOrCreate(new NpcTarget
                {
                    Key = NpcTarget.StreetKeyOf(region, town, "Check Dweller", 10, 1, "Female"), Name = "Check Dweller", Race = "Breton",
                    Gender = "Female", Role = "Townsperson", Town = town, Region = region, Place = town
                });
                d.Occupation = "weaver";
                d.Status = "home";
                d.Age = 30;
                d.AgeDay = NpcWorldStore.Today();
                d.WorkKey = 0;
                d.WorkName = "";
                Vector3 from = gm.PlayerObject.transform.position;
                string builtText = "no built house with a door and a family here - that part was NOT RUN";
                bool builtOk = true;
                if (site != null)
                {
                    int plan = site.TemplateKey, door = NpcSiteDoors.KeyOf(site);
                    NpcLifeSharedHome.Note(gps, plan);
                    NpcLifeSharedHome.Note(gps, door);
                    d.HomeKey = plan;
                    d.HomeName = site.Name;
                    string t1;
                    builtOk = At(d, door, plan, site.Name, owner, from, Doors(site), out t1);
                    builtText = "she lives in '" + site.Name + "' (built; plan " + plan + ", own door " + door + "): " + t1 + " (right=" + builtOk + ")";
                }
                NpcLifeSharedHome.Note(gps, own);
                d.HomeKey = own;
                d.HomeName = d.Name + "'s house";
                string t2;
                bool ownOk = At(d, own, 0, d.HomeName, owner, from, null, out t2);
                NpcLifeLive.Check(What, builtOk && ownOk,
                    d.Name + ", a street person at home: " + builtText + "; she lives in house " + own + " of the game's own: " + t2 + " (right=" + ownOk + ")");
            }
            catch (Exception ex)
            {
                NpcLifeLive.Check(What, false, ex.ToString());
            }
            // Reason: the made person, the marks and the map are gone again.
            NpcPeopleFinder.Reset();
            if (d != null)
            {
                NpcWaypoint.Forget(d.Name);
                d.HomeKey = 0;
                d.HomeName = "";
                d.Status = "exiled";
            }
            try
            {
                NpcLifeSharedHome.PutBack(gps);
            }
            catch (Exception ex)
            {
                NpcLifeLive.Say("the check on where somebody at home is found could not put the map back: " + ex.Message);
            }
        }
    }
}
