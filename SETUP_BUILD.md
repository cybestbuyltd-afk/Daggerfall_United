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

## Core features folded in (Additionals tab)

Open launcher **Advanced** → top tab **Additionals**. Left list picks an addon page;
each page has **Enabled** (default on) plus that addon's settings.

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

### DREAM Remaster
- Setting: `[Enhancements] DreamGraphics`. The packs are read from `Build\DaggerfallUnity_Data\StreamingAssets\Dream`,
  a folder that exists only in `Build` (placed by hand, personal use only) - a deploy must never mirror-delete it.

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
| `-uishot` | saves pictures of every Additionals page and both NPC settings windows to `UiShots` in the data folder, then quits (the AI key is replaced by "saved") |
| `-uishot -uitoggle` | no pictures: flips every box and moves every slider of the Additionals tab, closes the window with Close, quits |
| `-uishot -uiclick` | no pictures: clicks every box and moves every slider, then quits without Close (checks that changes save at once) |
| `-worldshot` | with `-continue`: after the save is loaded, saves six pictures of the view (level, up 25, up 60; classic sky and live sky) to `UiShots`, then quits |
| `-vrskytest` | shows the live sky on a monitor whatever the Live Sky setting says |
| `-hotkeyshot` | with `-continue`: after the save is loaded, presses slot 1 and saves `UiShots/hotkey-bar.png`, then quits |

```powershell
.\Build\DaggerfallUnity.exe -batchmode -vrmode None -skipsetup -continue   # no window; kill it when done
.\Build\DaggerfallUnity.exe -vrmode None -windowed -uishot
.\Build\DaggerfallUnity.exe -windowed -skipsetup -continue -worldshot      # no -vrmode: also shows that SteamVR stays off
# The same with checks (refuses while the game or SteamVR runs, reports whether SteamVR was started, lists the pictures)
powershell -ExecutionPolicy Bypass -File ..\tools\test_worldshot.ps1
```