// Test help: "-sceneryshot" with "-loadsave N" steps outside the town and reads whether wilderness
// props were placed. Nothing is saved.
using System.Collections;
using DaggerfallConnect.Utility;
using UnityEngine;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace DaggerfallWorkshop.Game.Utility
{
    public class LaunchSceneryShot : MonoBehaviour
    {
        public const string Switch = "-sceneryshot";

        bool loaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (!SceneControl.HasLaunchArg(Switch))
                return;
            GameObject go = new GameObject("Scenery Shot");
            DontDestroyOnLoad(go);
            go.AddComponent<LaunchSceneryShot>();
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
                if (game != null && game.IsPlayingGame() && game.PlayerGPS != null && game.StreamingWorld != null && game.PlayerGPS.HasCurrentLocation)
                    break;
                yield return new WaitForSecondsRealtime(1f);
            }
            if (game == null || game.PlayerGPS == null || game.StreamingWorld == null)
            {
                Debug.Log("Living Scenery outside: the world never became ready.");
                Application.Quit();
                yield break;
            }
            Debug.Log("Living Scenery in town: " + LivingScenery.Status());
            DFPosition here = game.PlayerGPS.CurrentMapPixel;
            // Reason: sixteen map pixels is past a town's ground, so the dresser is allowed to work.
            game.StreamingWorld.TeleportToCoordinates(here.X + 16, here.Y, StreamingWorld.RepositionMethods.Origin);
            float outside = 0f;
            string last = "";
            for (int i = 0; i < 50; i++)
            {
                yield return new WaitForSecondsRealtime(1f);
                if (!game.PlayerGPS.HasCurrentLocation && game.PlayerEnterExit != null && !game.PlayerEnterExit.IsPlayerInside)
                    outside += 1f;
                last = LivingScenery.Status();
                if (outside >= 8f && last.IndexOf("placed=0") < 0 && last.IndexOf("placed=") >= 0)
                    break;
            }
            Debug.Log("Living Scenery outside: inTown=" + game.PlayerGPS.HasCurrentLocation + " waited=" + outside.ToString("0") + " " + last);
            Application.Quit();
        }
    }
}
