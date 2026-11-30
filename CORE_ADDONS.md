# Core addons (Built-in add-ons)

Folded-in features live on the start screen under **Built-in add-ons** (and nowhere else on the start menu).
Each add-on has its own page: **Enable ...** (default on) + that add-on's settings.

## Current addons

| Addon | Enable key (`settings.ini` `[Enhancements]`) | Extra settings |
|-------|-----------------------------------------------|----------------|
| Custom Class Library | `CustomClassLibrary` | — |
| Stat Roll Helper | `StatRollHelper` | AUTO target below max → `StatRollHelper/settings.json` |
| Virtual Reality | `DaggerfallVR.json` Enabled | body, collisions, render scale |
| DREAM Remaster | `DreamGraphics` | — |
| NPC Minds | `NpcMindsEnabled` | AI key (paste), all settings in the mod settings window |
| NPC Voices | `NpcVoicesEnabled` | all settings in the mod settings window |
| Live Sky | `LiveSky` | hills and woods on the horizon (`DaggerfallVR.json`) |
| Hotkey Bar | `HotkeyBarEnabled` | show, slot pictures, size, slots, rows |

## Adding the next folded mod

1. `defaults.ini.txt` + `SettingsManager` property (default **True**).
2. `GameSettings.txt` keys: `addonYourName`, `addonYourNameInfo`, `addonYourNameBlurb`, plus any option keys.
3. In `DaggerfallAdvancedSettingsWindow.Additionals.cs`:
   - a page in `Additionals()`: `BeginAddonPage(titleKey, icon, enabled)` adds the page, its entry in the left
     list and the **Enable ...** line (the checkbox field must be named `addon...` so the test runs find it)
   - add-on lines with `AddCheckbox` / `AddSlider` / `AddLink` / `AddNote` (`.Rows.cs`)
   - save in `SaveAdditionalsSettings()`
   - an icon: 30x30 PNG `Assets/Resources/United/UnitedIcon_<name>.png`
4. Gate runtime behaviour on `DaggerfallUnity.Settings.YourFlag`.
5. Rebuild (`CommandLineBuild.BuildWindows64`), deploy to `Build\`, run `-vrmode None`.
