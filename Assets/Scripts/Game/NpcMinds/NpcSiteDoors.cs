// NPC Minds - each built site gets its own door key so it does not open another building's rooms.
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static class NpcSiteDoors
    {
        static bool loggedMiss;
        static int cachedDoor, cachedMap;
        static Project cachedSite;

        /// <summary>Key used on this site's copied doors. Not a vanilla building, so the interior scene is its own.</summary>
        public static int KeyOf(Project pr)
        {
            if (pr == null || pr.Id <= 0)
                return 0;
            // Reason: real keys are packed layout+record and top out near 1<<24; this range never hits them.
            return (3 << 24) + pr.Id;
        }

        /// <summary>True for a built site's own door key (registered by Mark), never a real town plan.</summary>
        public static bool IsSiteKey(int key)
        {
            return key >= (3 << 24);
        }

        /// <summary>True when the standing mesh still opens a vanilla or wrong building.</summary>
        public static bool DoorMismatch(GameObject go, Project pr)
        {
            if (go == null || pr == null || !NpcSiteModel.Enterable(pr))
                return false;
            int want = pr.TemplateKey != 0 && NpcSiteModel.FitsKey(pr, pr.TemplateKey) ? KeyOf(pr) : 0;
            DaggerfallStaticDoors have = go.GetComponent<DaggerfallStaticDoors>();
            int got = have != null && have.Doors != null && have.Doors.Length > 0 ? have.Doors[0].buildingKey : 0;
            return got != want;
        }

        public static Project Find(TownSim ts, int doorKey)
        {
            if (ts == null || ts.Projects == null || doorKey == 0)
                return null;
            return ts.Projects.Find(p => p != null && KeyOf(p) == doorKey &&
                                         (p.Status == "done" || p.Status == "building"));
        }

        /// <summary>The built site whose door the player just used, or null for a vanilla building.</summary>
        public static Project SiteOf(int doorKey)
        {
            PlayerGPS gps = GameManager.Instance != null ? GameManager.Instance.PlayerGPS : null;
            int map = gps != null ? gps.CurrentMapID : 0;
            if (doorKey == cachedDoor && map == cachedMap && cachedSite != null)
                return cachedSite;
            TownSim ts = gps != null && gps.CurrentLocation.Loaded
                ? NpcSimStore.Town(gps.CurrentRegionName, gps.CurrentLocation.Name) : null;
            Project found = Find(ts, doorKey);
            // Reason: a miss while the town was still loading must not stick to this door for the whole visit.
            if (found != null)
            {
                cachedDoor = doorKey;
                cachedMap = map;
                cachedSite = found;
            }
            return found;
        }

        /// <summary>True when this person lives in the building the player is standing in.</summary>
        public static bool LivesHere(NpcProfile p, int door)
        {
            if (p == null || door == 0)
                return false;
            // Reason: the family of a built house carries the borrowed plan's key - in the house the plan came from
            // they are strangers, and that house's own family is at home there.
            if (p.HomeKey != 0 && p.HomeKey == door)
            {
                // Reason: the site's own key exists as soon as the house is planned. Living there starts when it is finished.
                if (IsSiteKey(door))
                {
                    Project own = SiteOf(door);
                    return own != null && own.Status == "done";
                }
                return BuiltOn(p, door, true) == null;
            }
            Project site = SiteOf(door);
            if (site == null || (site.Kind != "house" && site.Kind != NpcPublicWorks.TownHouse))
                return false;
            if (site.Status != "done")
                return false;
            // Reason: the recorded owner of this build lives here even if an old HomeKey drifted.
            if (!string.IsNullOrEmpty(site.OwnerKey) && p.Key == site.OwnerKey)
                return true;
            // Reason: residents are stored on the borrowed plan key; the door they walk through is this site's own key.
            // The house name splits two homes that reused the same plan.
            if (p.HomeKey == 0 || p.HomeKey != site.TemplateKey)
                return false;
            return string.IsNullOrEmpty(p.HomeName) || p.HomeName == site.Name;
        }

        /// <summary>The built site on this borrowed plan that is this person's home (or workplace), by the same rules
        /// LivesHere / WorksHere use at the site's own door; null when they belong to the building the plan came from.</summary>
        public static Project BuiltOn(NpcProfile p, int planKey, bool home)
        {
            // Reason: building keys repeat from town to town - the built houses that count are those of the person's own town.
            TownSim ts = TownOf(p);
            if (p == null || planKey == 0 || ts == null || ts.Projects == null)
                return null;
            foreach (Project pr in ts.Projects)
            {
                if (pr == null || pr.TemplateKey != planKey || (pr.Status != "done" && pr.Status != "building"))
                    continue;
                bool house = pr.Kind == "house" || pr.Kind == NpcPublicWorks.TownHouse;
                if (house != home)
                    continue;
                if (home ? ((!string.IsNullOrEmpty(pr.OwnerKey) && p.Key == pr.OwnerKey) || string.IsNullOrEmpty(p.HomeName) || p.HomeName == pr.Name)
                         : (string.IsNullOrEmpty(pr.Name) || p.WorkName == pr.Name))
                    return pr;
            }
            return null;
        }

        /// <summary>
        /// The key of the door of the house this person lives in: the own door of a house the town built, else
        /// the game's house under their home key; 0 when they have no house.
        /// </summary>
        public static int HomeDoor(NpcProfile p)
        {
            if (p == null || p.HomeKey == 0)
                return 0;
            // Reason: the family of a built house is recorded on the key of the plan it borrowed (D24). Whatever
            // is done "at their home" - a shared home, a night there, a walk or a meeting there - is done at the
            // house they live in, not at the house the plan came from.
            Project site = BuiltOn(p, p.HomeKey, true);
            return site != null && site.Status == "done" ? KeyOf(site) : p.HomeKey;
        }

        /// <summary>
        /// The key of the door of the building this person works in: the own door of a shop or hall the town built,
        /// else the game's building under their work key; 0 when they have no workplace.
        /// </summary>
        public static int WorkDoor(NpcProfile p)
        {
            if (p == null || p.WorkKey == 0)
                return 0;
            // Reason: the staff of a built shop or hall are recorded on the key of the plan it borrowed (D24).
            // Whatever is done "at their work" is done at that building, not at the one the plan came from.
            Project site = BuiltOn(p, p.WorkKey, false);
            return site != null && site.Status == "done" ? KeyOf(site) : p.WorkKey;
        }

        static SimState townState;
        static string townKey;
        static TownSim townFound;

        /// <summary>The town record of the town this person lives in; null when the town has none (never makes one).</summary>
        static TownSim TownOf(NpcProfile p)
        {
            SimState state = NpcSimStore.State;
            if (p == null || state == null || state.Towns == null)
                return null;
            string key = p.Region + "|" + p.Town;
            // Reason: asked once per person in loops over a whole town - remember the last answer of this game.
            if (state != townState || key != townKey || townFound == null)
            {
                townState = state;
                townKey = key;
                townFound = state.Towns.Find(x => x != null && x.Key == key);
            }
            return townFound;
        }

        /// <summary>True when this person's workplace is the building the player is standing in.</summary>
        public static bool WorksHere(NpcProfile p, int door)
        {
            if (p == null || p.WorkKey == 0 || door == 0)
                return false;
            // Reason: as for homes - the staff of a built shop or hall do not stand in the building its plan came from.
            if (p.WorkKey == door)
            {
                if (IsSiteKey(door))
                {
                    Project own = SiteOf(door);
                    return own != null && own.Status == "done";
                }
                return BuiltOn(p, door, false) == null;
            }
            Project site = SiteOf(door);
            if (site == null || site.Kind == "house" || site.Kind == NpcPublicWorks.TownHouse)
                return false;
            if (site.Status != "done")
                return false;
            if (p.WorkKey != site.TemplateKey)
                return false;
            return string.IsNullOrEmpty(site.Name) || p.WorkName == site.Name;
        }

        /// <summary>Register the site's own key (right building type) and name it. Does not rename the vanilla source.</summary>
        public static bool Mark(Project pr)
        {
            if (pr == null || pr.TemplateKey == 0 || !NpcSiteModel.Enterable(pr))
                return false;
            BuildingDirectory dir = GameManager.Instance != null && GameManager.Instance.StreamingWorld != null
                ? GameManager.Instance.StreamingWorld.GetCurrentBuildingDirectory() : null;
            PlayerGPS gps = GameManager.Instance != null ? GameManager.Instance.PlayerGPS : null;
            if (dir == null || gps == null)
                return false;
            // Reason: older packs stamped "town hall" onto the real shop key; drop that so the herbalist shop is itself.
            PlayerGPS.DiscoveredBuilding oldName;
            if (!string.IsNullOrEmpty(pr.Name) && gps.GetDiscoveredBuilding(pr.TemplateKey, out oldName) &&
                oldName.displayName == pr.Name)
                gps.UndiscoverBuilding(pr.TemplateKey);
            BuildingSummary src;
            if (!dir.GetBuildingSummary(pr.TemplateKey, out src))
                return false;
            int key = KeyOf(pr);
            src.buildingKey = key;
            src.FactionId = 0;
            if (pr.Kind == "house" || pr.Kind == NpcPublicWorks.TownHouse)
            {
                if (!RMBLayout.IsResidence(src.BuildingType))
                    src.BuildingType = DFLocation.BuildingTypes.House1;
            }
            else if (pr.Kind == NpcWorksPick.Hall || pr.Kind == NpcWorksPick.Guildhall)
            {
                // Reason: hall/guild keep a civic type even if an old save borrowed a shop block.
                if (src.BuildingType != DFLocation.BuildingTypes.Palace &&
                    src.BuildingType != DFLocation.BuildingTypes.GuildHall &&
                    src.BuildingType != DFLocation.BuildingTypes.Temple)
                    src.BuildingType = DFLocation.BuildingTypes.Palace;
            }
            if (!Put(dir, src))
                return false;
            if (!string.IsNullOrEmpty(pr.Name))
                gps.DiscoverBuilding(key, pr.Name);
            return true;
        }

        static bool Put(BuildingDirectory dir, BuildingSummary sum)
        {
            FieldInfo field = typeof(BuildingDirectory).GetField("buildingDict", BindingFlags.Instance | BindingFlags.NonPublic);
            Dictionary<int, BuildingSummary> dict = field != null ? field.GetValue(dir) as Dictionary<int, BuildingSummary> : null;
            if (dict == null)
            {
                if (!loggedMiss)
                {
                    loggedMiss = true;
                    Debug.LogWarning("NPC Minds site doors: could not register a private building key.");
                }
                return false;
            }
            dict[sum.buildingKey] = sum;
            return true;
        }

        /// <summary>Drop the people that came with the copied plan so each house is not staffed by the same faces.</summary>
        public static void QuietCopy(DaggerfallInterior interior, Project pr)
        {
            if (interior == null || pr == null)
                return;
            // Reason: the copied plan brings its own residents (a herbalist, barn hands). The people who belong
            // here are spawned from the town, so those faces must not stand in as well.
            Transform people = interior.transform.Find("People Flats");
            if (people != null)
                people.gameObject.SetActive(false);
        }

        /// <summary>
        /// In a vanilla house that has simulated residents, hide the stock residents (not quest people).
        /// Reason: random stock faces stood in every home while the real household was at work or asleep elsewhere.
        /// </summary>
        public static int QuietResidence(DaggerfallInterior interior, int buildingKey)
        {
            GameManager gm = GameManager.Instance;
            if (interior == null || !IsResidence(buildingKey))
                return 0;
            string region = gm.PlayerGPS.CurrentRegionName, town = gm.PlayerGPS.CurrentLocation.Name;
            bool lived = NpcProfileStore.AllInTown(region, town).Exists(p => p.Status != "dead" && p.Status != "exiled" && LivesHere(p, buildingKey));
            Transform people = interior.transform.Find("People Flats");
            if (!lived || people == null)
                return 0;
            int hidden = 0;
            foreach (StaticNPC n in people.GetComponentsInChildren<StaticNPC>(true))
            {
                // Reason: a figure with a profile is a real resident; WorldPresence shows them by their own schedule.
                // An unprofiled stock child is not in the simulated household either, so it goes with the other faces.
                if (n == null || NpcTarget.IsQuestNpc(n) || NpcProfileStore.FindByKey(NpcTarget.KeyOf(n)) != null)
                    continue;
                n.gameObject.SetActive(false);
                hidden++;
            }
            Debug.Log("NPC Minds residence " + buildingKey + ": hid " + hidden + " faces nobody in town owns; the household shows by schedule.");
            return hidden;
        }

        /// <summary>True for an ordinary house (House1..House6) in the loaded town.</summary>
        public static bool IsResidence(int buildingKey)
        {
            GameManager gm = GameManager.Instance;
            if (buildingKey == 0 || !gm.PlayerGPS.CurrentLocation.Loaded || gm.StreamingWorld == null)
                return false;
            BuildingDirectory dir = gm.StreamingWorld.GetCurrentBuildingDirectory();
            BuildingSummary sum;
            return dir != null && dir.GetBuildingSummary(buildingKey, out sum) &&
                   sum.BuildingType >= DFLocation.BuildingTypes.House1 && sum.BuildingType <= DFLocation.BuildingTypes.House6;
        }
    }
}
