// Test help: "-professionshot" with "-loadsave N" reads whether the profession catalog placed anyone
// in the loaded town. Nothing is saved.
using System.Collections;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Utility;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace DaggerfallWorkshop.Game.Utility
{
    public class LaunchProfessionsShot : MonoBehaviour
    {
        public const string Switch = "-professionshot";

        bool loaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (!SceneControl.HasLaunchArg(Switch))
                return;
            GameObject go = new GameObject("Professions Shot");
            DontDestroyOnLoad(go);
            go.AddComponent<LaunchProfessionsShot>();
        }

        void OnEnable() { SaveLoadManager.OnLoad += OnLoad; }
        void OnDisable() { SaveLoadManager.OnLoad -= OnLoad; }

        void OnLoad(SaveData_v1 saveData)
        {
            if (loaded)
                return;
            loaded = true;
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            GameManager game = null;
            for (int i = 0; i < 90; i++)
            {
                game = GameManager.Instance;
                if (game != null && game.IsPlayingGame() && game.PlayerGPS != null && game.PlayerGPS.HasCurrentLocation)
                    break;
                yield return new WaitForSecondsRealtime(1f);
            }
            // Reason: work yards check the town every two seconds. Wait long enough for one to have been laid.
            yield return new WaitForSecondsRealtime(8f);
            string where = "nowhere";
            if (game != null && game.PlayerGPS != null && game.PlayerGPS.HasCurrentLocation)
                where = game.PlayerGPS.CurrentLocation.Name;
            Debug.Log("Living Professions in town: where=" + where + " " + LivingProfessions.Status() + " " + LivingActorAi.Status());
            if (game == null || game.PlayerGPS == null || !game.PlayerGPS.HasCurrentLocation)
            {
                Application.Quit();
                yield break;
            }
            Debug.Log("Living Professions people: " + NpcMinds.NpcTradeWork.Test(game.PlayerGPS.CurrentRegionName, where));
            Debug.Log("Living Professions carriers: " + NpcMinds.NpcCarry.Test(game.PlayerGPS.CurrentRegionName, where));
            // Reason: the save stands before dawn, when nobody is at work. The clock is moved to mid-morning for the look inside.
            DaggerfallDateTime now = DaggerfallUnity.Instance.WorldTime.Now;
            if (now.Hour < 9 || now.Hour > 16)
                now.RaiseTime(((33 - now.Hour) % 24) * 3600f);
            if (GameManager.IsGamePaused)
                game.PauseGame(false);
            yield return new WaitForSecondsRealtime(3f);
            string inside = "";
            DaggerfallLocation loc = game.StreamingWorld.CurrentPlayerLocationObject;
            if (loc != null)
            {
                foreach (DaggerfallStaticDoors doors in loc.GetComponentsInChildren<DaggerfallStaticDoors>(true))
                {
                    if (inside.Length > 0 || doors == null || doors.Doors == null)
                        continue;
                    foreach (StaticDoor door in doors.Doors)
                    {
                        PlayerGPS.DiscoveredBuilding found;
                        game.PlayerGPS.DiscoverBuilding(door.buildingKey);
                        if (door.doorType != DoorTypes.Building || !game.PlayerGPS.GetDiscoveredBuilding(door.buildingKey, out found) || !RMBLayout.IsTavern(found.buildingType))
                            continue;
                        // Reason: a plan called "the Tavern" can be a house the town gave away; the named ones are the inns.
                        string called = (game.TalkManager.GetBuildingNameForBuildingKey(door.buildingKey) ?? "").ToLowerInvariant();
                        if (called.Length == 0 || called == "the tavern" || called == "tavern" || called.Contains("house"))
                            continue;
                        game.PlayerEnterExit.BuildingDiscoveryData = found;
                        game.PlayerEnterExit.IsPlayerInsideTavern = true;
                        game.PlayerEnterExit.IsPlayerInsideResidence = false;
                        game.PlayerEnterExit.TransitionInterior(doors.transform, door, true, false);
                        inside = found.displayName;
                        break;
                    }
                }
            }
            if (inside.Length == 0)
            {
                Debug.Log("Living Professions room: no tavern door in " + where);
                Application.Quit();
                yield break;
            }
            // Reason: a worker waits a few seconds, walks, and stays a while at each place.
            yield return new WaitForSecondsRealtime(20f);
            Debug.Log("Living Professions room: " + inside + " at " + DaggerfallUnity.Instance.WorldTime.Now.Hour + "h - " + NpcMinds.NpcWorkFloor.Status());
            yield return new WaitForSecondsRealtime(25f);
            Debug.Log("Living Professions room later: " + NpcMinds.NpcWorkFloor.Status());
            Application.Quit();
        }
    }
}
