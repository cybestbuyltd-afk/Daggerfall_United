// NPC Minds - F-empty-home-door: empty residences lock; Info shows owner; activate asks break-in.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static class NpcEmptyHomeDoor
    {
        static bool hooked;
        static Transform pendingOwner;
        static StaticDoor pendingDoor;
        static Transform aimOwner;
        static StaticDoor aimDoor;
        static int aimKey;
        static float lastHoverAt;
        static string lastHover;

        public static void Hook()
        {
            if (hooked)
                return;
            hooked = true;
            // Reason: PlayerActivate hooks ship after a player rebuild; until then Harmony patches the stock methods.
            if (!TryAssignCoreHooks())
                TryHarmonyPatches();
        }

        /// <summary>True when at least one resident OughtToBeHome for this door key.</summary>
        public static bool AnyoneHome(int buildingKey)
        {
            if (buildingKey == 0 || !NpcSiteDoors.IsResidence(buildingKey))
                return false;
            PlayerGPS gps = GameManager.Instance != null ? GameManager.Instance.PlayerGPS : null;
            if (gps == null || !gps.CurrentLocation.Loaded)
                return false;
            List<NpcProfile> folk = NpcProfileStore.AllInTown(gps.CurrentRegionName, gps.CurrentLocation.Name);
            if (folk == null)
                return false;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || p.Status == "dead" || p.Status == "exiled")
                    continue;
                if (NpcSiteDoors.LivesHere(p, buildingKey) && NpcFamilyLife.OughtToBeHome(p))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// True when people of this town live here, every one of them is out, and nobody is visiting.
        /// A house the simulation does not claim still has the people the game put in it, so it is not empty.
        /// </summary>
        public static bool ClaimedOut(int buildingKey)
        {
            if (buildingKey == 0 || !NpcSiteDoors.IsResidence(buildingKey))
                return false;
            PlayerGPS gps = GameManager.Instance != null ? GameManager.Instance.PlayerGPS : null;
            if (gps == null || !gps.CurrentLocation.Loaded)
                return false;
            List<NpcProfile> folk = NpcProfileStore.AllInTown(gps.CurrentRegionName, gps.CurrentLocation.Name);
            if (folk == null)
                return false;
            bool claimed = false;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || p.Status == "dead" || p.Status == "exiled")
                    continue;
                // Reason: a visitor is standing in the room. The door must not say the house is empty.
                if (WorldPresence.Visiting(p, buildingKey))
                    return false;
                if (!NpcSiteDoors.LivesHere(p, buildingKey))
                    continue;
                claimed = true;
                if (NpcFamilyLife.OughtToBeHome(p))
                    return false;
            }
            return claimed;
        }

        /// <summary>House label for hover / prompts in the town the player is in: site name, household, or the game's name.</summary>
        public static string OwnerLabel(int buildingKey)
        {
            PlayerGPS gps = GameManager.Instance != null ? GameManager.Instance.PlayerGPS : null;
            if (gps == null || !gps.CurrentLocation.Loaded)
                return buildingKey == 0 ? "" : "this house";
            return OwnerLabel(buildingKey, gps.CurrentRegionName, gps.CurrentLocation.Name);
        }

        /// <summary>House label for a door of the named town.</summary>
        public static string OwnerLabel(int buildingKey, string region, string town)
        {
            if (buildingKey == 0)
                return "";
            PlayerGPS gps = GameManager.Instance != null ? GameManager.Instance.PlayerGPS : null;
            bool here = gps != null && gps.CurrentLocation.Loaded && gps.CurrentRegionName == region && gps.CurrentLocation.Name == town;
            Project site = here ? NpcSiteDoors.SiteOf(buildingKey) : null;
            if (site != null && !string.IsNullOrEmpty(site.Name))
                return site.Name;
            // Reason: only the living people of that very town - building keys repeat from town to town, so looking
            // through everybody named a door after a person of another town, and the dead keep no house.
            string label = NpcHouseName.Of(buildingKey, NpcProfileStore.AllInTown(region, town), NpcSimStore.Town(region, town));
            if (label != "")
                return label;
            PlayerGPS.DiscoveredBuilding db;
            if (here && gps.GetDiscoveredBuilding(buildingKey, out db) && !string.IsNullOrEmpty(db.displayName))
            {
                // Reason: nobody lives here - a household's name still on the map is out of date; the game's own stands.
                bool ours = db.isOverrideName && db.displayName.EndsWith("'s house");
                if (!ours)
                    return db.displayName;
                if (!string.IsNullOrEmpty(db.oldDisplayName))
                    return db.oldDisplayName;
            }
            return "this house";
        }

        /// <summary>Info-mode hover + intercept Activate on empty locked residences (Harmony fallback).</summary>
        public static void Tick()
        {
            if (!GameManager.HasInstance || GameManager.Instance.PlayerActivate == null)
                return;
            PlayerActivate act = GameManager.Instance.PlayerActivate;
            if (act.CurrentMode != PlayerActivateModes.Info && act.CurrentMode != PlayerActivateModes.Grab)
                return;
            Camera cam = GameManager.Instance.MainCamera;
            if (cam == null)
                return;
            Ray ray = new Ray(cam.transform.position, cam.transform.forward);
            RaycastHit hit;
            if (!Physics.Raycast(ray, out hit, 2.5f))
                return;
            Transform doorOwner;
            DaggerfallStaticDoors doors = act.GetDoors(hit.transform, out doorOwner);
            StaticDoor door;
            if (doors == null || !doors.HasHit(hit.point, out door) || door.doorType != DoorTypes.Building)
                return;
            if (!NpcSiteDoors.IsResidence(door.buildingKey))
                return;
            aimOwner = doorOwner;
            aimDoor = door;
            aimKey = door.buildingKey;
            string label = OwnerLabel(door.buildingKey);
            if (string.IsNullOrEmpty(label))
                return;
            label = label + DoorNote(door.buildingKey);
            if (act.CurrentMode == PlayerActivateModes.Info &&
                (label != lastHover || Time.realtimeSinceStartup - lastHoverAt > 1.2f))
            {
                lastHover = label;
                lastHoverAt = Time.realtimeSinceStartup;
                DaggerfallUI.AddHUDText(label);
            }
        }

        static bool TryAssignCoreHooks()
        {
            try
            {
                FieldInfo unlock = typeof(PlayerActivate).GetField("ResidenceUnlockOverride",
                    BindingFlags.Public | BindingFlags.Static);
                FieldInfo info = typeof(PlayerActivate).GetField("ResidenceInfoName",
                    BindingFlags.Public | BindingFlags.Static);
                FieldInfo locked = typeof(PlayerActivate).GetField("TryResidenceLockedActivate",
                    BindingFlags.Public | BindingFlags.Static);
                if (unlock == null || info == null || locked == null)
                    return false;
                unlock.SetValue(null, (Func<BuildingSummary, bool?>)UnlockOverride);
                info.SetValue(null, (Func<int, string>)InfoName);
                locked.SetValue(null, (Func<int, Transform, StaticDoor, bool>)TryLockedActivate);
                Debug.Log("NPC Minds empty-home: core PlayerActivate hooks bound.");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("NPC Minds empty-home hooks: " + ex.Message);
                return false;
            }
        }

        static void TryHarmonyPatches()
        {
            try
            {
                Assembly harm = null;
                foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (a.GetName().Name == "0Harmony") { harm = a; break; }
                }
                if (harm == null)
                {
                    string[] paths = new string[] {
                        Path.Combine(Application.streamingAssetsPath, "Mods", "0Harmony.dll"),
                        Path.Combine(Application.dataPath, "StreamingAssets", "Mods", "0Harmony.dll"),
                        Path.Combine(Application.dataPath, "..", "StreamingAssets", "Mods", "0Harmony.dll")
                    };
                    for (int i = 0; i < paths.Length; i++)
                    {
                        if (!File.Exists(paths[i]))
                            continue;
                        harm = Assembly.LoadFrom(paths[i]);
                        break;
                    }
                }
                if (harm == null)
                {
                    Debug.LogWarning("NPC Minds empty-home: 0Harmony.dll not found; lock override limited to Tick hover.");
                    return;
                }
                Type harmonyTy = harm.GetType("HarmonyLib.Harmony");
                Type methodTy = harm.GetType("HarmonyLib.HarmonyMethod");
                object harmony = Activator.CreateInstance(harmonyTy, new object[] { "npcminds.emptyhome" });
                MethodInfo patch = null;
                MethodInfo[] methods = harmonyTy.GetMethods(BindingFlags.Public | BindingFlags.Instance);
                for (int i = 0; i < methods.Length; i++)
                {
                    if (methods[i].Name != "Patch" || methods[i].GetParameters().Length < 2)
                        continue;
                    patch = methods[i];
                    break;
                }
                if (patch == null)
                    throw new Exception("Harmony.Patch not found");
                ConstructorInfo hmCtor = methodTy.GetConstructor(new Type[] { typeof(MethodInfo) });
                MethodInfo orig = typeof(PlayerActivate).GetMethod("BuildingIsUnlocked",
                    BindingFlags.Public | BindingFlags.Instance);
                MethodInfo postfix = typeof(NpcEmptyHomeDoor).GetMethod("BuildingIsUnlockedPostfix",
                    BindingFlags.Static | BindingFlags.NonPublic);
                object harmPost = hmCtor.Invoke(new object[] { postfix });
                // Reason: Patch(original, prefix, postfix, ...) — pass postfix in slot 2.
                ParameterInfo[] pars = patch.GetParameters();
                object[] args = new object[pars.Length];
                args[0] = orig;
                for (int i = 1; i < args.Length; i++)
                    args[i] = null;
                if (pars.Length >= 3)
                    args[2] = harmPost;
                else
                    args[1] = harmPost;
                patch.Invoke(harmony, args);
                MethodInfo popup = typeof(DaggerfallUI).GetMethod("PopupMessage",
                    BindingFlags.Public | BindingFlags.Instance, null, new Type[] { typeof(string) }, null);
                MethodInfo popupPre = typeof(NpcEmptyHomeDoor).GetMethod("PopupMessagePrefix",
                    BindingFlags.Static | BindingFlags.NonPublic);
                if (popup != null && popupPre != null && pars.Length >= 2)
                {
                    object[] preArgs = new object[pars.Length];
                    preArgs[0] = popup;
                    for (int i = 1; i < preArgs.Length; i++)
                        preArgs[i] = null;
                    preArgs[1] = hmCtor.Invoke(new object[] { popupPre });
                    patch.Invoke(harmony, preArgs);
                }
                Debug.Log("NPC Minds empty-home: Harmony BuildingIsUnlocked+Popup patched.");
            }
            catch (Exception ex)
            {
                Exception inner = ex.InnerException != null ? ex.InnerException : ex;
                Debug.LogWarning("NPC Minds empty-home Harmony: " + inner.Message);
            }
        }

        // Reason: Harmony postfix; keep signature exact for reflection create.
        static void BuildingIsUnlockedPostfix(BuildingSummary buildingSummary, ref bool __result)
        {
            if (__result == false || buildingSummary.buildingKey == 0)
                return;
            if (buildingSummary.BuildingType < DFLocation.BuildingTypes.House1 ||
                buildingSummary.BuildingType > DFLocation.BuildingTypes.House6)
                return;
            // Reason: locking every house the schedule calls empty also locked houses the game still
            // staffs. The break-in question then appeared while a person was standing inside.
            if (ClaimedOut(buildingSummary.buildingKey))
                __result = false;
        }

        // Reason: stock locked popup → break-in Yes/No when the aimed door is an empty home.
        // Parameter name must match DaggerfallUI.PopupMessage(string text) for Harmony.
        static bool PopupMessagePrefix(string text)
        {
            string locked = TextManager.Instance != null
                ? TextManager.Instance.GetLocalizedText("lockedExteriorDoor") : null;
            if (string.IsNullOrEmpty(locked) || text != locked)
                return true;
            if (aimKey == 0 || aimOwner == null || !ClaimedOut(aimKey))
                return true;
            if (!NpcSiteDoors.IsResidence(aimKey))
                return true;
            ShowBreakIn(aimKey, aimOwner, aimDoor);
            return false;
        }

        static bool? UnlockOverride(BuildingSummary summary)
        {
            if (summary.buildingKey == 0)
                return null;
            if (summary.BuildingType < DFLocation.BuildingTypes.House1 ||
                summary.BuildingType > DFLocation.BuildingTypes.House6)
                return null;
            if (AnyoneHome(summary.buildingKey))
                return DaggerfallUnity.Instance.WorldTime.Now.IsDay ? true : (bool?)false;
            // Reason: no simulated household means the game's own people are home. Leave the door to the clock.
            if (!ClaimedOut(summary.buildingKey))
                return null;
            return false;
        }

        static string InfoName(int buildingKey)
        {
            if (!NpcSiteDoors.IsResidence(buildingKey))
                return null;
            string label = OwnerLabel(buildingKey);
            if (string.IsNullOrEmpty(label) || label == "this house")
                return null;
            return label + DoorNote(buildingKey);
        }

        /// <summary>What the door adds after the house name. Empty when someone will be there to meet.
        /// "no one home" means a household is recorded here and every one of them is out, with no visitor.
        /// "they will not answer" means a resident is home and refuses.</summary>
        public static string DoorNote(int buildingKey)
        {
            if (AnyoneHome(buildingKey))
                return NoneWillAnswer(buildingKey) ? " (they will not answer)" : "";
            return ClaimedOut(buildingKey) ? " (no one home)" : "";
        }

        static bool NoneWillAnswer(int buildingKey)
        {
            PlayerGPS gps = GameManager.Instance != null ? GameManager.Instance.PlayerGPS : null;
            if (gps == null || !gps.CurrentLocation.Loaded)
                return false;
            List<NpcProfile> folk = NpcProfileStore.AllInTown(gps.CurrentRegionName, gps.CurrentLocation.Name);
            if (folk == null)
                return false;
            bool any = false;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || p.Status == "dead" || p.Status == "exiled")
                    continue;
                if (!NpcSiteDoors.LivesHere(p, buildingKey) || !NpcFamilyLife.OughtToBeHome(p))
                    continue;
                any = true;
                if (!NpcProfileStore.Refuses(p))
                    return false;
            }
            return any;
        }

        static bool TryLockedActivate(int buildingKey, Transform doorOwner, StaticDoor door)
        {
            if (!ClaimedOut(buildingKey))
                return false;
            return ShowBreakIn(buildingKey, doorOwner, door);
        }

        static bool ShowBreakIn(int buildingKey, Transform doorOwner, StaticDoor door)
        {
            string who = OwnerLabel(buildingKey);
            pendingOwner = doorOwner;
            pendingDoor = door;
            string name = who == "this house" ? null : who;
            GameManager.Instance.PlayerGPS.DiscoverBuilding(buildingKey, name);
            var ui = DaggerfallUI.UIManager;
            var box = new DaggerfallMessageBox(ui, DaggerfallMessageBox.CommonMessageBoxButtons.YesNo,
                "No one at home at " + who + ". Do you want to break in?");
            box.OnButtonClick += OnBreakInClick;
            box.Show();
            return true;
        }

        static void OnBreakInClick(DaggerfallMessageBox sender, DaggerfallMessageBox.MessageBoxButtons button)
        {
            sender.CloseWindow();
            Transform owner = pendingOwner;
            StaticDoor door = pendingDoor;
            pendingOwner = null;
            if (button != DaggerfallMessageBox.MessageBoxButtons.Yes || owner == null)
                return;
            PlayerActivate activate = GameManager.Instance != null
                ? GameManager.Instance.PlayerActivate : null;
            if (activate == null)
                return;
            // Reason: marking this a crime spawned the city watch, including when someone was actually home to talk to.
            MethodInfo enter = typeof(PlayerActivate).GetMethod("EnterViaDoor",
                BindingFlags.Public | BindingFlags.Instance);
            if (enter != null)
                enter.Invoke(activate, new object[] { owner, door, true });
            else
            {
                // Reason: stock DLL — TransitionInterior is private; use PlayerEnterExit after DiscoverBuilding.
                MethodInfo ti = typeof(PlayerActivate).GetMethod("TransitionInterior",
                    BindingFlags.NonPublic | BindingFlags.Instance);
                if (ti != null)
                    ti.Invoke(activate, new object[] { owner, door, true });
            }
        }
    }
}
