// NPC Minds - unique map/interior names for built sites, and keep house entries from acting as taverns.
// Reason: borrowed TemplateKeys keep vanilla NameSeed ("Residence" / tavern names); DiscoverBuilding override fixes that.
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static class NpcSiteLabels
    {
        static bool hooked;

        public static void Hook()
        {
            if (hooked)
                return;
            hooked = true;
            // Reason: PlayerActivate sets discovery + tavern flags before TransitionInterior; patch just before layout.
            PlayerEnterExit.OnPreTransition += OnPreEnter;
            PlayerEnterExit.OnTransitionInterior += OnEntered;
            // Reason: loading a save inside a building rebuilds the interior without OnTransitionInterior, so the
            // copied plan's stock residents stood in built sites and houses whose household was out.
            DaggerfallWorkshop.Game.Serialization.SaveLoadManager.OnLoad += OnLoaded;
        }

        static void OnLoaded(DaggerfallWorkshop.Game.Serialization.SaveData_v1 data)
        {
            PlayerEnterExit pee = GameManager.Instance.PlayerEnterExit;
            if (pee == null || !pee.IsPlayerInsideBuilding || pee.Interior == null)
                return;
            int key = pee.BuildingDiscoveryData.buildingKey;
            NpcHouseholds.HealOnce(null);
            Project pr = Find(key);
            if (pr != null)
            {
                NpcSiteDoors.QuietCopy(pee.Interior, pr);
                NpcSiteStaff.HealShopDuty(pr);
            }
            else
                NpcSiteDoors.QuietResidence(pee.Interior, key);
        }

        static void OnPreEnter(PlayerEnterExit.TransitionEventArgs args)
        {
            if (args == null || args.TransitionType != PlayerEnterExit.TransitionType.ToBuildingInterior)
                return;
            StaticDoor door = args.StaticDoor;
            if (door.buildingKey == 0)
                return;
            Project pr = Find(door.buildingKey);
            if (pr == null)
                return;
            PlayerEnterExit pee = GameManager.Instance.PlayerEnterExit;
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            if (pee == null || gps == null)
                return;
            NpcSiteDoors.Mark(pr);
            // Reason: map + HUD + talk must show "Barbara's house", not the borrowed block's NameSeed.
            if (!string.IsNullOrEmpty(pr.Name))
                gps.DiscoverBuilding(NpcSiteDoors.KeyOf(pr), pr.Name);
            PlayerGPS.DiscoveredBuilding db;
            if (gps.GetDiscoveredBuilding(NpcSiteDoors.KeyOf(pr), out db))
            {
                if (!string.IsNullOrEmpty(pr.Name))
                    db.displayName = pr.Name;
                pee.BuildingDiscoveryData = db;
            }
            bool home = pr.Kind == "house" || pr.Kind == NpcPublicWorks.TownHouse;
            bool shop = pr.Kind == "shop";
            bool civic = pr.Kind == NpcWorksPick.Hall || pr.Kind == NpcWorksPick.Guildhall ||
                         pr.Kind == NpcPublicWorks.Watchhouse;
            // Reason: house TemplateKey must never leave the player "inside a tavern" (wrong services/NPCs).
            if (home || civic)
            {
                pee.IsPlayerInsideTavern = false;
                pee.IsPlayerInsideResidence = home;
                pee.IsPlayerInsideOpenShop = false;
            }
            else if (shop)
            {
                pee.IsPlayerInsideTavern = false;
                pee.IsPlayerInsideResidence = false;
            }
        }

        static void OnEntered(PlayerEnterExit.TransitionEventArgs args)
        {
            if (args == null || args.DaggerfallInterior == null)
                return;
            // Reason: the site tick skips indoors; repair households before this house shows who lives in it.
            NpcHouseholds.HealOnce(null);
            Project pr = Find(args.StaticDoor.buildingKey);
            if (pr != null)
            {
                NpcSiteDoors.QuietCopy(args.DaggerfallInterior, pr);
                // Reason: F-interior-gen — each built site gets its own seeded rooms, not a borrowed barn/tavern look.
                NpcSiteInterior.Apply(args.DaggerfallInterior, pr);
                // Reason: shop owners sometimes keep a hall WorkKey; put them back when the player opens their shop.
                NpcSiteStaff.HealShopDuty(pr);
            }
            else
                NpcSiteDoors.QuietResidence(args.DaggerfallInterior, args.StaticDoor.buildingKey);
        }

        /// <summary>Mark every enterable finished site under its project name (map + later door clicks).</summary>
        public static int Publish(TownSim ts)
        {
            if (ts == null || ts.Projects == null)
                return 0;
            PlayerGPS gps = GameManager.Instance != null ? GameManager.Instance.PlayerGPS : null;
            if (gps == null || !gps.CurrentLocation.Loaded)
                return 0;
            int n = 0;
            foreach (Project pr in ts.Projects)
            {
                if (pr == null || pr.Status != "done" || pr.TemplateKey == 0 || !NpcSiteModel.Enterable(pr))
                    continue;
                if (string.IsNullOrEmpty(pr.Name))
                    continue;
                try
                {
                    if (NpcSiteDoors.Mark(pr))
                        n++;
                }
                catch { }
            }
            return n;
        }

        public static Project Find(int buildingKey)
        {
            if (buildingKey == 0)
                return null;
            PlayerGPS gps = GameManager.Instance != null ? GameManager.Instance.PlayerGPS : null;
            if (gps == null || !gps.CurrentLocation.Loaded)
                return null;
            TownSim ts = NpcSimStore.Town(gps.CurrentRegionName, gps.CurrentLocation.Name);
            if (ts == null || ts.Projects == null)
                return null;
            Project own = NpcSiteDoors.Find(ts, buildingKey);
            if (own != null)
                return own;
            // Reason: only one project may claim a vanilla key; shared keys used to rename the herbalist's shop.
            return ts.Projects.Find(p => p != null && p.TemplateKey == buildingKey && p.TemplateKey != 0 &&
                                         (p.Status == "done" || p.Status == "building") &&
                                         !SharedKey(ts, p));
        }

        static bool SharedKey(TownSim ts, Project pr)
        {
            int n = 0;
            foreach (Project o in ts.Projects)
                if (o != null && o.TemplateKey == pr.TemplateKey && o.TemplateKey != 0 &&
                    (o.Status == "done" || o.Status == "building"))
                    n++;
            return n > 1;
        }

        /// <summary>Chord: Barbara (or first home) type/name/doors — ok when House* + unique name + doors present.</summary>
        public static string Test(TownSim ts)
        {
            if (ts == null)
                return "houses ok=False";
            BuildingDirectory dir = GameManager.Instance.StreamingWorld.GetCurrentBuildingDirectory();
            DaggerfallLocation loc = GameManager.Instance.StreamingWorld.CurrentPlayerLocationObject;
            Project home = null;
            foreach (Project pr in ts.Projects)
                if (pr != null && pr.Status == "done" && (pr.Kind == "house" || pr.Kind == NpcPublicWorks.TownHouse) &&
                    pr.Name != null && pr.Name.IndexOf("Barbara") >= 0)
                { home = pr; break; }
            if (home == null)
                foreach (Project pr in ts.Projects)
                    if (pr != null && pr.Status == "done" && (pr.Kind == "house" || pr.Kind == NpcPublicWorks.TownHouse) &&
                        pr.TemplateKey != 0)
                    { home = pr; break; }
            string type = "none";
            bool fit = false, doors = false, named = false, tavern = false;
            if (home != null && dir != null)
            {
                BuildingSummary s;
                if (dir.GetBuildingSummary(home.TemplateKey, out s))
                {
                    type = s.BuildingType.ToString();
                    tavern = s.BuildingType == DFLocation.BuildingTypes.Tavern;
                    fit = NpcSiteModel.FitsKey(home, home.TemplateKey);
                }
                named = !string.IsNullOrEmpty(home.Name) && home.Name.IndexOf("'s house") >= 0;
                StaticBuilding b;
                List<StaticDoor> d;
                doors = loc != null && NpcSiteBuild.FindTemplate(loc, home.TemplateKey, out b, out d) && d != null && d.Count > 0;
                Publish(ts);
            }
            int enter = 0, noDoor = 0;
            if (loc != null)
                foreach (Project pr in ts.Projects)
                {
                    if (pr == null || pr.Status != "done" || !NpcSiteModel.Enterable(pr))
                        continue;
                    StaticBuilding b2;
                    List<StaticDoor> d2;
                    if (pr.TemplateKey != 0 && NpcSiteBuild.FindTemplate(loc, pr.TemplateKey, out b2, out d2) && d2 != null && d2.Count > 0)
                        enter++;
                    else
                        noDoor++;
                }
            bool entered = false;
            string inside = "";
            if (home != null && doors)
                entered = NpcSites.TryEnter(home);
            if (entered)
            {
                PlayerEnterExit pee = GameManager.Instance.PlayerEnterExit;
                inside = pee != null ? ((pee.BuildingDiscoveryData.displayName ?? "") +
                                        " tavernFlag=" + pee.IsPlayerInsideTavern) : "";
            }
            // Reason: mesh-only civic works stay doorless on purpose; ok when the house itself enters uniquely named.
            bool ok = home != null && fit && !tavern && named && doors && entered &&
                      inside.IndexOf("tavernFlag=True") < 0 && inside.IndexOf("'s house") >= 0;
            string result = "houses who=" + (home != null ? home.Name : "") + " type=" + type + " fit=" + fit +
                            " tavern=" + tavern + " named=" + named + " doors=" + doors +
                            " enter=" + enter + " noDoor=" + noDoor + " wentIn=" + entered +
                            " inside=" + inside + " ok=" + ok;
            try
            {
                string path = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(path))
                    Directory.CreateDirectory(path);
                File.WriteAllText(Path.Combine(path, "house_sites_test.txt"), result);
            }
            catch { }
            return result;
        }

        /// <summary>LAST map names: unique shop/house/tavern labels + DiscoverBuilding publish count.</summary>
        public static string TestMapNames(TownSim ts)
        {
            if (ts == null)
                return "mapNames ok=False";
            NpcSiteModel.HealNames(ts);
            int homes = 0, shops = 0, pubs = 0, unique = 0;
            var seen = new HashSet<string>();
            foreach (Project pr in ts.Projects)
            {
                if (pr == null || pr.Status != "done" || string.IsNullOrEmpty(pr.Name))
                    continue;
                string k = pr.Kind ?? "";
                if (k == "house" || k == NpcPublicWorks.TownHouse)
                    homes++;
                else if (k == "shop")
                    shops++;
                else if (k == "tavern")
                    pubs++;
                if (!seen.Add(pr.Name))
                    continue;
                unique++;
            }
            int published = Publish(ts);
            bool ok = unique >= homes + shops + pubs && published >= 0 &&
                      (homes == 0 || ts.Projects.Exists(p => p != null && p.Status == "done" &&
                       (p.Kind == "house" || p.Kind == NpcPublicWorks.TownHouse) &&
                       p.Name != null && p.Name.IndexOf("'s house") >= 0));
            string result = "mapNames homes=" + homes + " shops=" + shops + " taverns=" + pubs +
                            " unique=" + unique + " published=" + published + " ok=" + ok;
            try
            {
                string path = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(path))
                    Directory.CreateDirectory(path);
                File.WriteAllText(Path.Combine(path, "map_names_test.txt"), result);
            }
            catch { }
            return result;
        }
    }
}
