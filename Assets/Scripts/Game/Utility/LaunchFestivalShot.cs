// Test help: "-festivalshot" with "-loadsave N" reads the festival calendar in the loaded town.
// Nothing is saved, and no celebrants are requested.
using System.Collections;
using UnityEngine;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace DaggerfallWorkshop.Game.Utility
{
    public class LaunchFestivalShot : MonoBehaviour
    {
        public const string Switch = "-festivalshot";

        bool loaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (!SceneControl.HasLaunchArg(Switch))
                return;
            GameObject go = new GameObject("Festival Shot");
            DontDestroyOnLoad(go);
            go.AddComponent<LaunchFestivalShot>();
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
            // Reason: the director checks the day every few seconds. Wait so a crowd would already be placed.
            yield return new WaitForSecondsRealtime(8f);
            string where = "nowhere";
            if (game != null && game.PlayerGPS != null && game.PlayerGPS.HasCurrentLocation)
                where = game.PlayerGPS.CurrentLocation.Name;
            Debug.Log("Living Festivals in town: where=" + where + " " + LivingFestivals.Status());
            if (game != null && game.PlayerGPS != null && game.PlayerGPS.HasCurrentLocation)
                Debug.Log("Living Festivals people: " + NpcMinds.NpcHoliday.Test(game.PlayerGPS.CurrentRegionName, where));
            Application.Quit();
        }
    }
}
