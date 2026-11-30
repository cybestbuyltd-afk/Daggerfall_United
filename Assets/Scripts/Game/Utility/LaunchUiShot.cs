// Project:         Daggerfall Unity
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Test help: "-uishot" on the command line saves pictures of the Additionals pages and quits.

using System.Collections;
using System.IO;
using System.Reflection;
using UnityEngine;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace DaggerfallWorkshop.Game.Utility
{
    /// <summary>
    /// Started by <see cref="SceneControl"/> when the game is launched with "-uishot". It opens Advanced Settings on
    /// the start screen, shows each page of the Additionals tab and the settings window of both built-in NPC mods,
    /// saves a picture of each to "UiShots" in the game's data folder, then quits.
    /// Reason: the pages can be checked after a change without anyone clicking through them.
    /// </summary>
    public class LaunchUiShot : MonoBehaviour
    {
        public const string Switch = "-uishot";

        /// <summary>
        /// With "-uishot -uitoggle" no pictures are taken: every checkbox of the Additionals tab is flipped, every
        /// slider moved one step, the window closed with its Close button, and the game quits. A following
        /// "-uishot" run then shows whether the changes were still there on the next start.
        /// </summary>
        public const string ToggleSwitch = "-uitoggle";

        /// <summary>
        /// With "-uishot -uiclick" every checkbox of the Additionals tab is clicked and every slider moved, then the
        /// game quits WITHOUT the Close button: checks that a change is saved the moment it is made.
        /// </summary>
        public const string ClickSwitch = "-uiclick";

        IEnumerator Start()
        {
            string folder = Path.Combine(Application.persistentDataPath, "UiShots");
            Directory.CreateDirectory(folder);

            // The setup screen needs a moment to reach its options page
            yield return new WaitForSecondsRealtime(4f);

            AdvancedSettingsWindow window = new AdvancedSettingsWindow(DaggerfallUI.UIManager);
            DaggerfallUI.UIManager.PushWindow(window);
            yield return new WaitForSecondsRealtime(1f);

            bool click = SceneControl.HasLaunchArg(ClickSwitch);
            if (click || SceneControl.HasLaunchArg(ToggleSwitch))
            {
                ChangeEverything(window, click);
                yield return new WaitForSecondsRealtime(click ? 1.5f : 0.5f);
                Application.Quit();
                yield break;
            }

            for (int page = 0; page < window.AdditionalsPageCount; page++)
            {
                window.ShowAdditionalsPage(page);
                yield return Shot(Path.Combine(folder, "additionals-" + page + ".png"));
            }

            string[] titles = { CoreMods.NpcMindsTitle, CoreMods.NpcVoicesTitle };
            for (int i = 0; i < titles.Length; i++)
            {
                if (!window.ShowCoreModSettings(titles[i]))
                    continue;
                yield return Shot(Path.Combine(folder, "settings-" + titles[i].Replace(" ", "") + ".png"));
                DaggerfallUI.UIManager.PopWindow();
                yield return new WaitForSecondsRealtime(0.3f);
            }

            Debug.Log("LaunchUiShot: pictures saved to " + folder);
            Application.Quit();
        }

        // Reason: reached by reflection so the settings window itself carries no test code
        static void ChangeEverything(AdvancedSettingsWindow window, bool click)
        {
            BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            foreach (FieldInfo field in typeof(AdvancedSettingsWindow).GetFields(flags))
            {
                if (!field.Name.StartsWith("addon"))
                    continue;
                Checkbox box = field.GetValue(window) as Checkbox;
                HorizontalSlider slider = field.GetValue(window) as HorizontalSlider;
                if (box != null)
                {
                    if (click)
                        typeof(Checkbox).GetMethod("Checkbox_OnMouseClick", flags).Invoke(box, new object[] { box, Vector2.zero });
                    else
                        box.IsChecked = !box.IsChecked;
                    Debug.Log("LaunchUiShot: " + field.Name + " -> " + box.IsChecked);
                }
                else if (slider != null)
                {
                    int before = slider.Value;
                    slider.Value = before + (before > 60 ? -10 : 10);
                    Debug.Log("LaunchUiShot: " + field.Name + " " + before + " -> " + slider.Value);
                }
            }
            if (click)
            {
                Debug.Log("LaunchUiShot: Additionals clicked, quitting without Close");
                return;
            }
            typeof(AdvancedSettingsWindow).GetMethod("CloseButton_OnMouseClick", flags)
                .Invoke(window, new object[] { null, Vector2.zero });
            Debug.Log("LaunchUiShot: Additionals changed and the window closed with Close");
        }

        static IEnumerator Shot(string path)
        {
            // Two waits: one so the page is drawn, one so the picture is on disk before the next page shows
            yield return new WaitForSecondsRealtime(0.6f);
            ScreenCapture.CaptureScreenshot(path);
            yield return new WaitForSecondsRealtime(0.6f);
        }
    }
}
