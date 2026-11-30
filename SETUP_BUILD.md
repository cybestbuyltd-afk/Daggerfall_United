# daggerfall-unity-master — local build

Unity: 2019.4.40f1 (project retargeted from 2019.4.41f2).
Arena2: uses existing settings.ini MyDaggerfallPath (Steam DAGGER folder).

## Build

```powershell
# Short junction (avoids long-path StagingArea issues)
cmd /c mklink /J C:\dfu-src "%CD%\daggerfall-unity-master"
# Burst AOT is off in BurstAotSettings_StandaloneWindows.json (rename IOException workaround)
& "C:\Program Files\Unity\Hub\Editor\2019.4.40f1\Editor\Unity.exe" -batchmode -quit -projectPath C:\dfu-src -executeMethod CommandLineBuild.BuildWindows64 -logFile ..\unity-build.log
# If StagingArea rename fails, salvage may still fill C:\dfu-out — then:
robocopy C:\dfu-src\Library\com.unity.addressables\aa\Windows C:\dfu-out\DaggerfallUnity_Data\StreamingAssets\aa /E
robocopy C:\dfu-out Build /E
```

## Run

```powershell
.\Build\DaggerfallUnity.exe -vrmode None
```

## Start screen and settings window

The start screen is a menu over a painted backdrop, under the **Daggerfall United** logo: **Play**, **Gameplay
settings**, **Controls & hotkeys**, **Audio & video**, **Built-in add-ons**, **Mod manager**, **Exit game**.
Every entry but Play and Exit opens the same settings window on a different page.

- Window layout: page list on the left, the lines of the open page on the right, **Esc Back** and **Save changes**
  at the bottom. The explanation of the line under the mouse is shown in the footer.
- A line is clicked to change it: On/Off flips; on a choice or a number the right part raises and the left part
  (or the right mouse button) lowers, and holding the button keeps counting. Mouse wheel and PageUp/PageDown
  scroll; Tab goes to the next page.
- **Esc Back** saves and closes (as the old Close button did). **Save changes** saves and stays.
- The options that used to sit on the start screen (vertical sync, invert mouse, mouse smoothing, left-handed,
  swing mode, controller, SDF fonts, nudity, health/fatigue colours, "always show this window") are lines of the
  settings pages now. "Always show this window" is under **Launcher options**.
- Code: `Assets/Scripts/Game/UserInterface/United/` (`UnitedTheme` colours and frames, `UnitedBox`/`UnitedButton`,
  `UnitedRow` one settings line, `UnitedShell` the window, `UnitedTitlePanel` the start menu) and
  `DaggerfallAdvancedSettingsWindow*.cs` (`.Pages` settings pages, `.Rows` line makers, `.Save`, `.Additionals`,
  `.NpcAddons`, `.HotkeyBar`, `.SkyAddon`). Art: `Assets/Resources/United/`. The window is drawn in a 512x288
  space and scaled to the screen; frames are painted from coloured rectangles, not textures.
- The mod list, a mod's settings window and the key bindings window keep their classic look; on the start screen
  they are drawn over the same backdrop.

## Core features folded in (Built-in add-ons)

Start screen **Built-in add-ons**. The left list picks an add-on page; each page has **Enable ...** (default on)
plus that add-on's settings. Built-in add-ons are listed only there, not on the start menu. ("Additionals" in the
notes below and in the code is the same list.)

### Custom Class Library
- Setting: `[Enhancements] CustomClassLibrary` (toggled on its Additionals page).
- Class select shows **Saved Classes...**; JSON under
  `%LocalAppData%Low\Daggerfall Workshop\Daggerfall Unity\CustomClassLibrary\`.

### Stat Roll Helper
- Setting: `[Enhancements] StatRollHelper` + AUTO target in `StatRollHelper/settings.json`.
- Attribute screen: TOTAL / BEST / AUTO; skills screen: REROLL / MIN ROLL.

### Virtual Reality
- Additionals page writes `DaggerfallVR.json` (Enabled, body, collisions, render scale).
- Standalone VR devices: **None, then OpenVR** (`boot.config`: `vr-device-list=None,OpenVR`). The game starts on the monitor and SteamVR is not touched; `VRSession` loads the OpenVR device itself only when VR is on (Additionals > Virtual Reality > Enabled, or `-vrmode openvr` / `-vr`). With OpenVR first, Unity started SteamVR on every launch, also with VR off. The OpenVR desktop package supplies `openvr_api.dll`. The Desktop shortcut passes no VR switch any more (it used to pass `-vrmode openvr`, which forced VR on with the box off), so the Enabled box alone decides; `-vrmode openvr` / `-vr` still force one run into VR and `-vrmode None` / `-novr` onto the monitor.
- Equipped item pictures are drawn on the body and gauntlets.

### DREAM (Remaster and 90s), Enemy Expansion, Expanded Textures, Real Grass: built-in packs
- Settings: `[Enhancements] DreamGraphics`, `DreamStyle` (0 Remaster, 1 90s), `EnemyExpansion`,
  `EnemyExpansionDreamArt`, `ExpandedTextures`, `ExpandedTexturesDreamArt`, `RealGrass`; all on their Built-in add-ons pages.
- The pack files are read from `Build\DaggerfallUnity_Data\StreamingAssets\Dream`, `Dream90s`, `EnemyExpansion`,
  `ExpandedTextures` and `RealGrass`. These folders exist only in `Build` (third-party work, personal use only) - a deploy
  must never mirror-delete them. `Dream` was placed by hand; the others, with the presets and spell icons
  that come with them, are put there by
  `powershell -ExecutionPolicy Bypass -File tools\install_builtin_packs.ps1` (from `mods download`; run it
  again after a new download, it copies only what changed and deletes nothing).
- How they are loaded and ordered: `CORE_ADDONS.md`, "Built-in packs".
- Check in the running game: `tools\run_core_test.ps1 -Visible -Switches "-continue -packcheck"` (see the switch table).
- Known lines in `Player.log` that are not faults of this build: two `[DETCustomRuntimeMaterials]` errors at
  start (the mod's holder object tests its name with capitals, its title is written without) and
  `Could not find vanilla background` (DREAM backgrounds, before a character is loaded).

### NPC Minds and NPC Voices (built in)
- Both mods are compiled into the game: nothing to install, both on by default
  (`[Enhancements] NpcMindsEnabled`, `NpcVoicesEnabled`; toggled on their Additionals pages).
- The only thing a player supplies is the AI key: copy it, then **Additionals > NPC Minds > Paste AI key from
  clipboard** (or F10 in game). It is stored in the player's data folder
  (`%LocalAppData%Low\Daggerfall Workshop\Daggerfall Unity\NpcMinds\api_key.txt`), never in the game folder.
  The page shows only a masked key.
- **All settings** on either page opens the game's own mod settings window (model, provider, toggles, voice...).
- Voice input works on a monitor and in VR: hold **Tab** (All settings > Voice input > VoiceKey), the middle mouse
  button or, in VR, the off-hand trigger; speak; let go. On the HUD, Tab while facing someone opens the talk first.
  The microphone is the one whose name contains the `Microphone` setting, else the Windows default. On a monitor
  the stock value `Headset Microphone` also means the Windows default (the headset is not worn there).
- How it is wired:
  - Source of truth stays the mod project (`daggerfall-unity\Assets\Game\Mods\NpcMinds`, `NpcVoices`).
    `tools\sync_npc_mods_to_core.ps1` copies the files unchanged into `Assets\Scripts\Game\NpcMinds|NpcVoices` and
    each `modsettings.json` into `Assets\Resources\CoreMods\<name>\`. Never edit the core copies by hand.
  - `Assets\Game\Addons\ModSupport\CoreMods.cs` registers each as a `Mod` without an asset bundle (`Mod.IsCore`),
    so the mods' entry point, save data, mod messages and settings window work as for a `.dfmod`.
    If a `.dfmod` with the same title is installed, the built-in copy steps aside.
  - `Assets\csc.rsp` defines `DFU_CORE_NPC` (one call differs between the game's compiler and the mod compiler).
  - `ShippedTools\` (next to `Assets`) is copied into the player's `StreamingAssets` by the build: Piper and its
    voice (`NpcVoices`), whisper and its model for voice input (`NpcListen`), `Mods\0Harmony.dll`. About 260 MB.
    Without that folder the mods fall back to downloading into the player's data folder on first start.
- A game with only built-in mods no longer rewrites the shared `Mods\GameData\Mods.json` (it used to blank the
  mod list of every other Daggerfall Unity install on the machine).

### How Additionals settings are kept
- Every box and slider of the Additionals tab is written to disk about half a second after it is changed
  (`WatchAdditionals` in `DaggerfallAdvancedSettingsWindow.Additionals.cs`); the Close button is not needed.
- All Daggerfall Unity installs share one `settings.ini`, and each deletes the settings it does not know when it
  starts. A stock 1.1.1 game therefore removes nine settings of this build (the five Additionals on/off boxes,
  `EnableObjectCulling`, `MeleeAttackDetection`, `MeleeAttackFriendlyProtection`, `DungeonsPoolSizeTarget`).
  `SettingsKeeper.cs` keeps a copy of the file as this build last wrote it (`settings.keep`) and puts missing
  settings back from it at start, before defaults are filled in (`Player.log`: "SettingsKeeper: N setting(s) ...").
- VR **Enabled** is the saved choice. `-vrmode openvr|None`, `-vr`, `-novr` decide one run only and are no longer
  written to `DaggerfallVR.json` (`VRConfig.EnabledChoice`); the page says when a shortcut decided the run.

### Live Sky (monitor and headset)
- `VRSky` draws the sky live (clouds, haze, distant land, stars) in the colours measured from Daggerfall's sky
  images. The headset always uses it. On a monitor it replaces the painted images while
  `[Enhancements] LiveSky=True` (Additionals > Live Sky > Enabled, default on; read every frame, so the box
  works at once). Off: the classic screen-space pictures (`DaggerfallSky.DrawInScreenSpace`).
- "Hills and woods on the horizon" on that page is `SkyDistantLand` in `DaggerfallVR.json`, shared with the headset.
- One extra `VRSky` object ("Live Sky (monitor)") is made at start and stands down while a headset session runs.

### Hotkey Bar
- Macadaynu's Hotkey Bar 0.9.0 is built in (`Assets/Scripts/Game/HotkeyBar`). It is on by default
  (`[Enhancements] HotkeyBarEnabled`). Additionals > Hotkey Bar sets on/off, show, slot pictures, size (5–25),
  slots (1–9) and rows (1–5). Position, spacing, scroll direction and the equip delay stay on the in-game
  window (press 0). Keys 1–9 use a slot. The mouse wheel changes row only when there is more than one row.
  An installed .dfmod titled "Hotkey Bar" takes the place of this copy. Changing Enabled needs a restart.
## Build and test from the command line

```powershell
# Build (add -Sync to pull the NPC mod sources first; -FixUsings adds usings the split mod files lack)
powershell -ExecutionPolicy Bypass -File ..\tools\build_core.ps1 -Sync -FixUsings
# Deploy (game must be closed; never /MIR)
robocopy C:\dfu-out Build /E
# The same with checks: refuses while the game runs, or waits for it to be closed, then confirms the copy
powershell -ExecutionPolicy Bypass -File ..\tools\deploy_core.ps1 -WaitMinutes 20
```

Switches for unattended test runs (results are read from `Player.log`):

| Switch | Effect |
| --- | --- |
| `-skipsetup` | goes straight to the main menu even when the options screen is set to show |
| `-continue` | loads the most recent saved game from the main menu |
| `-windowed` | 1280x720 window whatever the settings say |
| `-uishot` | saves pictures to `UiShots` in the data folder, then quits: `title.png` (start menu), `page-N.png` (settings pages), `page-0-hover.png`, `page-0-scrolled.png`, `mods.png`, `keybindings.png`, `modlist.png`, `additionals-N.png` (add-on pages), `settings-*.png` (both NPC settings windows, DREAM backgrounds, Enemy Expansion). The AI key is shown as "Saved". Changes no settings file. Needs the start screen: run without `-skipsetup` |
| `-uishot -uitoggle` | no pictures: flips every box and moves every slider of the Additionals tab, closes the window with Close, quits |
| `-uishot -uiclick` | no pictures: clicks every box and moves every slider, then quits without Close (checks that changes save at once) |
| `-uishot -uimenu` | no pictures: presses the five settings entries of the start menu and logs the page each one opened ("LaunchUiShot: menu entry N -> header / page"). Changes nothing. Play and Exit are not pressed |
| `-uishot -uirows` | no pictures: clicks every On/Off and every choice line of every page the way the mouse does, presses Save changes, quits (`Player.log`: "LaunchUiShot: rows changed N, not changed M"). Like the two above it changes the real settings: back up `settings.ini`, `settings.bak`, `settings.keep`, `DaggerfallVR.json`, `StatRollHelper\settings.json` and `Mods\GameData` first and put them back after |
| `-uishot -uipacks` | no pictures: on the start screen switches the DREAM style, turns Enemy Expansion and Expanded Textures off and on, presses Save changes after each step and logs the packs then loaded ("LaunchUiShot: packs, ..."); the last step puts the choices back. It rewrites `settings.ini`: guard the settings as for `-uirows` |
| `-packcheck` | with `-continue`: after the save is loaded logs "Pack check: ..." lines - every built-in pack in load order with the files it supplies and the ones a higher pack overrides, the number of enemies and the names of new ones, the size of one wall texture and the pack it comes from, one new enemy placed in front of the player - saves `UiShots/pack-view.png` and `pack-enemy.png`, quits. Nothing is saved |
| `-packcheck -packswap` | the same, but first changes to the other DREAM style the way the start screen does (packs let go and loaded again before the game starts its mods). The setting is changed in memory: guard the settings |
| `-worldshot` | with `-continue`: after the save is loaded, saves six pictures of the view (level, up 25, up 60; classic sky and live sky) to `UiShots`, then quits |
| `-vrskytest` | shows the live sky on a monitor whatever the Live Sky setting says |
| `-hotkeyshot` | with `-continue`: after the save is loaded, presses slot 1 and saves `UiShots/hotkey-bar.png`, then quits |
| `-loadsave N` | loads the save in folder `SAVEN` from the main menu (a test that needs one certain save) |
| `-npcproof1` / `-npcproof2` / `-npcproof3` | with `-continue`: proof that NPC state belongs to the save. 1: mark, save, mark again, load, check, mark, quit. 2: after the restart only the saved mark is there; removes its test save. 3: the player's own save holds no mark. Lines `NPC proof N: ... PASS/FAIL` |
| `-npcchord` | after the save is loaded: runs the NPC society tests and all town checks in a sandbox, writes `NpcMinds\chord_result.txt` and `*_test.txt`, quits |

```powershell
.\Build\DaggerfallUnity.exe -batchmode -vrmode None -skipsetup -continue   # no window; kill it when done
.\Build\DaggerfallUnity.exe -vrmode None -windowed -uishot
.\Build\DaggerfallUnity.exe -windowed -skipsetup -continue -worldshot      # no -vrmode: also shows that SteamVR stays off
# The same with checks (refuses while the game or SteamVR runs, reports whether SteamVR was started, lists the pictures)
powershell -ExecutionPolicy Bypass -File ..\tools\test_worldshot.ps1
# Pictures of the start menu and every settings page (-Setup leaves out -skipsetup so the start screen shows)
powershell -ExecutionPolicy Bypass -File ..\tools\run_core_test.ps1 -Setup -Switches "-uishot -screen-width 1280 -screen-height 720" -Seconds 120 -Pattern "LaunchUiShot|Exception|TextError"
# NPC tests without touching the keyboard: the window starts minimised and never becomes the active window
powershell -ExecutionPolicy Bypass -File ..\tools\run_core_test.ps1 -Switches "-loadsave 14 -npcchord" -Seconds 600 -Pattern "Start window|NPC chord|NPC Minds load:"
powershell -ExecutionPolicy Bypass -File ..\tools\npc_test_report.ps1 -Minutes 6     # what passed, what did not
powershell -ExecutionPolicy Bypass -File ..\tools\run_core_test.ps1 -Switches "-continue -npcproof1" -Seconds 240 -Pattern "NPC proof"
```