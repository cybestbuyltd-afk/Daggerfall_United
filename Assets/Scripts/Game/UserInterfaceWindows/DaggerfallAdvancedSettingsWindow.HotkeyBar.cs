// Reason: add-on page of the built-in Hotkey Bar (Macadaynu's mod, folded into the game): on/off, and the
// look of the bar. Slot contents stay in the save; position and the rest stay on the in-game window (press 0).
using UnityEngine;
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

        void BuildHotkeyBarPage()
        {
            HotkeySettings settings = HotkeySettings.ReadFile();
            addonHotkeyBarEnabled = BeginAddonPage("addonHotkeyBar", "torch", DaggerfallUnity.Settings.HotkeyBarEnabled);
            addonHotkeyShow = AddCheckbox("hotkeyShowBar", settings.DisplayHotkeys);
            addonHotkeyPictures = AddCheckbox("hotkeySlotPictures", settings.UseCustomPanels);
            addonHotkeySize = AddSlider("hotkeyBarSize", 5, 25, settings.PanelSize);
            addonHotkeySlots = AddSlider("hotkeySlots", 1, 9, settings.MaxSlots);
            addonHotkeyRows = AddSlider("hotkeyRows", 1, 5, settings.MaxRows);
            shell.Add(page, UnitedRow.Custom(new HotkeyPreview(addonHotkeySlots, addonHotkeySize), UnitedShell.ListWidth));
            AddNote(GetText("addonHotkeyBarBlurb"));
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

        /// <summary>
        /// A row of numbered boxes: as many as the bar has slots, growing with the chosen slot size.
        /// Reason: shows what "Slots" and "Slot size" do without starting a game. It is a sketch, not the bar itself.
        /// </summary>
        class HotkeyPreview : Panel
        {
            readonly HorizontalSlider slots, size;
            readonly TextLabel[] numbers = new TextLabel[9];

            public HotkeyPreview(HorizontalSlider slots, HorizontalSlider size)
            {
                this.slots = slots;
                this.size = size;
                Size = new Vector2(UnitedShell.ListWidth - 8, 26);
                for (int i = 0; i < numbers.Length; i++)
                    numbers[i] = UnitedTheme.Label(this, (i + 1).ToString(), 0, 0, UnitedTheme.Gold, 0.7f);
            }

            // Side of one box: the smallest slot size is drawn 12 wide, the largest 24
            float Side { get { return Mathf.Lerp(12f, 24f, Mathf.InverseLerp(5, 25, size.Value)); } }

            public override void Update()
            {
                base.Update();
                float side = Side;
                for (int i = 0; i < numbers.Length; i++)
                {
                    numbers[i].Enabled = i < slots.Value;
                    numbers[i].Position = new Vector2(i * (side + 3) + 3, (Size.y - side) * 0.5f + 2);
                }
            }

            public override void Draw()
            {
                if (!Enabled)
                    return;
                Rect rect = Rectangle;
                float side = Side;
                for (int i = 0; i < slots.Value && i < numbers.Length; i++)
                {
                    Rect box = new Rect(rect.x + i * (side + 3) * LocalScale.x, rect.y + (Size.y - side) * 0.5f * LocalScale.y,
                        side * LocalScale.x, side * LocalScale.y);
                    UnitedTheme.Paint(box, LocalScale.x, UnitedTheme.Frames.Slot, false);
                }
                base.Draw();
            }
        }
    }
}
