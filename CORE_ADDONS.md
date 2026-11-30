# Core addons (Additionals tab)

Folded-in features live under Advanced Settings → **Additionals**.
Each addon has its own page: **Enabled** (default on) + that addon's settings.

## Current addons

| Addon | Enable key (`settings.ini` `[Enhancements]`) | Extra settings |
|-------|-----------------------------------------------|----------------|
| Custom Class Library | `CustomClassLibrary` | — |
| Stat Roll Helper | `StatRollHelper` | AUTO target below max → `StatRollHelper/settings.json` |
| Virtual Reality | `DaggerfallVR.json` Enabled | body, collisions, render scale |

## Adding the next folded mod

1. `defaults.ini.txt` + `SettingsManager` property (default **True**).
2. `GameSettings.txt` keys: `addonYourName`, `addonYourNameInfo`, `addonYourNameBlurb`, plus any option keys.
3. In `DaggerfallAdvancedSettingsWindow.Additionals.cs`:
   - nav button + content panel page
   - **Enabled** checkbox
   - addon-specific controls
   - save in `SaveAdditionalsSettings()`
4. Gate runtime behaviour on `DaggerfallUnity.Settings.YourFlag`.
5. Rebuild (`CommandLineBuild.BuildWindows64`), deploy to `Build\`, run `-vrmode None`.
