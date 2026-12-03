// Reason: add-on pages of the two core mods (NPC Minds, NPC Voices): on/off, the AI key, and a button to the
// full settings, which open in the game's own mod settings window. Kept apart from the other Additionals pages
// so neither file grows past a screenful of unrelated options.
using System;
using UnityEngine;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    public partial class AdvancedSettingsWindow
    {
        Checkbox addonNpcMindsEnabled;
        Checkbox addonNpcVoicesEnabled;
        Checkbox addonClassicTalk;
        // What the "AI key" line shows; changed by a paste
        string addonNpcMindsKeyText;

        void BuildNpcMindsPage()
        {
            addonNpcMindsEnabled = BeginAddonPage("addonNpcMinds", "helm", DaggerfallUnity.Settings.NpcMindsEnabled);
            // Reason: the same choice as F10 > Talk window, kept here so it can be made before a game is loaded.
            addonClassicTalk = AddCheckbox(GetText("npcMindsTalkWindow"), GetText("npcMindsTalkWindowInfo"), global::NpcMinds.NpcMindsConfig.Settings.ClassicTalk);
            page.Rows[page.Rows.Count - 1].SetToggleWords(GetText("npcMindsTalkClassic"), GetText("npcMindsTalkNew"));
            addonNpcMindsKeyText = NpcMindsKeyState();
            AddInfo(GetText("npcMindsKey"), GetText("npcMindsKeyHint"), () => addonNpcMindsKeyText);
            AddLink(GetText("npcMindsPasteKey"), GetInfo("npcMindsPasteKey"), "unitedPaste", PasteNpcMindsKey);
            AddLink(GetText("npcMindsAllSettings"), GetInfo("addonAllSettings"), "unitedConfigure", () => OpenCoreModSettings(CoreMods.NpcMindsTitle));
            AddNote(GetText("addonNpcMindsBlurb") + " " + GetText("npcMindsKeyHint"));
        }

        void BuildNpcVoicesPage()
        {
            addonNpcVoicesEnabled = BeginAddonPage("addonNpcVoices", "horn", DaggerfallUnity.Settings.NpcVoicesEnabled);
            // Reason: tells at a glance whether the voice came with the game or still has to be downloaded
            string engine = GetText(global::NpcVoices.PiperEngine.IsInstalled ? "npcVoicesReady" : "npcVoicesMissing");
            AddInfo(GetText("npcVoicesEngine"), GetInfo("addonNpcVoices"), () => engine);
            AddLink(GetText("npcVoicesAllSettings"), GetInfo("addonAllSettings"), "unitedConfigure", () => OpenCoreModSettings(CoreMods.NpcVoicesTitle));
            AddNote(GetText("addonNpcVoicesBlurb"));
        }

        /// <summary>"sk-or...1a2b" or "not set". Only the masked key is ever shown.</summary>
        static string NpcMindsKeyState()
        {
            string shown = global::NpcMinds.NpcMindsConfig.MaskedKey();
            // Reason: the pictures a "-uishot" test run saves must not hold even a part of the key
            if (shown != "not set" && DaggerfallWorkshop.Game.Utility.SceneControl.HasLaunchArg(DaggerfallWorkshop.Game.Utility.LaunchUiShot.Switch))
                shown = "saved";
            return shown == "not set" ? GetText("npcMindsKeyNotSet") : (shown == "saved" ? GetText("npcMindsKeySaved") : shown);
        }

        /// <summary>Takes the AI key from the clipboard (the game's text boxes cannot paste) and stores it in the player's data folder.</summary>
        void PasteNpcMindsKey()
        {
            string key = (GUIUtility.systemCopyBuffer ?? "").Trim();
            // Reason: the mod's own rule for a key (NpcModSettings.PasteKey): one word, longer than 8 characters
            if (key.Length > 8 && key.IndexOfAny(new char[] { ' ', '\t', '\r', '\n' }) < 0)
            {
                global::NpcMinds.NpcMindsConfig.SetApiKey(key);
                addonNpcMindsKeyText = NpcMindsKeyState();
                shell.Note(GetText("npcMindsKeyPasted"));
            }
            else
                shell.Note(GetText("npcMindsKeyNoClipboard"));
        }

        /// <summary>Number of built-in add-on pages.</summary>
        public int AdditionalsPageCount { get { return CountOf(groupAddons); } }

        /// <summary>Opens one of the built-in add-on pages ("-uishot" test runs).</summary>
        public void ShowAdditionalsPage(int index)
        {
            shell.Show(PageOf(groupAddons, index));
        }

        /// <summary>Opens the settings window of a built-in mod; false when it has none ("-uishot" test runs).</summary>
        public bool ShowCoreModSettings(string title)
        {
            Mod mod = CoreMods.Find(title);
            if (mod == null || !mod.HasSettings)
                return false;
            OpenCoreModSettings(title);
            return true;
        }

        /// <summary>Opens every option of a core mod in the game's mod settings window.</summary>
        void OpenCoreModSettings(string title)
        {
            Mod mod = CoreMods.Find(title);
            if (mod == null || !mod.HasSettings)
            {
                DaggerfallUI.MessageBox(GetText("addonNoSettings"));
                return;
            }
            // Reason: on a first start the window must show (and be compared with) the mod's own settings file,
            // or what the player changes here would be taken for untouched defaults and dropped when the game starts
            if (title == CoreMods.NpcMindsTitle)
                global::NpcMinds.NpcModSettings.Prepare(mod);
            uiManager.PushWindow(new DaggerfallWorkshop.Game.Utility.ModSupport.ModSettings.ModSettingsWindow(uiManager, mod));
        }

        void SaveNpcAddonSettings()
        {
            if (addonNpcMindsEnabled != null)
                SetCoreModEnabled(CoreMods.NpcMindsTitle, addonNpcMindsEnabled.IsChecked, v => DaggerfallUnity.Settings.NpcMindsEnabled = v);
            if (addonNpcVoicesEnabled != null)
                SetCoreModEnabled(CoreMods.NpcVoicesTitle, addonNpcVoicesEnabled.IsChecked, v => DaggerfallUnity.Settings.NpcVoicesEnabled = v);
            if (addonClassicTalk != null)
            {
                global::NpcMinds.NpcMindsConfig.Settings.ClassicTalk = addonClassicTalk.IsChecked;
                global::NpcMinds.NpcMindsConfig.Settings.TalkStyleChosen = true;
                global::NpcMinds.NpcMindsConfig.Save();
            }
        }

        static void SetCoreModEnabled(string title, bool enabled, Action<bool> store)
        {
            store(enabled);
            // Reason: this window is shown before the game starts its mods, so the choice already counts for this launch
            Mod mod = CoreMods.Find(title);
            if (mod != null)
                mod.Enabled = enabled;
        }
    }
}
