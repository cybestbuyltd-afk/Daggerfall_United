// Project:         Daggerfall Unity
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Test help: "-hotkeyshot" with "-continue" loads a save, presses slot 1, saves one picture, quits.

using System.Collections;
using System.IO;
using System.Reflection;
using UnityEngine;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace DaggerfallWorkshop.Game.Utility
{
    /// <summary>
    /// Started with "-hotkeyshot" (together with "-continue"). After the save is in, it presses slot 1
    /// (so a crash on an empty slot shows in the log) and saves one picture of the screen to "UiShots",
    /// then quits. Reason: the bar can be checked on a monitor without anyone playing.
    /// </summary>
    public class LaunchHotkeyShot : MonoBehaviour
    {
        public const string Switch = "-hotkeyshot";

        bool loaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (!SceneControl.HasLaunchArg(Switch))
                return;
            GameObject go = new GameObject("Hotkey Shot");
            DontDestroyOnLoad(go);
            go.AddComponent<LaunchHotkeyShot>();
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
            if (loaded)
                return;
            loaded = true;
            StartCoroutine(Shoot());
        }

        IEnumerator Shoot()
        {
            yield return new WaitForSecondsRealtime(6f);

            // Reason: a window that is not focused often pauses, and the pause window covers the bar
            if (GameManager.HasInstance && GameManager.IsGamePaused)
                GameManager.Instance.PauseGame(false);
            UserInterfaceManager ui = DaggerfallUI.Instance.UserInterfaceManager;
            for (int i = 0; i < 5 && ui.TopWindow != null && !(ui.TopWindow is DaggerfallHUD); i++)
                ui.PopWindow();

            HotkeysMod mod = FindObjectOfType<HotkeysMod>();
            if (mod == null)
                Debug.Log("Hotkey shot: the bar is not running");
            else
            {
                MethodInfo press = typeof(HotkeysMod).GetMethod("HandleInput", BindingFlags.Instance | BindingFlags.NonPublic);
                press.Invoke(mod, new object[] { KeyCode.Alpha1, false });
                Debug.Log("Hotkey shot: slot 1 pressed");
            }

            string folder = Path.Combine(Application.persistentDataPath, "UiShots");
            Directory.CreateDirectory(folder);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "hotkey-bar.png"));
            yield return new WaitForSecondsRealtime(0.6f);
            Debug.Log("Hotkey shot: picture saved to " + folder);
            Application.Quit();
        }
    }
}
