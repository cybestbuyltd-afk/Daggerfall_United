// Test help: "-heroesshot" with "-loadsave N" reads whether a second agent appeared in the loaded town.
// Nothing is saved.
using System.Collections;
using UnityEngine;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace DaggerfallWorkshop.Game.Utility
{
    public class LaunchHeroesShot : MonoBehaviour
    {
        public const string Switch = "-heroesshot";

        bool loaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (!SceneControl.HasLaunchArg(Switch))
                return;
            GameObject go = new GameObject("Heroes Shot");
            DontDestroyOnLoad(go);
            go.AddComponent<LaunchHeroesShot>();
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
            // Reason: the director refreshes every few seconds. Wait so an agent would already be standing here.
            yield return new WaitForSecondsRealtime(8f);
            string where = "nowhere";
            if (game != null && game.PlayerGPS != null && game.PlayerGPS.HasCurrentLocation)
                where = game.PlayerGPS.CurrentLocation.Name;
            Debug.Log("Living Heroes in town: where=" + where + " " + LivingHeroes.Status());
            if (game != null && game.PlayerGPS != null && game.PlayerGPS.HasCurrentLocation)
                Debug.Log("Living Heroes people: " + NpcMinds.NpcHeroVisit.Test(game.PlayerGPS.CurrentRegionName, where));
            Application.Quit();
        }
    }
}
