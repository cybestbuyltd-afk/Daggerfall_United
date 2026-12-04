// Test help: "-politicsshot" with "-loadsave N" reads whether a war or an army appeared in the loaded town.
// Nothing is saved.
using System.Collections;
using UnityEngine;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace DaggerfallWorkshop.Game.Utility
{
    public class LaunchPoliticsShot : MonoBehaviour
    {
        public const string Switch = "-politicsshot";

        bool loaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (!SceneControl.HasLaunchArg(Switch))
                return;
            GameObject go = new GameObject("Politics Shot");
            DontDestroyOnLoad(go);
            go.AddComponent<LaunchPoliticsShot>();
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
            // Reason: the campaign checks every couple of seconds. Wait so a raised army would already be counted.
            yield return new WaitForSecondsRealtime(8f);
            string where = "nowhere";
            if (game != null && game.PlayerGPS != null && game.PlayerGPS.HasCurrentLocation)
                where = game.PlayerGPS.CurrentLocation.Name;
            Debug.Log("Living Politics in town: where=" + where + " " + LivingPolitics.Status());
            if (game != null && game.PlayerGPS != null && game.PlayerGPS.HasCurrentLocation)
            {
                string region = game.PlayerGPS.CurrentRegionName;
                Debug.Log("Living Politics people: " + NpcMinds.NpcWarTime.Test(region, where));
                // Reason: the last thing before the game closes, so no town day runs on a war made for the test.
                string said = LivingPolitics.TestDeclare(region);
                Debug.Log("Living Politics test war: " + said + " | " + NpcMinds.NpcWarTime.Test(region, where) + " | " + LivingPolitics.Status());
            }
            Application.Quit();
        }
    }
}
