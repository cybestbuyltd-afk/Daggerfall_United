// Test help: "-questshot" with "-loadsave N" reads whether a second quest was posted in the loaded town.
// Nothing is saved.
using System.Collections;
using UnityEngine;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace DaggerfallWorkshop.Game.Utility
{
    public class LaunchQuestShot : MonoBehaviour
    {
        public const string Switch = "-questshot";

        bool loaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (!SceneControl.HasLaunchArg(Switch))
                return;
            GameObject go = new GameObject("Quest Shot");
            DontDestroyOnLoad(go);
            go.AddComponent<LaunchQuestShot>();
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
            Debug.Log("Living Life Quest in town: where=" + where + " " + LivingLifeQuest.Status());
            if (game != null && game.PlayerGPS != null && game.PlayerGPS.HasCurrentLocation)
                Debug.Log("Living Life Quest people: " + NpcMinds.NpcWorldLeads.Test(game.PlayerGPS.CurrentRegionName, where));
            Application.Quit();
        }
    }
}
