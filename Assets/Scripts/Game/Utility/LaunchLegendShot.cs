// Test help: "-legendshot" with "-loadsave N" reads the history book in the loaded town: what it holds,
// what word the town would hear next, and one real line of the town's record written into it. Nothing is saved.
using System.Collections;
using UnityEngine;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace DaggerfallWorkshop.Game.Utility
{
    public class LaunchLegendShot : MonoBehaviour
    {
        public const string Switch = "-legendshot";

        bool loaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (!SceneControl.HasLaunchArg(Switch))
                return;
            GameObject go = new GameObject("Legend Shot");
            DontDestroyOnLoad(go);
            go.AddComponent<LaunchLegendShot>();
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
            // Reason: the history is built a little after the load.
            for (int i = 0; i < 60 && !LivingLegends.Ready(); i++)
                yield return new WaitForSecondsRealtime(1f);
            string where = "nowhere";
            if (game != null && game.PlayerGPS != null && game.PlayerGPS.HasCurrentLocation)
                where = game.PlayerGPS.CurrentLocation.Name;
            Debug.Log("Living Legends in town: where=" + where + " " + LivingLegends.Status());
            if (game != null && game.PlayerGPS != null && game.PlayerGPS.HasCurrentLocation)
                Debug.Log("Living Legends people: " + NpcMinds.NpcLegends.Test(game.PlayerGPS.CurrentRegionName, where));
            Application.Quit();
        }
    }
}
