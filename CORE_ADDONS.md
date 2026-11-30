# Core addons (Built-in add-ons)

Folded-in features live on the start screen under **Built-in add-ons** (and nowhere else on the start menu).
Each add-on has its own page: **Enable ...** (default on) + that add-on's settings.

## Current addons

| Addon | Enable key (`settings.ini` `[Enhancements]`) | Extra settings |
|-------|-----------------------------------------------|----------------|
| Custom Class Library | `CustomClassLibrary` | — |
| Stat Roll Helper | `StatRollHelper` | AUTO target below max → `StatRollHelper/settings.json` |
| Virtual Reality | `DaggerfallVR.json` Enabled | body, collisions, render scale |
| DREAM | `DreamGraphics` | style `DreamStyle` (0 Remaster, 1 90s); the backgrounds pack's own settings |
| NPC Minds | `NpcMindsEnabled` | AI key (paste), all settings in the mod settings window |
| NPC Voices | `NpcVoicesEnabled` | all settings in the mod settings window |
| Live Sky | `LiveSky` | hills and woods on the horizon (`DaggerfallVR.json`) |
| Hotkey Bar | `HotkeyBarEnabled` | show, slot pictures, size, slots, rows |
| Enemy Expansion | `EnemyExpansion` | DREAM art `EnemyExpansionDreamArt`; the mod's own settings |
| Expanded Textures | `ExpandedTextures` | DREAM art `ExpandedTexturesDreamArt` |
| Real Grass | `RealGrass` | the mod's own settings (style, density, colours, distance) |

The first eight are code compiled into the game. DREAM, Enemy Expansion, Expanded Textures and Real Grass are **built-in
packs**: `.dfmod` files other people made, which the game loads by itself from a folder of its own.

## Built-in packs

`Assets/Game/Addons/ModSupport/BuiltInPacks.cs` names the folders and the order; `ModManager.LoadBuiltInPacks()`
loads them under every installed mod (negative load priority, not shown in the mod list, not written to `Mods.json`).

| Folder under `StreamingAssets` | Holds | Loaded when |
|---|---|---|
| `ExpandedTextures` | `daggerfall expanded textures.dfmod`, `... - dream.dfmod` | `ExpandedTextures`; the `- dream` file only with `ExpandedTexturesDreamArt` |
| `RealGrass` | `realgrass.dfmod` | `RealGrass` |
| `EnemyExpansion` | `daggerfall enemy expansion.dfmod`, `... - dream.dfmod` | `EnemyExpansion`; the `- dream` file only with `EnemyExpansionDreamArt` |
| `Dream` | the 13 DREAM remaster packs | `DreamGraphics` and `DreamStyle=0` |
| `Dream90s` | the 13 DREAM 90s packs + its mod compatibility patch | `DreamGraphics` and `DreamStyle=1` |

- Order, lowest first: Expanded Textures, its DREAM art, Real Grass, Enemy Expansion, its DREAM art, then the DREAM packs in
  the order of the author's load order list (HUD & MENU ... TEXTURES, the compatibility patch last). A later pack
  wins where two hold the same file.
- The two DREAM styles hold the same file names and the same scripts, so only one of them is ever loaded.
- A mod of the same title installed in `StreamingAssets/Mods` wins: the built-in copy is then not loaded.
- A change made on the start screen is applied at once (`ModManager.ReloadBuiltInPacks()`: the pack files are let
  go and the wanted ones loaded) and so counts for the game started with Play. Once the game has started its mods
  the change counts from the next launch, and the page says so.
- The settings a pack brings along (DREAM backgrounds, Enemy Expansion) open in the game's own mod settings
  window from the add-on page and are saved like any mod's (`Mods/GameData/<GUID>/modsettings.json`).
- The pack files are not part of the source tree (third-party work, personal use). `tools\install_builtin_packs.ps1`
  copies them from the downloads folder into a game folder, with their presets and spell icons; it never deletes.
- A folder that is missing or empty gives nothing; the page then shows **Not installed**.
- To add another pack mod: a folder constant and its place in `BuiltInPacks.WantedFiles()`, a setting, a page in
  `DaggerfallAdvancedSettingsWindow.Packs.cs`, a line in the install script.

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
