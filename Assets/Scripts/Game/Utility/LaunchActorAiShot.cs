// Test help: "-actoraishot" with "-loadsave N" reads whether any shared plan attached in the loaded town.
// Nothing is saved.
using System.Collections;
using UnityEngine;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace DaggerfallWorkshop.Game.Utility
{
    public class LaunchActorAiShot : MonoBehaviour
    {
        public const string Switch = "-actoraishot";

        bool loaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (!SceneControl.HasLaunchArg(Switch))
                return;
            GameObject go = new GameObject("Actor AI Shot");
            DontDestroyOnLoad(go);
            go.AddComponent<LaunchActorAiShot>();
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
            // Reason: the pack scans its registry every couple of seconds. Wait so a brain would already show.
            yield return new WaitForSecondsRealtime(6f);
            string where = "nowhere";
            if (game != null && game.PlayerGPS != null && game.PlayerGPS.HasCurrentLocation)
                where = game.PlayerGPS.CurrentLocation.Name;
            Debug.Log("Living Actor AI in town: where=" + where + " " + LivingActorAi.Status());
            if (game != null && game.PlayerGPS != null && game.PlayerGPS.HasCurrentLocation)
                Debug.Log("Living Actor AI people: " + NpcMinds.NpcNerve.Test(game.PlayerGPS.CurrentRegionName, where));
            Application.Quit();
        }
    }
}
