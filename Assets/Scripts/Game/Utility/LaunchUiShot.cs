// Project:         Daggerfall Unity
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Test help: "-uishot" on the command line saves pictures of the Additionals pages and quits.

using System;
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
    /// Started by <see cref="SceneControl"/> when the game is launched with "-uishot". It takes a picture of the start
    /// menu, opens the settings window, shows each settings page, the mod manager page, each built-in add-on page
    /// and the settings window of both built-in NPC mods, saves a picture of each to "UiShots" in the game's data
    /// folder, then quits.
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

        /// <summary>
        /// With "-uishot -uirows" every On/Off line and every choice line of every page is clicked the way the mouse
        /// does it, "Save changes" is pressed, and the game quits: checks that the lines of the new window still
        /// change and save the settings behind them. It changes the real settings, so back them up first.
        /// </summary>
        public const string RowsSwitch = "-uirows";

        /// <summary>
        /// With "-uishot -uimenu" the settings entries of the start menu are pressed: each must open the settings
        /// window on its page. Changes nothing; results are log lines. Play and Exit are not pressed: Play enters
        /// the real game (full screen when the settings say so), where this test no longer exists to close it.
        /// </summary>
        public const string MenuSwitch = "-uimenu";
        /// <summary>With the main switch: no pictures; switches the built-in packs and logs what is loaded after each step.</summary>
        public const string PacksSwitch = "-uipacks";

        IEnumerator Start()
        {
            string folder = Path.Combine(Application.persistentDataPath, "UiShots");
            Directory.CreateDirectory(folder);

            // The setup screen needs a moment to reach its options page
            yield return new WaitForSecondsRealtime(4f);

            if (SceneControl.HasLaunchArg(MenuSwitch))
            {
                yield return PressMenuEntries();
                Application.Quit();
                yield break;
            }

            bool click = SceneControl.HasLaunchArg(ClickSwitch);
            bool rows = SceneControl.HasLaunchArg(RowsSwitch);
            bool change = click || rows || SceneControl.HasLaunchArg(ToggleSwitch);

            // The start menu itself, before any window is opened over it
            if (!change)
                yield return Shot(Path.Combine(folder, "title.png"));

            AdvancedSettingsWindow window = new AdvancedSettingsWindow(DaggerfallUI.UIManager);
            DaggerfallUI.UIManager.PushWindow(window);
            yield return new WaitForSecondsRealtime(1f);

            if (SceneControl.HasLaunchArg(PacksSwitch))
            {
                SwitchPacks(window);
                yield return new WaitForSecondsRealtime(1f);
                Application.Quit();
                yield break;
            }

            if (rows)
            {
                ClickEveryRow(window);
                yield return new WaitForSecondsRealtime(1.5f);
                Application.Quit();
                yield break;
            }

            if (change)
            {
                ChangeEverything(window, click);
                yield return new WaitForSecondsRealtime(click ? 1.5f : 0.5f);
                Application.Quit();
                yield break;
            }

            for (int page = 0; page < window.SettingsPageCount; page++)
            {
                window.ShowSettingsPage(page);
                yield return Shot(Path.Combine(folder, "page-" + page + ".png"));
            }

            // A line under the mouse (lit, with its explanation in the footer), then the same page scrolled down
            window.ShowSettingsPage(0);
            DaggerfallUI.Instance.CustomMousePosition = new Vector2(Screen.width * 0.6f, Screen.height * 0.43f);
            yield return Shot(Path.Combine(folder, "page-0-hover.png"));
            DaggerfallUI.Instance.CustomMousePosition = null;
            window.ScrollPage(4);
            yield return Shot(Path.Combine(folder, "page-0-scrolled.png"));

            window.ShowModsPage();
            yield return Shot(Path.Combine(folder, "mods.png"));

            // The two classic windows the new pages lead to: they must still open from here
            DaggerfallUI.UIManager.PushWindow(new DaggerfallControlsWindow(DaggerfallUI.UIManager, window));
            yield return Shot(Path.Combine(folder, "keybindings.png"));
            DaggerfallUI.UIManager.PopWindow();
            yield return new WaitForSecondsRealtime(0.3f);
            if (ModManager.Instance != null)
            {
                DaggerfallUI.UIManager.PushWindow(new ModLoaderInterfaceWindow(DaggerfallUI.UIManager));
                yield return Shot(Path.Combine(folder, "modlist.png"));
                DaggerfallUI.UIManager.PopWindow();
                yield return new WaitForSecondsRealtime(0.3f);
            }

            for (int page = 0; page < window.AdditionalsPageCount; page++)
            {
                window.ShowAdditionalsPage(page);
                yield return Shot(Path.Combine(folder, "additionals-" + page + ".png"));
            }

            for (int page = 0; page < window.VrPageCount; page++)
            {
                window.ShowVrPage(page);
                yield return Shot(Path.Combine(folder, "vr-" + page + ".png"));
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

            // The settings the built-in packs bring along (DREAM backgrounds, Enemy Expansion)
            string[] packs = { BuiltInPacks.DreamStyleFolder, BuiltInPacks.EnemiesFolder, BuiltInPacks.GrassFolder, BuiltInPacks.WindowsFolder, BuiltInPacks.SkillProgressFolder };
            for (int i = 0; i < packs.Length; i++)
            {
                if (!window.ShowPackSettings(packs[i]))
                    continue;
                yield return Shot(Path.Combine(folder, "settings-" + packs[i] + ".png"));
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

        // Presses the start menu entries the way Enter or a click does (all but the first, Play, and the last, Exit)
        static IEnumerator PressMenuEntries()
        {
            BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            IUserInterfaceWindow start = DaggerfallUI.UIManager.TopWindow;
            FieldInfo panelField = start.GetType().GetField("titlePanel", flags);
            UnitedTitlePanel panel = panelField != null ? panelField.GetValue(start) as UnitedTitlePanel : null;
            if (panel == null)
            {
                Debug.Log("LaunchUiShot: menu FAIL - no start menu on " + start.GetType().Name);
                yield break;
            }
            var entries = (System.Collections.Generic.List<UnitedButton>)typeof(UnitedTitlePanel).GetField("entries", flags).GetValue(panel);
            FieldInfo shellField = typeof(AdvancedSettingsWindow).GetField("shell", flags);
            for (int i = 1; i < entries.Count - 1; i++)
            {
                entries[i].TriggerMouseClick();
                yield return new WaitForSecondsRealtime(0.8f);
                AdvancedSettingsWindow opened = DaggerfallUI.UIManager.TopWindow as AdvancedSettingsWindow;
                UnitedPage page = opened != null ? ((UnitedShell)shellField.GetValue(opened)).Current : null;
                Debug.Log("LaunchUiShot: menu entry " + i + " -> " + (page != null ? page.Header + " / " + page.Title : "FAIL nothing opened"));
                if (opened != null)
                    DaggerfallUI.UIManager.PopWindow();
                yield return new WaitForSecondsRealtime(0.3f);
            }
        }

        // Reason: goes through the line's own click code (not the hidden control), which is what the player uses
        static void ClickEveryRow(AdvancedSettingsWindow window)
        {
            BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            UnitedShell shell = (UnitedShell)typeof(AdvancedSettingsWindow).GetField("shell", flags).GetValue(window);
            MethodInfo left = typeof(UnitedRow).GetMethod("MouseClick", flags);
            MethodInfo right = typeof(UnitedRow).GetMethod("RightMouseClick", flags);
            int changed = 0, stuck = 0;
            foreach (UnitedPage page in shell.Pages)
            {
                shell.Show(page);
                for (int i = 0; i < page.Rows.Count; i++)
                {
                    UnitedRow row = page.Rows[i];
                    string before, after;
                    if (row.Kind == UnitedRow.Kinds.Toggle)
                    {
                        before = row.Box.IsChecked.ToString();
                        left.Invoke(row, new object[] { new Vector2(row.Size.x - 2, 2) });
                        after = row.Box.IsChecked.ToString();
                    }
                    else if (row.Kind == UnitedRow.Kinds.Choice)
                    {
                        // The right end raises the value; a value already at its top is lowered with the right button
                        before = row.Slider.ScrollIndex.ToString();
                        left.Invoke(row, new object[] { new Vector2(row.Size.x - 2, 2) });
                        if (row.Slider.ScrollIndex.ToString() == before)
                            right.Invoke(row, new object[] { new Vector2(row.Size.x - 2, 2) });
                        after = row.Slider.ScrollIndex.ToString();
                    }
                    else
                        continue;
                    if (before == after)
                        stuck++;
                    else
                        changed++;
                    Debug.Log("LaunchUiShot: row " + page.Title + " #" + i + " " + row.Kind + " " + before + " -> " + after);
                }
            }
            typeof(AdvancedSettingsWindow).GetMethod("SaveButton_OnMouseClick", flags)
                .Invoke(window, new object[] { null, Vector2.zero });
            Debug.Log("LaunchUiShot: rows changed " + changed + ", not changed " + stuck + ", Save changes pressed");
        }

        // Changes the built-in pack choices the way the pages do, presses Save changes after each step and logs
        // the packs the game then holds; the last step puts every choice back as it was
        static void SwitchPacks(AdvancedSettingsWindow window)
        {
            BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            Func<string, object> field = name => typeof(AdvancedSettingsWindow).GetField(name, flags).GetValue(window);
            HorizontalSlider style = (HorizontalSlider)field("addonDreamStyle");
            Checkbox dream = (Checkbox)field("addonDreamEnabled");
            Checkbox enemies = (Checkbox)field("addonEnemiesEnabled"), enemiesArt = (Checkbox)field("addonEnemiesDreamArt");
            Checkbox textures = (Checkbox)field("addonTexturesEnabled"), texturesArt = (Checkbox)field("addonTexturesDreamArt");
            int style0 = style.ScrollIndex;
            bool dream0 = dream.IsChecked, enemies0 = enemies.IsChecked, enemiesArt0 = enemiesArt.IsChecked;
            bool textures0 = textures.IsChecked, texturesArt0 = texturesArt.IsChecked;
            MethodInfo save = typeof(AdvancedSettingsWindow).GetMethod("SaveButton_OnMouseClick", flags);
            Action<string> step = what =>
            {
                save.Invoke(window, new object[] { null, Vector2.zero });
                string list = string.Empty;
                int count = 0;
                foreach (Mod mod in ModManager.Instance.GetAllMods(true))
                {
                    if (!mod.IsBuiltIn || mod.IsCore)
                        continue;
                    list += (count++ > 0 ? " < " : "") + mod.Title;
                }
                Debug.Log("LaunchUiShot: packs, " + what + ": " + count + " loaded: " + list);
            };

            step("as the player has them");
            style.ScrollIndex = 1 - style0;
            step("other DREAM style");
            enemies.IsChecked = false;
            textures.IsChecked = false;
            step("enemies and textures off");
            enemies.IsChecked = true;
            enemiesArt.IsChecked = false;
            textures.IsChecked = true;
            texturesArt.IsChecked = false;
            dream.IsChecked = false;
            step("enemies and textures on without DREAM art; DREAM off");
            style.ScrollIndex = style0;
            dream.IsChecked = dream0;
            enemies.IsChecked = enemies0;
            enemiesArt.IsChecked = enemiesArt0;
            textures.IsChecked = textures0;
            texturesArt.IsChecked = texturesArt0;
            step("back as the player had them");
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
