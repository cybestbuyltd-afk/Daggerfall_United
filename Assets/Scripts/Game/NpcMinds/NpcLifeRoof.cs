// NPC Minds - one more "-npclife" check in the world: one roof, one home, one door, a house still going up, a night's region.
// Reason: two families on a copied plan were one household; walkers used a different house than the door; a house
// with two doors sent you to the first while the mark used the nearest; a house still being built counted as
// lived in; a night at home matched the town name and ignored the region. Nothing of the check stays.
using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcLifeRoof
    {
        const string What = "two families, one home, one door, a house still being built, and which region a night is in";

        public static void Check()
        {
            string region = NpcLifeLive.region, town = NpcLifeLive.town;
            NpcProfile stranger = null;
            Project house = null;
            string was = null;
            try
            {
                TownSim ts = NpcSimStore.Town(region, town);
                if (ts == null || ts.Projects == null)
                {
                    NpcLifeLive.Check(What, false, "the town has no record of its buildings");
                    return;
                }
                foreach (Project pr in ts.Projects)
                    if (house == null && pr != null && pr.Status == "done" && pr.TemplateKey != 0 &&
                        !string.IsNullOrEmpty(pr.Name) && (pr.Kind == "house" || pr.Kind == NpcPublicWorks.TownHouse))
                        house = pr;
                if (house == null)
                {
                    // Reason: a young town has built no house yet; that is a part that could not be tried, not a mistake.
                    NpcLifeLive.Say("the check on one roof, one home, one door was NOT RUN - no finished house the town built is here");
                    return;
                }
                var resident = Person(region, town, "roof-resident", house.TemplateKey, house.Name);
                var lender = Person(region, town, "roof-lender", house.TemplateKey, "the house the plan came from");
                var twin = Person(region, town, "roof-twin", house.TemplateKey, house.Name);
                bool split = !NpcHouseholds.SameRoof(resident, lender) && NpcHouseholds.SameRoof(resident, twin) &&
                             !NpcSkillUrge.Close(resident, lender) && NpcSkillUrge.Close(resident, twin);
                Project home = NpcProperty.BuiltHome(resident);
                Project other = NpcProperty.BuiltHome(lender);
                bool oneRule = home == house && other == null && NpcSiteDoors.BuiltOn(resident, resident.HomeKey, true) == house;
                if (!string.IsNullOrEmpty(house.OwnerKey))
                {
                    var owner = Person(region, town, house.OwnerKey, house.TemplateKey, "a name that drifted");
                    Project owned = NpcSiteDoors.BuiltOn(owner, owner.HomeKey, true);
                    oneRule = oneRule && owned != null && owned.Status == "done" && NpcProperty.BuiltHome(owner) == owned;
                }
                int door = NpcSiteDoors.KeyOf(house);
                bool lived = NpcSiteDoors.LivesHere(resident, door) && NpcSiteDoors.HomeDoor(resident) == door;
                was = house.Status;
                house.Status = "building";
                bool unfinished = !NpcSiteDoors.LivesHere(resident, door) && NpcProperty.BuiltHome(resident) == null &&
                                  NpcSiteDoors.HomeDoor(resident) == house.TemplateKey;
                house.Status = was;
                was = null;
                string doorText;
                bool doors = TwoDoors(out doorText);
                stranger = NpcProfileStore.GetOrCreate(new NpcTarget
                {
                    Key = NpcTarget.StreetKeyOf(region, town, "Check Other Region", 13, 1, "Male"),
                    Name = "Check Other Region", Race = "Breton", Gender = "Male", Role = "Townsperson",
                    Town = town, Region = "Other Region", Place = town
                });
                stranger.Region = "Other Region";
                stranger.Town = town;
                stranger.Status = "home";
                stranger.Bond = NpcRomance.Sweetheart;
                stranger.HomeKey = 91919191;
                stranger.HomeName = "a house in another region";
                stranger.LastNightDay = -1;
                int today = NpcProfileStore.CurrentDay();
                bool night = NpcPartnerLife.NightAt(stranger.HomeKey, region, town, today) == null &&
                             NpcPartnerLife.NightAt(stranger.HomeKey, "Other Region", town, today) == stranger;
                bool ok = split && oneRule && lived && unfinished && doors && night;
                NpcLifeLive.Check(What, ok,
                    "households split=" + split + "; one home rule=" + oneRule + " ('" + house.Name + "'); lived in when finished=" + lived +
                    "; not lived in while it is being built=" + unfinished + "; " + doorText + "; night keeps the region=" + night);
            }
            catch (Exception ex)
            {
                NpcLifeLive.Check(What, false, ex.ToString());
            }
            if (was != null && house != null)
                house.Status = was;
            if (stranger != null)
            {
                stranger.Bond = "";
                stranger.HomeKey = 0;
                stranger.HomeName = "";
                stranger.Status = "exiled";
            }
        }

        static NpcProfile Person(string region, string town, string key, int home, string homeName)
        {
            return new NpcProfile
            {
                Key = key, Name = key, Region = region, Town = town, Status = "home",
                HomeKey = home, HomeName = homeName
            };
        }

        static bool TwoDoors(out string text)
        {
            text = "no finished building with two doors is standing";
            TownSim ts = NpcSimStore.Town(NpcLifeLive.region, NpcLifeLive.town);
            if (ts == null || ts.Projects == null)
                return false;
            foreach (Project pr in ts.Projects)
            {
                if (pr == null || pr.Status != "done")
                    continue;
                List<Vector3> at = Outside(pr);
                int other = 1;
                while (other < at.Count && Vector3.Distance(at[0], at[other]) <= 0.05f)
                    other++;
                if (other >= at.Count)
                    continue;
                Vector3? near0 = NpcSiteEnter.DoorPosition(pr, at[0]);
                Vector3? near1 = NpcSiteEnter.DoorPosition(pr, at[other]);
                bool pick = near0.HasValue && near1.HasValue &&
                            Vector3.Distance(near0.Value, at[0]) < 0.05f &&
                            Vector3.Distance(near1.Value, at[other]) < 0.05f;
                if (!pick)
                    continue;
                text = "'" + pr.Name + "' has " + at.Count + " doors; the walk uses the nearest (right=True)";
                return true;
            }
            return false;
        }

        static List<Vector3> Outside(Project pr)
        {
            var at = new List<Vector3>();
            GameObject go = NpcSites.Shown(pr);
            DaggerfallStaticDoors c = go != null ? go.GetComponent<DaggerfallStaticDoors>() : null;
            if (c == null || c.Doors == null)
                return at;
            foreach (StaticDoor one in c.Doors)
            {
                StaticDoor door = one;
                door.ownerPosition = go.transform.position;
                door.ownerRotation = go.transform.rotation;
                at.Add(DaggerfallStaticDoors.GetDoorPosition(door) + DaggerfallStaticDoors.GetDoorNormal(door) * 1.5f);
            }
            return at;
        }
    }
}
