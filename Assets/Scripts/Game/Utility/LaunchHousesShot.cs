// Test help: "-housesshot" with "-loadsave N" enters one home in the loaded town and reads whether a
// house design or furnishing plan applied. Nothing is saved.
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace DaggerfallWorkshop.Game.Utility
{
    public class LaunchHousesShot : MonoBehaviour
    {
        public const string Switch = "-housesshot";

        bool loaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (!SceneControl.HasLaunchArg(Switch))
                return;
            GameObject go = new GameObject("Houses Shot");
            DontDestroyOnLoad(go);
            go.AddComponent<LaunchHousesShot>();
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
                if (game != null && game.IsPlayingGame() && game.PlayerGPS != null && game.PlayerGPS.HasCurrentLocation && game.StreamingWorld != null && game.StreamingWorld.CurrentPlayerLocationObject != null)
                    break;
                yield return new WaitForSecondsRealtime(1f);
            }
            string where = "nowhere";
            if (game != null && game.PlayerGPS != null && game.PlayerGPS.HasCurrentLocation)
                where = game.PlayerGPS.CurrentLocation.Name;
            Debug.Log("Living Houses outside: where=" + where + " " + LivingHouses.Status());
            if (game == null || game.PlayerEnterExit == null || game.StreamingWorld == null || game.StreamingWorld.CurrentPlayerLocationObject == null)
            {
                Debug.Log("Living Houses inside: the town never became ready.");
                Application.Quit();
                yield break;
            }
            yield return new WaitForSecondsRealtime(3f);
            string entered = EnterHome(game);
            yield return new WaitForSecondsRealtime(6f);
            bool inside = game.PlayerEnterExit.IsPlayerInside;
            Debug.Log("Living Houses inside: entered=" + entered + " inside=" + inside + " " + LivingHouses.Status());
            Application.Quit();
        }

        static string EnterHome(GameManager game)
        {
            BuildingDirectory directory = game.StreamingWorld.CurrentPlayerLocationObject.GetComponent<BuildingDirectory>();
            if (directory == null)
                return "no directory";
            DFLocation.BuildingTypes[] kinds = {
                DFLocation.BuildingTypes.House2, DFLocation.BuildingTypes.House3, DFLocation.BuildingTypes.House4,
                DFLocation.BuildingTypes.House1, DFLocation.BuildingTypes.House5, DFLocation.BuildingTypes.House6
            };
            for (int k = 0; k < kinds.Length; k++)
            {
                List<BuildingSummary> homes = directory.GetBuildingsOfType(kinds[k]);
                if (homes == null)
                    continue;
                for (int h = 0; h < homes.Count; h++)
                {
                    DaggerfallStaticDoors[] blocks = game.StreamingWorld.CurrentPlayerLocationObject.GetComponentsInChildren<DaggerfallStaticDoors>(true);
                    for (int b = 0; b < blocks.Length; b++)
                    {
                        if (blocks[b] == null || blocks[b].Doors == null)
                            continue;
                        for (int d = 0; d < blocks[b].Doors.Length; d++)
                        {
                            if (blocks[b].Doors[d].buildingKey != homes[h].buildingKey)
                                continue;
                            game.PlayerEnterExit.TransitionInterior(blocks[b].transform, blocks[b].Doors[d], false);
                            return kinds[k].ToString() + " key=" + homes[h].buildingKey;
                        }
                    }
                }
            }
            return "no home door";
        }
    }
}
