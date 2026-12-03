// Project:         Daggerfall Unity
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Test help: "-retroshot" with a loaded save takes one picture of the HUD and of each window
//                  the New Classic UI redraws, then quits.

using System.Collections;
using System.IO;
using UnityEngine;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace DaggerfallWorkshop.Game.Utility
{
    /// <summary>
    /// Started with "-retroshot" (together with "-continue" or "-loadsave"). After the save is in, it saves a
    /// picture of the screen while playing, then opens the pause window, the character sheet, the inventory and
    /// the spellbook in turn and saves a picture of each to "UiShots", and quits. Nothing is saved to the game.
    /// "-retroshot old" switches the New Classic UI off for the run, so both looks can be compared.
    /// Reason: the look can be checked on a monitor against the design pictures without anyone playing.
    /// </summary>
    public partial class LaunchRetroShot : MonoBehaviour
    {
        public const string Switch = "-retroshot";

        bool loaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (!SceneControl.HasLaunchArg(Switch))
                return;
            GameObject go = new GameObject("Retro Shot");
            DontDestroyOnLoad(go);
            go.AddComponent<LaunchRetroShot>();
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
            string folder = Path.Combine(Application.persistentDataPath, "UiShots");
            Directory.CreateDirectory(folder);
            bool old = SceneControl.LaunchArgValue(Switch) == "old";
            string tag = old ? "old" : "retro";
            if (SceneControl.LaunchArgValue(Switch) == "43")
            {
                // Reason: "-retroshot 43" takes the same pictures in a 4:3 window (names start with r43),
                // to see that nothing is cut off or out of line on a narrow screen; settings are not saved
                tag = "r43";
                Screen.SetResolution(1024, 768, false);
                yield return new WaitForSecondsRealtime(2f);
            }
            if (old)
            {
                // Reason: only for this run; the saved setting is not touched
                RetroUI.ForceOff = true;
                DaggerfallUI.Instance.ReinstantiatePersistentWindowInstances();
            }

            yield return new WaitForSecondsRealtime(7f);
            UserInterfaceManager ui = DaggerfallUI.Instance.UserInterfaceManager;
            yield return Clear(ui);
            yield return Snap(folder, tag + "-hud.png");
            Debug.Log("Retro shot: hero '" + GameManager.Instance.PlayerEntity.Name + "' level " + GameManager.Instance.PlayerEntity.Level);
            if (!old)
                yield return HudChecks(folder);

            string[] messages =
            {
                DaggerfallUIMessages.dfuiOpenPauseOptionsDialog,
                DaggerfallUIMessages.dfuiOpenCharacterSheetWindow,
                DaggerfallUIMessages.dfuiOpenInventoryWindow,
                DaggerfallUIMessages.dfuiOpenSpellBookWindow,
            };
            string[] names = { "pause", "character", "inventory", "spellbook" };
            for (int i = 0; i < messages.Length; i++)
            {
                DaggerfallUI.PostMessage(messages[i]);
                yield return new WaitForSecondsRealtime(1.5f);
                IUserInterfaceWindow top = ui.TopWindow;
                Debug.Log("Retro shot: " + names[i] + " -> " + (top == null ? "no window" : top.GetType().Name));
                yield return Snap(folder, tag + "-" + names[i] + ".png");
                // Reason: the skills list opens from the sheet, so it is pictured while the sheet is up
                if (names[i] == "character" && top is RetroCharacterWindow)
                {
                    yield return PopupChecks(folder, ui, top);
                    for (int list = 0; list < 4; list += 3)
                    {
                        ui.PushWindow(new RetroSkillsWindow(ui, top, list));
                        yield return new WaitForSecondsRealtime(1f);
                        yield return Snap(folder, tag + "-skills" + list + ".png");
                        ui.PopWindow();
                    }
                }
                // Reason: a window that looks right must also work: a thing is put on, and another tab is opened
                if (top is RetroInventoryWindow)
                {
                    RetroInventoryWindow pack = (RetroInventoryWindow)top;
                    var hands = GameManager.Instance.PlayerEntity.ItemEquipTable;
                    string before = Worn(hands);
                    string clicked = pack.ClickListed(0);
                    yield return new WaitForSecondsRealtime(1f);
                    Debug.Log("Retro shot: inventory click on '" + clicked + "' - worn before [" + before + "], after [" + Worn(hands) + "]");
                    yield return Snap(folder, tag + "-inventory-equip.png");
                    pack.ShowTab(2);
                    yield return new WaitForSecondsRealtime(1f);
                    yield return Snap(folder, tag + "-inventory-clothing.png");
                    pack.ShowNamed("The Legend of Lovers Lament by Croll Baumoval", "Worth: 580 gold\nWeight: 2 kg");
                    yield return new WaitForSecondsRealtime(0.4f);
                    yield return Snap(folder, tag + "-inventory-long.png");
                }
                // Reason: a second spell, then a full extra page, then a name long enough to wrap
                if (top is RetroSpellBookWindow)
                {
                    RetroSpellBookWindow book = (RetroSpellBookWindow)top;
                    book.ChooseSpell(1);
                    yield return new WaitForSecondsRealtime(1f);
                    yield return Snap(folder, tag + "-spellbook1.png");
                    int count = book.AddPictureSpells(18);
                    int pages = book.ShowPage(1);
                    yield return new WaitForSecondsRealtime(0.6f);
                    Debug.Log("Retro shot: spell pages " + pages + " showing '" + book.PageText + "' of " + count + " spells");
                    yield return Snap(folder, tag + "-spellbook-page.png");
                    if (count > 0)
                        book.ChooseSpell(count - 1);
                    yield return new WaitForSecondsRealtime(0.4f);
                    yield return Snap(folder, tag + "-spellbook-long.png");
                }
                yield return Clear(ui);
            }

            if (!old)
                yield return TitleCheck(folder, ui);
            Debug.Log("Retro shot: pictures saved to " + folder);
            Application.Quit();
        }

        // What the player has on, by name
        static string Worn(DaggerfallWorkshop.Game.Items.ItemEquipTable table)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            foreach (DaggerfallWorkshop.Game.Items.DaggerfallUnityItem item in table.EquipTable)
                if (item != null)
                    sb.Append(sb.Length > 0 ? ", " : "").Append(item.LongName);
            return sb.ToString();
        }

        // Closes every window above the HUD and lets the game run again
        static IEnumerator Clear(UserInterfaceManager ui)
        {
            for (int i = 0; i < 6 && ui.TopWindow != null && !(ui.TopWindow is DaggerfallHUD); i++)
                ui.PopWindow();
            // Reason: a window that is not focused often pauses, and the pause window covers the HUD
            if (GameManager.HasInstance && GameManager.IsGamePaused)
                GameManager.Instance.PauseGame(false);
            yield return new WaitForSecondsRealtime(0.5f);
        }

        static IEnumerator Snap(string folder, string name)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, name));
            yield return new WaitForSecondsRealtime(0.6f);
        }
    }
}
