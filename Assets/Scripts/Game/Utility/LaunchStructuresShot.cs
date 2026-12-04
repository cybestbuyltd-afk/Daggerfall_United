// Test help: "-structuresshot" with "-loadsave N" reads the town, steps outside it, and reads whether a
// wilderness ruin or camp was placed. Nothing is saved.
using System.Collections;
using DaggerfallConnect.Utility;
using UnityEngine;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace DaggerfallWorkshop.Game.Utility
{
    public class LaunchStructuresShot : MonoBehaviour
    {
        public const string Switch = "-structuresshot";

        bool loaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (!SceneControl.HasLaunchArg(Switch))
                return;
            GameObject go = new GameObject("Structures Shot");
            DontDestroyOnLoad(go);
            go.AddComponent<LaunchStructuresShot>();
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
                Debug.Log("Living Structures outside: the world never became ready.");
                Application.Quit();
                yield break;
            }
            Debug.Log("Living Structures in town: " + LivingStructures.Status());
            DFPosition here = game.PlayerGPS.CurrentMapPixel;
            // Reason: sixteen map pixels is past a town's ground, so a ruin may be placed.
            game.StreamingWorld.TeleportToCoordinates(here.X + 16, here.Y, StreamingWorld.RepositionMethods.Origin);
            float outside = 0f;
            string last = "";
            for (int i = 0; i < 70; i++)
            {
                yield return new WaitForSecondsRealtime(1f);
                if (!game.PlayerGPS.HasCurrentLocation && game.PlayerEnterExit != null && !game.PlayerEnterExit.IsPlayerInside)
                    outside += 1f;
                last = LivingStructures.Status();
                if (outside >= 40f && last.IndexOf("active=0") < 0 && last.IndexOf("active=") >= 0)
                    break;
            }
            Debug.Log("Living Structures outside: inTown=" + game.PlayerGPS.HasCurrentLocation + " waited=" + outside.ToString("0") + " " + last);
            Application.Quit();
        }
    }
}
