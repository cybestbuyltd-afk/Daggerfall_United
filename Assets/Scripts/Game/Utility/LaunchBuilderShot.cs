// Test help: "-buildershot" with "-loadsave N" reads whether the builder took a key or placed an object in the loaded town.
// Nothing is saved.
using System.Collections;
using UnityEngine;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace DaggerfallWorkshop.Game.Utility
{
    public class LaunchBuilderShot : MonoBehaviour
    {
        public const string Switch = "-buildershot";

        bool loaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (!SceneControl.HasLaunchArg(Switch))
                return;
            GameObject go = new GameObject("Builder Shot");
            DontDestroyOnLoad(go);
            go.AddComponent<LaunchBuilderShot>();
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
            yield return new WaitForSecondsRealtime(8f);
            string where = "nowhere";
            if (game != null && game.PlayerGPS != null && game.PlayerGPS.HasCurrentLocation)
                where = game.PlayerGPS.CurrentLocation.Name;
            Debug.Log("Living World Builder in town: where=" + where + " " + LivingWorldBuilder.Status());
            if (game != null && game.PlayerGPS != null && game.PlayerGPS.HasCurrentLocation)
            {
                Debug.Log("Living World Builder people: " + NpcMinds.NpcBuilt.Test(game.PlayerGPS.CurrentRegionName, where));
                LivingWorldBuilder.Show(true);
                yield return new WaitForSecondsRealtime(4f);
                Debug.Log("Living World Builder opened: " + LivingWorldBuilder.Status());
                LivingWorldBuilder.Show(false);
                yield return new WaitForSecondsRealtime(3f);
                Debug.Log("Living World Builder closed: " + LivingWorldBuilder.Status());
            }
            Application.Quit();
        }
    }
}
