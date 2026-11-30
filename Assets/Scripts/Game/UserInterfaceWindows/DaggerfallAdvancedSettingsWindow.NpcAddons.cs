// Reason: Additionals pages of the two core mods (NPC Minds, NPC Voices): on/off, the AI key, and a button to the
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
        TextLabel addonNpcMindsKeyState;

        void BuildNpcMindsPage(Panel panel)
        {
            float localY = 0;
            localY = AddAddonSectionTitle(panel, "addonNpcMinds", localY);
            localY = AddAddonInfo(panel, GetText("addonNpcMindsBlurb"), localY);

            float prevY = y;
            y = localY;
            addonNpcMindsEnabled = AddCheckbox(panel, "addonEnabled", DaggerfallUnity.Settings.NpcMindsEnabled);
            addonNpcMindsKeyState = AddInfo(panel, NpcMindsKeyState(), GetInfo("npcMindsPasteKey"));
            AddAddonButton(panel, "npcMindsPasteKey", PasteNpcMindsKey);
            AddAddonButton(panel, "addonAllSettings", () => OpenCoreModSettings(CoreMods.NpcMindsTitle));
            localY = y;
            y = prevY;

            AddAddonInfo(panel, GetText("npcMindsKeyHint"), localY);
        }

        void BuildNpcVoicesPage(Panel panel)
        {
            float localY = 0;
            localY = AddAddonSectionTitle(panel, "addonNpcVoices", localY);
            localY = AddAddonInfo(panel, GetText("addonNpcVoicesBlurb"), localY);

            float prevY = y;
            y = localY;
            addonNpcVoicesEnabled = AddCheckbox(panel, "addonEnabled", DaggerfallUnity.Settings.NpcVoicesEnabled);
            // Reason: tells at a glance whether the voice came with the game or still has to be downloaded
            AddInfo(panel, GetText(global::NpcVoices.PiperEngine.IsInstalled ? "npcVoicesReady" : "npcVoicesMissing"),
                GetInfo("addonNpcVoices"));
            AddAddonButton(panel, "addonAllSettings", () => OpenCoreModSettings(CoreMods.NpcVoicesTitle));
            y = prevY;
        }

        /// <summary>A full-width button on an addon page, placed at the running row.</summary>
        Button AddAddonButton(Panel panel, string textKey, Action onClick)
        {
            Button button = DaggerfallUI.AddButton(new Vector2(0, y), new Vector2(panel.Size.x, 9), panel);
            button.Label.Text = GetText(textKey);
            button.Label.TextScale = itemTextScale;
            button.BackgroundColor = new Color(0f, 0.5f, 0f, 0.4f);
            button.Outline.Enabled = true;
            button.ToolTip = defaultToolTip;
            button.ToolTipText = GetInfo(textKey);
            button.OnMouseClick += (sender, position) => onClick();
            y += itemSpacing + 2;
            return button;
        }

        /// <summary>"AI key: sk-or...1a2b" or "AI key: not set". Only the masked key is ever shown.</summary>
        static string NpcMindsKeyState()
        {
            string shown = global::NpcMinds.NpcMindsConfig.MaskedKey();
            // Reason: the pictures a "-uishot" test run saves must not hold even a part of the key
            if (shown != "not set" && DaggerfallWorkshop.Game.Utility.SceneControl.HasLaunchArg(DaggerfallWorkshop.Game.Utility.LaunchUiShot.Switch))
                shown = "saved";
            return string.Format(GetText("npcMindsKeyState"), shown);
        }

        /// <summary>Takes the AI key from the clipboard (the game's text boxes cannot paste) and stores it in the player's data folder.</summary>
        void PasteNpcMindsKey()
        {
            string key = (GUIUtility.systemCopyBuffer ?? "").Trim();
            // Reason: the mod's own rule for a key (NpcModSettings.PasteKey): one word, longer than 8 characters
            if (key.Length > 8 && key.IndexOfAny(new char[] { ' ', '\t', '\r', '\n' }) < 0)
            {
                global::NpcMinds.NpcMindsConfig.SetApiKey(key);
                addonNpcMindsKeyState.Text = NpcMindsKeyState();
            }
            else
                addonNpcMindsKeyState.Text = GetText("npcMindsKeyNoClipboard");
        }

        /// <summary>Number of pages on the Additionals tab.</summary>
        public int AdditionalsPageCount { get { return addonPages.Count; } }

        /// <summary>Opens the Additionals tab on one of its pages ("-uishot" test runs).</summary>
        public void ShowAdditionalsPage(int index)
        {
            SelectPage(GetText("additionals"));
            SelectAddonPage(index);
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
