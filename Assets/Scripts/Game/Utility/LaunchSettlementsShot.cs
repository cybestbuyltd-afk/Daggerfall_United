// Test help: "-settlementsshot" with "-loadsave N" reads whether the settlement catalog left the town layout
// alone. Nothing is saved.
using System.Collections;
using UnityEngine;
using DaggerfallWorkshop.Utility;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace DaggerfallWorkshop.Game.Utility
{
    public class LaunchSettlementsShot : MonoBehaviour
    {
        public const string Switch = "-settlementsshot";

        bool loaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (!SceneControl.HasLaunchArg(Switch))
                return;
            GameObject go = new GameObject("Settlements Shot");
            DontDestroyOnLoad(go);
            go.AddComponent<LaunchSettlementsShot>();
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
            string where = "nowhere";
            if (game != null && game.PlayerGPS != null && game.PlayerGPS.HasCurrentLocation)
                where = game.PlayerGPS.CurrentLocation.Name;
            Debug.Log("Living Settlements in town: where=" + where + " " + LivingSettlements.Status());
            Debug.Log("Living Settlements wilds: " + LivingSettlements.Wilds() + " | seconds since start=" + (int)Time.realtimeSinceStartup);
            // "-wildgo": stand outside the nearest dungeon and take a picture, to see that its new exterior is really built.
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-wildgo") >= 0 && game != null)
            {
                // Reason: only two dungeons lie near the test town; look wider so that one with a new exterior is found.
                var here = game.PlayerGPS.CurrentMapPixel;
                for (int wy = -20; wy <= 20 && LivingSettlementsWilds.FirstSwapped().Length == 0; wy += 10)
                    for (int wx = -20; wx <= 20 && LivingSettlementsWilds.FirstSwapped().Length == 0; wx += 10)
                        LivingSettlementsWilds.Around(here.X + wx, here.Y + wy);
                Debug.Log("Living Settlements wider look: " + LivingSettlementsWilds.Status());
                string swapped = LivingSettlementsWilds.FirstSwapped();
                DaggerfallConnect.DFLocation site;
                var at = LivingSettlementsWilds.FirstSwappedAt;
                ContentReader.MapSummary found;
                if (swapped.Length > 0 && DaggerfallUnity.Instance.ContentReader.HasLocation(at.X, at.Y, out found) && DaggerfallUnity.Instance.ContentReader.GetLocation(found.RegionIndex, found.MapIndex, out site))
                {
                    Debug.Log("Living Settlements wild site: " + swapped + " blocks=" + string.Join(",", site.Exterior.ExteriorData.BlockNames));
                    game.StreamingWorld.TeleportToCoordinates(at.X, at.Y, StreamingWorld.RepositionMethods.DirectionFromStartMarker);
                    yield return new WaitForSecondsRealtime(25f);
                    int models = 0;
                    GameObject location = game.StreamingWorld.CurrentPlayerLocationObject != null ? game.StreamingWorld.CurrentPlayerLocationObject.gameObject : null;
                    if (location != null)
                        models = location.GetComponentsInChildren<MeshRenderer>().Length;
                    string folder = @"C:\Users\cybes\DAGGERFALL\tools\_lw\shots";
                    System.IO.Directory.CreateDirectory(folder);
                    ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(folder, "wild.png"));
                    yield return new WaitForSecondsRealtime(2f);
                    Debug.Log("Living Settlements after the walk: " + LivingSettlements.Wilds());
                    Debug.Log("Living Settlements wild site built: at=" + (game.PlayerGPS.HasCurrentLocation ? game.PlayerGPS.CurrentLocation.Name : "no location") + " meshes=" + models);
                }
            }
            Application.Quit();
        }
    }
}
