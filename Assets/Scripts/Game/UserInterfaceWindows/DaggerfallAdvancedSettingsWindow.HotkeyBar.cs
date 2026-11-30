// Reason: Additionals page of the built-in Hotkey Bar (Macadaynu's mod, folded into the game): on/off, and the
// look of the bar. Slot contents stay in the save; position and the rest stay on the in-game window (press 0).
using DaggerfallWorkshop.Game.UserInterface;
using Assets.Scripts.Game.MacadaynuMods.HotkeyBar;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    public partial class AdvancedSettingsWindow
    {
        Checkbox addonHotkeyBarEnabled;
        Checkbox addonHotkeyShow;
        Checkbox addonHotkeyPictures;
        HorizontalSlider addonHotkeySize;
        HorizontalSlider addonHotkeySlots;
        HorizontalSlider addonHotkeyRows;

        void BuildHotkeyBarPage(Panel panel)
        {
            HotkeySettings settings = HotkeySettings.ReadFile();
            float localY = 0;
            localY = AddAddonSectionTitle(panel, "addonHotkeyBar", localY);
            localY = AddAddonInfo(panel, GetText("addonHotkeyBarBlurb"), localY);

            float prevY = y;
            y = localY;
            addonHotkeyBarEnabled = AddCheckbox(panel, "addonEnabled", DaggerfallUnity.Settings.HotkeyBarEnabled);
            addonHotkeyShow = AddCheckbox(panel, "hotkeyShowBar", settings.DisplayHotkeys);
            addonHotkeyPictures = AddCheckbox(panel, "hotkeySlotPictures", settings.UseCustomPanels);
            addonHotkeySize = AddSlider(panel, "hotkeyBarSize", 5, 25, settings.PanelSize);
            addonHotkeySlots = AddSlider(panel, "hotkeySlots", 1, 9, settings.MaxSlots);
            addonHotkeyRows = AddSlider(panel, "hotkeyRows", 1, 5, settings.MaxRows);
            y = prevY;
        }

        void SaveHotkeyBarSettings()
        {
            if (addonHotkeyBarEnabled == null)
                return;
            DaggerfallUnity.Settings.HotkeyBarEnabled = addonHotkeyBarEnabled.IsChecked;
            // Reason: keep position, spacing and the toggles this page does not show
            HotkeySettings settings = HotkeySettings.ReadFile();
            settings.DisplayHotkeys = addonHotkeyShow.IsChecked;
            settings.UseCustomPanels = addonHotkeyPictures.IsChecked;
            settings.PanelSize = addonHotkeySize.Value;
            settings.MaxSlots = addonHotkeySlots.Value;
            settings.MaxRows = addonHotkeyRows.Value;
            HotkeySettings.WriteFile(settings);
        }
    }
}
