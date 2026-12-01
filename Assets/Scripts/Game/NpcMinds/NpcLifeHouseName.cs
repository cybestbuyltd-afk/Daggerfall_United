// NPC Minds - one more "-npclife" check in the world: the name on a house follows the household living in it.
// The check takes a house of the game's own that people live in and walks its name through a life: an old name
// left on the map is put right, a newcomer joining does not rename it, when the family is gone it is called after
// who stays, when it stands empty the game's own name is back, and neither a person of another town nor a dead
// person on the same key names it. Read where the player reads it: the map's record and the label of the door.
using System;
using System.Collections.Generic;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcLifeHouseName
    {
        const string What = "the name on a house follows the household that lives in it";
        const string Stale = "Nobody Anymore's house";

        static NpcProfile Make(string id, string name, string town, int homeKey, string homeName)
        {
            NpcProfile p = NpcProfileStore.GetOrCreate(new NpcTarget
            {
                Key = NpcLifeLive.region + "|" + town + "|" + id, Name = name, Race = "Breton", Gender = "Female",
                Role = "Townsperson", Town = town, Region = NpcLifeLive.region, Place = town
            });
            p.Occupation = "weaver";
            p.Status = "home";
            p.Age = 30;
            p.AgeDay = NpcWorldStore.Today();
            p.ArrivedDay = NpcWorldStore.Today();
            p.HomeKey = homeKey;
            p.HomeName = homeName;
            return p;
        }

        static string OnMap(PlayerGPS gps, int key)
        {
            PlayerGPS.DiscoveredBuilding db;
            return gps.GetDiscoveredBuilding(key, out db) ? (db.displayName ?? "") : "(not on the map)";
        }

        public static void Check()
        {
            try
            {
                GameManager gm = GameManager.Instance;
                PlayerGPS gps = gm.PlayerGPS;
                string region = NpcLifeLive.region, town = NpcLifeLive.town;
                BuildingDirectory dir = gm.StreamingWorld != null ? gm.StreamingWorld.GetCurrentBuildingDirectory() : null;
                TownSim ts = NpcSimStore.Town(region, town);
                if (dir == null || ts == null)
                {
                    NpcLifeLive.Say("the check on house names was NOT RUN - the town's list of buildings is not there");
                    return;
                }
                List<NpcProfile> folk = NpcProfileStore.AllInTown(region, town);
                int inside = gm.PlayerEnterExit.IsPlayerInsideBuilding ? NpcPartnerBody.CurrentBuilding() : 0;
                int key = 0;
                List<NpcProfile> family = null;
                string label = "";
                foreach (int k in NpcHomes.AllHouses(dir))
                {
                    List<NpcProfile> here = NpcHouseName.Household(k, folk);
                    string name = NpcHouseName.Of(k, folk, ts);
                    // Reason: a plain case - a house called after one of the people in it, nobody bound to the player,
                    // not the house the player stands in.
                    if (here.Count == 0 || k == inside || here.Exists(NpcRomance.IsBonded) || NpcHouseName.NamedAfterAbsent(name, here) ||
                        !name.EndsWith("'s house"))
                        continue;
                    key = k;
                    family = here;
                    label = name;
                    break;
                }
                if (key == 0)
                {
                    NpcLifeLive.Say("the check on house names was NOT RUN - no house of the game's own here is lived in and called after one of its people");
                    return;
                }
                // 1. an old name left on the map is put right
                gps.DiscoverBuilding(key, Stale);
                bool wasStale = OnMap(gps, key) == Stale;
                NpcHouseName.Publish(key, false);
                string map1 = OnMap(gps, key), door1 = NpcEmptyHomeDoor.OwnerLabel(key);
                bool right = wasStale && map1 == label && door1 == label;
                // 2. a newcomer joins: lives under the house's name, the house keeps it
                // Reason: she comes with the name of the room she rented - a name from elsewhere must not stick.
                NpcProfile comer = Make("987665|n2", "Check Newcomer", town, 0, "a rented room in " + town);
                NpcHomes.Take(comer, key);
                string map2 = OnMap(gps, key);
                bool joined = comer.HomeName == label && map2 == label && NpcEmptyHomeDoor.OwnerLabel(key) == label;
                // 3. the family is gone, the newcomer stays: after the town's repair the house is called after her
                var keys = new List<int>();
                var names = new List<string>();
                foreach (NpcProfile p in family)
                {
                    keys.Add(p.HomeKey);
                    names.Add(p.HomeName);
                    p.HomeKey = 0;
                    p.HomeName = "";
                }
                NpcHouseholds.Heal(NpcWorldStore.Town(region, town), NpcProfileStore.AllInTown(region, town), dir);
                string hers = comer.Name + "'s house", map3 = OnMap(gps, key), door3 = NpcEmptyHomeDoor.OwnerLabel(key);
                bool renamed = comer.HomeKey == key && comer.HomeName == hers && map3 == hers && door3 == hers;
                // Reason: an owner whose new house is finished but does not stand yet carries its name while still
                // living in the old house - the old house must not be shown under the new one's name.
                Project built = ts.Projects == null ? null : ts.Projects.Find(pr => pr != null && pr.TemplateKey != key &&
                    !string.IsNullOrEmpty(pr.Name) && (pr.Kind == "house" || pr.Kind == NpcPublicWorks.TownHouse));
                string map3b = hers;
                if (built != null)
                {
                    comer.HomeName = built.Name;
                    NpcHouseName.Publish(key, false);
                    map3b = OnMap(gps, key);
                    comer.HomeName = hers;
                }
                renamed = renamed && map3b == hers;
                // 4. nobody lives there: the game's own name is back
                comer.HomeKey = 0;
                comer.HomeName = "";
                NpcHouseName.Publish(key, false);
                PlayerGPS.DiscoveredBuilding db;
                gps.GetDiscoveredBuilding(key, out db);
                string map4 = db.displayName ?? "", door4 = NpcEmptyHomeDoor.OwnerLabel(key);
                bool empty = map4 != "" && !map4.EndsWith("'s house") && !db.isOverrideName && door4 == map4;
                // 5. a person of another town and a dead person on the same key do not name it
                NpcProfile far = Make("987666|n2", "Faraway Stranger", "Checkfar", key, "Faraway Stranger's house");
                NpcProfile ghost = Make("987667|n2", "Check Ghost", town, key, "Check Ghost's house");
                ghost.Status = "dead";
                NpcHouseName.Publish(key, false);
                string map5 = OnMap(gps, key), door5 = NpcEmptyHomeDoor.OwnerLabel(key);
                bool others = map5 == map4 && door5 == map4;
                // back as it was: the made people leave, the family is home again
                far.Status = "exiled";
                far.HomeKey = 0;
                ghost.HomeKey = 0;
                comer.Status = "exiled";
                for (int i = 0; i < family.Count; i++)
                {
                    family[i].HomeKey = keys[i];
                    family[i].HomeName = names[i];
                }
                NpcHouseName.Publish(key, false);
                string map6 = OnMap(gps, key);
                // 6. the one the house is called after dies and leaves it to an heir who lives there: the heir's house
                NpcProfile head = family.Find(p => label == p.Name + "'s house");
                NpcProfile heir = Make("987668|n2", "Check Heir", town, key, label);
                string headStatus = head.Status, heirs = heir.Name + "'s house";
                head.Status = "dead";
                NpcSuccession.PassHome(head, heir, NpcWorldStore.Town(region, town));
                string map7 = OnMap(gps, key), door7 = NpcEmptyHomeDoor.OwnerLabel(key);
                bool inherited = heir.HomeName == heirs && map7 == heirs && door7 == heirs &&
                                 family.TrueForAll(p => p == head || p.HomeName == heirs);
                heir.Status = "exiled";
                heir.HomeKey = 0;
                head.Status = headStatus;
                for (int i = 0; i < family.Count; i++)
                {
                    family[i].HomeKey = keys[i];
                    family[i].HomeName = names[i];
                }
                NpcHouseName.Publish(key, false);
                string map8 = OnMap(gps, key);
                NpcLifeLive.Check(What, right && joined && renamed && empty && others && inherited && map6 == label && map8 == label,
                    "building " + key + ", the home of " + family.Count + " (" + family[0].Name + "), called '" + label + "'; with '" + Stale +
                    "' left on the map: after the name was set the map says '" + map1 + "', the door '" + door1 + "' (right=" + right +
                    "); " + comer.Name + " moves in: her home by name '" + label + "'=" + (comer.Name != "" && joined) + ", the map still '" + map2 +
                    "'; the family gone and she stays: after the town's repair the map says '" + map3 + "', the door '" + door3 + "'" +
                    (built != null ? ", and while she carries the name of a house the town built ('" + built.Name + "') the map says '" + map3b + "'" : "") +
                    " (right=" + renamed +
                    "); nobody lives there: the map says '" + map4 + "', the door '" + door4 + "' (the game's own name=" + empty +
                    "); a person of another town and a dead person on the same key: the map says '" + map5 + "', the door '" + door5 +
                    "' (not named after them=" + others + "); the family home again: the map says '" + map6 + "'; " + head.Name +
                    " dies and " + heir.Name + ", who lives there, inherits: the map says '" + map7 + "', the door '" + door7 +
                    "', the household's name with it (right=" + inherited + "); all as it was: the map says '" + map8 + "'");
            }
            catch (Exception ex)
            {
                NpcLifeLive.Check(What, false, ex.ToString());
            }
        }
    }
}
