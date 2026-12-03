// Reason: add-on page of the New Classic UI (RetroUI): on/off, which parts are drawn in the new look, and the
// choice of talk window. The talk window choice lives here (not on the NPC Minds page) because it is a choice
// of look, and every choice of look is on this one page.
using DaggerfallWorkshop.Game.UserInterface;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    public partial class AdvancedSettingsWindow
    {
        Checkbox addonNewClassicEnabled;
        Checkbox addonNewClassicHud;
        Checkbox addonNewClassicWindows;
        Checkbox addonNewClassicMessagesTop;
        Checkbox addonClassicTalk;

        void BuildNewClassicPage()
        {
            SettingsManager settings = DaggerfallUnity.Settings;
            addonNewClassicEnabled = BeginAddonPage("addonNewClassic", "gem", settings.NewClassicUI);
            addonNewClassicHud = AddCheckbox("newClassicHud", settings.NewClassicHUD);
            addonNewClassicWindows = AddCheckbox("newClassicWindows", settings.NewClassicWindows);
            // Reason: where the game's messages stand while playing - the tall panel above the quick slots or a thin line at the top
            addonNewClassicMessagesTop = AddCheckbox("newClassicMessages", settings.NewClassicMessagesTop);
            page.Rows[page.Rows.Count - 1].SetToggleWords(GetText("newClassicMessagesTop"), GetText("newClassicMessagesBottom"));
            // Reason: the same choice as F10 > Talk window, kept here so it can be made before a game is loaded.
            addonClassicTalk = AddCheckbox(GetText("npcMindsTalkWindow"), GetText("npcMindsTalkWindowInfo"), global::NpcMinds.NpcMindsConfig.Settings.ClassicTalk);
            page.Rows[page.Rows.Count - 1].SetToggleWords(GetText("npcMindsTalkClassic"), GetText("npcMindsTalkNew"));
            AddNote(GetText("addonNewClassicBlurb"));
        }

        void SaveNewClassicSettings()
        {
            if (addonNewClassicEnabled == null)
                return;
            SettingsManager settings = DaggerfallUnity.Settings;
            bool changed = settings.NewClassicUI != addonNewClassicEnabled.IsChecked ||
                settings.NewClassicWindows != addonNewClassicWindows.IsChecked;
            settings.NewClassicUI = addonNewClassicEnabled.IsChecked;
            settings.NewClassicHUD = addonNewClassicHud.IsChecked;
            settings.NewClassicWindows = addonNewClassicWindows.IsChecked;
            settings.NewClassicMessagesTop = addonNewClassicMessagesTop.IsChecked;

            global::NpcMinds.NpcMindsConfig.Settings.ClassicTalk = addonClassicTalk.IsChecked;
            global::NpcMinds.NpcMindsConfig.Settings.TalkStyleChosen = true;
            global::NpcMinds.NpcMindsConfig.Save();

            // Reason: the game keeps one inventory, character and spellbook window alive; they are made again
            // so the next one opened already has the chosen look.
            if (changed && DaggerfallUI.HasInstance)
                DaggerfallUI.Instance.ReinstantiatePersistentWindowInstances();
        }
    }
}
