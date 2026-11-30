// Project:         Daggerfall Unity
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Test help: "-npcchord" with "-continue" or "-loadsave N" runs the NPC Minds society tests and quits.

using System.Collections;
using System.IO;
using UnityEngine;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using NpcMinds;

namespace DaggerfallWorkshop.Game.Utility
{
    /// <summary>
    /// Started with "-npcchord" (together with "-continue" or "-loadsave N"). After the save is in, it runs the
    /// whole living-society test set (the same one as Ctrl+Alt+Shift+F12: councils, public works, roads, families,
    /// trade, memory...) on a copy of the town, writes the outcome to "NpcMinds\chord_result.txt" and quits.
    /// Reason: every feature can be checked without anyone at the keyboard. The save should stand in a town.
    /// </summary>
    public class LaunchNpcChord : MonoBehaviour
    {
        public const string Switch = "-npcchord";

        bool started;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (!SceneControl.HasLaunchArg(Switch))
                return;
            GameObject go = new GameObject("NPC Chord");
            DontDestroyOnLoad(go);
            go.AddComponent<LaunchNpcChord>();
        }

        void OnEnable()
        {
            SaveLoadManager.OnLoad += OnLoad;
        }

        void OnDisable()
        {
            SaveLoadManager.OnLoad -= OnLoad;
        }

        void OnLoad(SaveData_v1 saveData)
        {
            if (started)
                return;
            started = true;
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            // Reason: the town's people and buildings come in over the first seconds after a load
            yield return new WaitForSecondsRealtime(12f);
            if (GameManager.HasInstance && GameManager.IsGamePaused)
                GameManager.Instance.PauseGame(false);
            UserInterfaceManager ui = DaggerfallUI.Instance.UserInterfaceManager;
            for (int i = 0; i < 5 && ui.TopWindow != null && !(ui.TopWindow is DaggerfallHUD); i++)
                ui.PopWindow();
            yield return new WaitForSecondsRealtime(3f);

            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            string place = gps.CurrentRegionName + " / " + (gps.CurrentLocation.Loaded ? gps.CurrentLocation.Name : "wilderness");
            Debug.Log("NPC chord: running the society tests in " + place);
            string result;
            try
            {
                result = NpcSocietyChord.Run();
            }
            catch (System.Exception ex)
            {
                result = "chord failed: " + ex;
            }
            string folder = Path.Combine(Application.persistentDataPath, "NpcMinds");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "chord_result.txt"), place + "\n" + result.Replace(" | ", "\n"));
            Debug.Log("NPC chord: done, " + result.Length + " characters written to chord_result.txt");
            yield return new WaitForSecondsRealtime(1f);
            Application.Quit();
        }
    }
}
