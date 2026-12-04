// Project:         Daggerfall Unity
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Test help: "-tavernshot" (with "-loadsave N") walks into the first tavern of the town and
//                  counts whether any person the game already draws is also given a second walking body.

using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Utility;
using NpcMinds;

namespace DaggerfallWorkshop.Game.Utility
{
    /// <summary>
    /// Reason: a tavern already draws its innkeeper and patrons. A second body with the same name is the double
    /// the player sees. This run enters one tavern and writes who stands twice.
    /// </summary>
    public class LaunchTavernShot : MonoBehaviour
    {
        public const string Switch = "-tavernshot";

        bool loaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (!SceneControl.HasLaunchArg(Switch))
                return;
            GameObject go = new GameObject("Tavern Shot");
            DontDestroyOnLoad(go);
            go.AddComponent<LaunchTavernShot>();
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
            yield return new WaitForSecondsRealtime(14f);
            if (GameManager.IsGamePaused)
                GameManager.Instance.PauseGame(false);
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            var folk = NpcProfileStore.AllInTown(gps.CurrentRegionName, gps.CurrentLocation.Name);
            Debug.Log("Tavern shot: a false theft is dropped - " + NpcTruth.TestDrop(folk.Count > 0 ? folk[0] : null));

            DaggerfallLocation loc = GameManager.Instance.StreamingWorld.CurrentPlayerLocationObject;
            bool entered = false;
            int key = 0;
            var looked = new StringBuilder();
            if (loc != null)
            {
                // Reason: distant blocks sit inactive, and a discovered name can still say "the Tavern" after the
                // town has given that plan to a house. The name the game itself uses is the one on the door.
                foreach (DaggerfallStaticDoors doors in loc.GetComponentsInChildren<DaggerfallStaticDoors>(true))
                {
                    if (entered || doors == null || doors.Doors == null)
                        continue;
                    foreach (StaticDoor door in doors.Doors)
                    {
                        if (door.doorType != DoorTypes.Building)
                            continue;
                        gps.DiscoverBuilding(door.buildingKey);
                        PlayerGPS.DiscoveredBuilding found;
                        if (!gps.GetDiscoveredBuilding(door.buildingKey, out found) || !RMBLayout.IsTavern(found.buildingType))
                            continue;
                        string called = BankName(door.buildingKey);
                        if (looked.Length < 240)
                            looked.Append(door.buildingKey).Append(" '").Append(called).Append("' ");
                        if (GenericTavern(called))
                            continue;
                        PlayerEnterExit pee = GameManager.Instance.PlayerEnterExit;
                        pee.BuildingDiscoveryData = found;
                        pee.IsPlayerInsideTavern = true;
                        pee.IsPlayerInsideResidence = false;
                        pee.TransitionInterior(doors.transform, door, true, false);
                        key = door.buildingKey;
                        entered = true;
                        break;
                    }
                }
            }
            if (!entered)
            {
                Debug.Log("Tavern shot: FAIL - no named tavern door in " + gps.CurrentLocation.Name + " (" + looked + ")");
                Application.Quit();
                yield break;
            }
            float until = Time.realtimeSinceStartup + 25f;
            while (Time.realtimeSinceStartup < until && FindObjectsOfType<StaticNPC>().Length == 0)
                yield return new WaitForSecondsRealtime(0.5f);
            yield return new WaitForSecondsRealtime(4f);
            Debug.Log("Living Denizens people: " + NpcRoomTalk.Test());
            Debug.Log("Tavern shot: inside " + key + " " + GameManager.Instance.PlayerEnterExit.BuildingDiscoveryData.displayName + " - " + Doubles());
            Application.Quit();
        }

        static string BankName(int buildingKey)
        {
            try
            {
                return GameManager.Instance.TalkManager.GetBuildingNameForBuildingKey(buildingKey) ?? "";
            }
            catch
            {
                return "";
            }
        }

        static bool GenericTavern(string called)
        {
            string n = (called ?? "").ToLowerInvariant();
            return n.Length == 0 || n == "the tavern" || n == "tavern" || n.StartsWith("house") || n.Contains("house");
        }

        static string Doubles()
        {
            var standing = new Dictionary<string, int>();
            foreach (StaticNPC figure in FindObjectsOfType<StaticNPC>())
            {
                if (figure == null || !figure.gameObject.activeInHierarchy || NpcBody.IsFlatBody(figure))
                    continue;
                string name = figure.DisplayName ?? "";
                if (name.Length == 0)
                    continue;
                int n;
                standing.TryGetValue(name, out n);
                standing[name] = n + 1;
            }
            var bodies = new StringBuilder();
            var doubled = new StringBuilder();
            Vector3 player = GameManager.Instance.PlayerObject.transform.position;
            foreach (MobilePersonNPC body in FindObjectsOfType<MobilePersonNPC>())
            {
                if (body == null || !body.gameObject.activeInHierarchy || body.IsGuard || string.IsNullOrEmpty(body.NameNPC))
                    continue;
                if (Vector3.Distance(body.transform.position, player) > 40f)
                    continue;
                if (bodies.Length > 0)
                    bodies.Append(", ");
                bodies.Append(body.NameNPC);
                int n;
                if (standing.TryGetValue(body.NameNPC, out n) && n > 0)
                {
                    if (doubled.Length > 0)
                        doubled.Append(", ");
                    doubled.Append(body.NameNPC);
                }
            }
            foreach (KeyValuePair<string, int> pair in standing)
            {
                if (pair.Value < 2)
                    continue;
                if (doubled.Length > 0)
                    doubled.Append(", ");
                doubled.Append(pair.Key + " x" + pair.Value);
            }
            return "figures=" + standing.Count + " bodies=[" + bodies + "] doubled=[" + (doubled.Length == 0 ? "none" : doubled.ToString()) + "]";
        }
    }
}
