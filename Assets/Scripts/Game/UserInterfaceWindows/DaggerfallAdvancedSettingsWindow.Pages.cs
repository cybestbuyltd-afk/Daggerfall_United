// Reason: the settings pages of the window (list "SETTINGS") and the mod manager page. One method per page,
// one line per option, grouped under section titles. The built-in add-ons have their own files.
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    public partial class AdvancedSettingsWindow
    {
        void BuildSettingsPages()
        {
            Gameplay();
            Interface();
            Enhancements();
            Video();
            Audio();
            Accessibility();
            Controls();
            Launcher();
        }

        void Gameplay()
        {
            BeginPage(groupSettings, "gamePlay", "unitedGameplaySettings", "sword");

            AddSectionTitle("game");
            startInDungeon = AddCheckbox("startInDungeon", DaggerfallUnity.Settings.StartInDungeon);
            smallerDungeons = AddCheckbox("smallerDungeons", DaggerfallUnity.Settings.SmallerDungeons);
            randomDungeonTextures = AddSlider("randomDungeonTextures",
                DaggerfallUnity.Settings.RandomDungeonTextures, TextManager.Instance.GetLocalizedTextList("dungeonTextureModes", TextCollections.TextSettings));
            cameraRecoilStrength = AddSlider("cameraRecoilStrength",
                DaggerfallUnity.Settings.CameraRecoilStrength, TextManager.Instance.GetLocalizedTextList("cameraRecoilStrengths", TextCollections.TextSettings));

            AddSectionTitle("meleeAttacks");
            meleeAttackDetection = AddSlider("meleeAttackDetection",
                DaggerfallUnity.Settings.MeleeAttackDetection, TextManager.Instance.GetLocalizedTextList("meleeAttackDetectionModes", TextCollections.TextSettings));
            meleeAttackFriendlyProtection = AddCheckbox("meleeAttackFriendlyProtection", DaggerfallUnity.Settings.MeleeAttackFriendlyProtection);

            AddSectionTitle("spells");
            spellLighting = AddCheckbox("spellLighting", DaggerfallUnity.Settings.EnableSpellLighting);
            spellShadows = AddCheckbox("spellShadows", DaggerfallUnity.Settings.EnableSpellShadows);
        }

        void Interface()
        {
            BeginPage(groupSettings, "interface", "unitedGameplaySettings", "shield");

            AddSectionTitle("hud");
            crosshair = AddCheckbox("crosshair", DaggerfallUnity.Settings.Crosshair);
            vitalsIndicators = AddCheckbox("vitalsIndicators", DaggerfallUnity.Settings.EnableVitalsIndicators);
            swapHealthAndFatigue = AddCheckbox("swapHealthAndFatigue", DaggerfallUnity.Settings.SwapHealthAndFatigueColors, menuTable);
            interactionModeIcon = AddSlider("interactionModeIcon",
                Enum.IsDefined(typeof(InteractionModeIconModes), DaggerfallUnity.Settings.InteractionModeIcon) ? (int)Enum.Parse(typeof(InteractionModeIconModes), DaggerfallUnity.Settings.InteractionModeIcon) : 0,
                TextManager.Instance.GetLocalizedTextList("interactionModeIconModes", TextCollections.TextSettings));
            arrowCounter = AddCheckbox("arrowCounter", DaggerfallUnity.Settings.EnableArrowCounter);
            leftHandWeapons = AddCheckbox("leftHandWeapons", DaggerfallUnity.Settings.Handedness == 1, menuTable);

            AddSectionTitle("gui");
            showQuestJournalClocksAsCountdown = AddCheckbox("showQuestJournalClocksAsCountdown", DaggerfallUnity.Settings.ShowQuestJournalClocksAsCountdown);
            inventoryInfoPanel = AddCheckbox("inventoryInfoPanel", DaggerfallUnity.Settings.EnableInventoryInfoPanel);
            enhancedItemLists = AddCheckbox("enhancedItemLists", DaggerfallUnity.Settings.EnableEnhancedItemLists);
            enableModernConversationStyleInTalkWindow = AddCheckbox("enableModernConversationStyleInTalkWindow", DaggerfallUnity.Settings.EnableModernConversationStyleInTalkWindow);
            iconsPositioningScheme = AddSlider("iconsPositioningScheme",
                Enum.IsDefined(typeof(IconsPositioningSchemes), DaggerfallUnity.Settings.IconsPositioningScheme) ? (int)Enum.Parse(typeof(IconsPositioningSchemes), DaggerfallUnity.Settings.IconsPositioningScheme) : 0,
                TextManager.Instance.GetLocalizedTextList("iconsPositioningSchemes", TextCollections.TextSettings));
            helmAndShieldMaterialDisplay = AddSlider("helmAndShieldMaterialDisplay",
                DaggerfallUnity.Settings.HelmAndShieldMaterialDisplay, TextManager.Instance.GetLocalizedTextList("helmAndShieldMaterialDisplay", TextCollections.TextSettings));
            geographicBackgrounds = AddCheckbox("geographicBackgrounds", DaggerfallUnity.Settings.EnableGeographicBackgrounds);
            dungeonExitWagonPrompt = AddCheckbox("dungeonExitWagonPrompt", DaggerfallUnity.Settings.DungeonExitWagonPrompt);
            travelMapLocationsOutline = AddCheckbox("travelMapLocationsOutline", DaggerfallUnity.Settings.TravelMapLocationsOutline);
            playerNudity = AddCheckbox("playerNudity", DaggerfallUnity.Settings.PlayerNudity, menuTable);

            AddSectionTitle("tooltips");
            toolTips = AddCheckbox("toolTips", DaggerfallUnity.Settings.EnableToolTips);
            toolTipDelayInSeconds = AddSlider("toolTipDelayInSeconds", 0, 10, DaggerfallUnity.Settings.ToolTipDelayInSeconds);
            toolTipTextColor = AddColorPicker("toolTipTextColor", DaggerfallUnity.Settings.ToolTipTextColor);
            toolTipBackgroundColor = AddColorPicker("toolTipBackgroundColor", DaggerfallUnity.Settings.ToolTipBackgroundColor);
        }

        void Enhancements()
        {
            BeginPage(groupSettings, "enhancements", "unitedGameplaySettings", "scroll");

            AddSectionTitle("game");
            gameConsole = AddCheckbox("gameConsole", DaggerfallUnity.Settings.LypyL_GameConsole);
            nearDeathWarning = AddCheckbox("nearDeathWarning", DaggerfallUnity.Settings.NearDeathWarning);
            alternateRandomEnemySelection = AddCheckbox("alternateRandomEnemySelection", DaggerfallUnity.Settings.AlternateRandomEnemySelection);
            advancedClimbing = AddCheckbox("advancedClimbing", DaggerfallUnity.Settings.AdvancedClimbing);
            combatVoices = AddCheckbox("combatVoices", DaggerfallUnity.Settings.CombatVoices);
            enemyInfighting = AddCheckbox("enemyInfighting", DaggerfallUnity.Settings.EnemyInfighting);
            enhancedCombatAI = AddCheckbox("enhancedCombatAI", DaggerfallUnity.Settings.EnhancedCombatAI);
            allowMagicRepairs = AddCheckbox("allowMagicRepairs", DaggerfallUnity.Settings.AllowMagicRepairs);
            instantRepairs = AddCheckbox("instantRepairs", DaggerfallUnity.Settings.InstantRepairs);
            guildQuestListBox = AddCheckbox("guildQuestListBox", DaggerfallUnity.Settings.GuildQuestListBox);
            bowLeftHandWithSwitching = AddCheckbox("bowLeftHandWithSwitching", DaggerfallUnity.Settings.BowLeftHandWithSwitching);
            loiterLimitInHours = AddSlider("loiterLimitInHours", 3, 12, DaggerfallUnity.Settings.LoiterLimitInHours);

            AddSectionTitle("light");
            dungeonAmbientLightScale = AddSlider("dungeonAmbientLightScale", 0, 1, DaggerfallUnity.Settings.DungeonAmbientLightScale);
            nightAmbientLightScale = AddSlider("nightAmbientLightScale", 0, 1, DaggerfallUnity.Settings.NightAmbientLightScale);
            playerTorchLightScale = AddSlider("playerTorchLightScale", 0, 1, DaggerfallUnity.Settings.PlayerTorchLightScale);
            playerTorchFromItems = AddCheckbox("playerTorchFromItems", DaggerfallUnity.Settings.PlayerTorchFromItems);

            AddSectionTitle("modSystem");
            modSystem = AddCheckbox("modSystem", DaggerfallUnity.Settings.LypyL_ModSystem);
            assetInjection = AddCheckbox("assetInjection", DaggerfallUnity.Settings.AssetInjection);
            compressModdedTextures = AddCheckbox("compressModdedTextures", DaggerfallUnity.Settings.CompressModdedTextures);
        }

        void Video()
        {
            BeginPage(groupSettings, "video", "unitedAudioVideo", "gem");

            AddSectionTitle("basic");
            resolution = AddSlider("resolution",
                Array.FindIndex(resolutions, x => x.width == DaggerfallUnity.Settings.ResolutionWidth && x.height == DaggerfallUnity.Settings.ResolutionHeight),
                resolutions.Select(x => string.Format("{0}x{1}", x.width, x.height)).ToArray());
            resolution.OnScroll += Resolution_OnScroll;
            fullscreen = AddCheckbox("fullscreen", DaggerfallUnity.Settings.Fullscreen);
            fullscreen.OnToggleState += Fullscreen_OnToggleState;
            vsync = AddCheckbox("vsync", DaggerfallUnity.Settings.VSync, menuTable);
            runInBackground = AddCheckbox("runInBackground", DaggerfallUnity.Settings.RunInBackground);
            qualityLevel = AddSlider("qualityLevel", DaggerfallUnity.Settings.QualityLevel, TextManager.Instance.GetLocalizedTextList("qualitySettings", TextCollections.TextSettings));
            qualityLevel.OnScroll += QualityLevel_OnScroll;
            upscaler = AddSlider("upscaler", DaggerfallUnity.Settings.Upscaler,
                "upscalerOff", "upscalerSharpen", "upscalerFsrQuality", "upscalerFsrBalanced", "upscalerFsrPerformance");
            sdfFontRendering = AddCheckbox("sdfFontRendering", DaggerfallUnity.Settings.SDFFontRendering, menuTable);
            sdfFontRendering.OnToggleState += SDFFontRendering_OnToggleState;
            string[] filterModes = TextManager.Instance.GetLocalizedTextList("filterModes", TextCollections.TextSettings);
            mainFilterMode = AddSlider("mainFilterMode", DaggerfallUnity.Settings.MainFilterMode, filterModes);
            guiFilterMode = AddSlider("guiFilterMode", DaggerfallUnity.Settings.GUIFilterMode, filterModes);
            videoFilterMode = AddSlider("videoFilterMode", DaggerfallUnity.Settings.VideoFilterMode, filterModes);

            AddSectionTitle("advanced");
            fovSlider = AddSlider("fovSlider", 60, 120, DaggerfallUnity.Settings.FieldOfView);
            terrainDistance = AddSlider("terrainDistance", 1, 4, DaggerfallUnity.Settings.TerrainDistance);
            shadowResolutionMode = AddSlider("shadowResolutionMode",
                DaggerfallUnity.Settings.ShadowResolutionMode, TextManager.Instance.GetLocalizedTextList("shadowResolutionModes", TextCollections.TextSettings));
            dungeonLightShadows = AddCheckbox("dungeonLightShadows", DaggerfallUnity.Settings.DungeonLightShadows);
            interiorLightShadows = AddCheckbox("interiorLightShadows", DaggerfallUnity.Settings.InteriorLightShadows);
            exteriorLightShadows = AddCheckbox("exteriorLightShadows", DaggerfallUnity.Settings.ExteriorLightShadows);
            ambientLitInteriors = AddCheckbox("ambientLitInteriors", DaggerfallUnity.Settings.AmbientLitInteriors);
            enableObjectCulling = AddCheckbox("enableObjectCulling", DaggerfallUnity.Settings.EnableObjectCulling);
            string textureArrayLabel = TextManager.Instance.GetLocalizedText("textureArrayLabel", TextCollections.TextSettings);
            if (!SystemInfo.supports2DArrayTextures)
                textureArrayLabel += TextManager.Instance.GetLocalizedText("unsupported", TextCollections.TextSettings);
            else
                textureArrayLabel += DaggerfallUnity.Settings.EnableTextureArrays ? TextManager.Instance.GetLocalizedText("enabled", TextCollections.TextSettings) : TextManager.Instance.GetLocalizedText("disabled", TextCollections.TextSettings);
            AddInfo(textureArrayLabel, TextManager.Instance.GetLocalizedText("textureArrayInfo", TextCollections.TextSettings));
        }

        void Audio()
        {
            BeginPage(groupSettings, "audio", "unitedAudioVideo", "helm");

            string soundFont = !string.IsNullOrEmpty(DaggerfallUnity.Settings.SoundFont) ? DaggerfallUnity.Settings.SoundFont : "default";
            AddInfo(GetText("soundFont"), GetInfo("soundFont"), () => soundFont);
            alternateMusic = AddCheckbox("alternateMusic", DaggerfallUnity.Settings.AlternateMusic);
            soundVolume = AddSlider("soundVolume", 0, 100, DaggerfallUnity.Settings.SoundVolume * 100, 10);
            soundVolume.DisplayUnits = 100;
            soundVolume.OnScroll += SoundVolume_OnScroll;
            musicVolume = AddSlider("musicVolume", 0, 100, DaggerfallUnity.Settings.MusicVolume * 100, 10);
            musicVolume.DisplayUnits = 100;
            musicVolume.OnScroll += MusicVolume_OnScroll;
        }

        void Accessibility()
        {
            BeginPage(groupSettings, "accessibility", "unitedGameplaySettings", "horn");

            AddSectionTitle("automap");
            automapTempleColor = AddColorPicker("automapTempleColor", DaggerfallUnity.Settings.AutomapTempleColor);
            automapShopColor = AddColorPicker("automapShopColor", DaggerfallUnity.Settings.AutomapShopColor);
            automapTavernColor = AddColorPicker("automapTavernColor", DaggerfallUnity.Settings.AutomapTavernColor);
            automapHouseColor = AddColorPicker("automapHouseColor", DaggerfallUnity.Settings.AutomapHouseColor);
            AddLink(GetText("unitedAutomapReset"), null, "reset", AutomapReset);

            AddSectionTitle("dungeonmicromap");
            dungeonMicMapQoL = AddCheckbox("dungeonMicMapQoL", DaggerfallUnity.Settings.DungeonMicMapQoL);
            dunMicMapInnerColor = AddColorPicker("dunMicMapInnerColor", DaggerfallUnity.Settings.DunMicMapInnerColor);
            dunMicMapBorderColor = AddColorPicker("dunMicMapBorderColor", DaggerfallUnity.Settings.DunMicMapBorderColor);
            AddLink(GetText("unitedMicMapReset"), null, "reset", MicMapQoLReset);
        }

        void Controls()
        {
            BeginPage(groupSettings, "controls", "unitedControlsHotkeys", "key");

            AddSectionTitle("unitedMouse");
            mouseSensitivity = AddSlider("mouseSensitivity", 0.1f, 16.0f, DaggerfallUnity.Settings.MouseLookSensitivity);
            mouseSmoothing = AddChoice("mouseSmoothing", menuTable, SettingsManager.GetMouseLookSmoothingStrength(DaggerfallUnity.Settings.MouseLookSmoothingFactor),
                TextManager.Instance.GetLocalizedTextList("mouseLookSmoothingStrengths", TextCollections.TextSettings));
            invertMouseVertical = AddCheckbox("invertMouseVertical", DaggerfallUnity.Settings.InvertMouseVertical, menuTable);

            AddSectionTitle("unitedMovementWeapons");
            movementAcceleration = AddCheckbox("movementAcceleration", DaggerfallUnity.Settings.MovementAcceleration);
            toggleSneak = AddCheckbox("toggleSneak", DaggerfallUnity.Settings.ToggleSneak);
            weaponSwingMode = AddChoice("weaponSwingMode", menuTable, DaggerfallUnity.Settings.WeaponSwingMode,
                TextManager.Instance.GetLocalizedTextList("weaponSwingModes", TextCollections.TextSettings));
            weaponAttackThreshold = AddTextbox("weaponAttackThreshold", DaggerfallUnity.Settings.WeaponAttackThreshold.ToString());
            bowDrawback = AddCheckbox("bowDrawback", DaggerfallUnity.Settings.BowDrawback);

            AddSectionTitle("unitedKeysController");
            enableController = AddCheckbox("enableController", DaggerfallUnity.Settings.EnableController, menuTable);
            enableController.OnToggleState += EnableController_OnToggleState;
            AddLink(GetText("unitedKeyBindings"), GetInfo("unitedKeyBindings"), "unitedOpen",
                () => uiManager.PushWindow(new DaggerfallControlsWindow(uiManager, this)));
            // Reason: the hotkey bar is a built-in add-on, so its options live there; this line only leads to them
            AddLink(GetText("addonHotkeyBar"), GetInfo("addonHotkeyBar"), "unitedConfigure",
                () => shell.Show(PageOf(groupAddons, hotkeyBarPageIndex)));
        }

        void Launcher()
        {
            BeginPage(groupSettings, "unitedLauncherOptions", "unitedLauncherOptions", "torch");

            alwayShowOptions = AddCheckbox("alwayShowOptions", DaggerfallUnity.Settings.ShowOptionsAtStart, menuTable);
            AddInfo(GetText("unitedGameVersion"), null, () => string.Format("Daggerfall Unity {0}", VersionInfo.DaggerfallUnityVersion));

            if (!DaggerfallUnity.Settings.HideLoginName)
            {
                AddLink(GetText("settingsFolder", menuTable), DaggerfallUnity.Settings.PersistentDataPath, "unitedOpen",
                    () => OpenFolder(DaggerfallUnity.Settings.PersistentDataPath));
            }

            // Reason: a distribution brings its own game files; stepping back to the folder choice would only break it
            if (string.IsNullOrEmpty(DaggerfallUnity.Settings.DistributionSuffix))
            {
                AddLink(GetText("unitedRestartSetup"), GetText("restartInfo", menuTable), "unitedRestart", () =>
                {
                    DaggerfallUnity.Settings.MyDaggerfallPath = string.Empty;
                    UnityEngine.Object.Destroy(gameObject);
                    SceneManager.LoadScene(Utility.SceneControl.StartupSceneIndex);
                });
            }
        }

        void BuildModsPage()
        {
            modsPage = BeginPage(groupMods, "unitedInstalledMods", "unitedModManager", "sword");

            if (ModManager.Instance == null)
            {
                AddNote(GetText("unitedModsOff"));
            }
            else
            {
                AddInfo(GetText("unitedModsFound"), null, () => ModManager.Instance.GetAllMods().Count(x => !x.IsBuiltIn).ToString());
                AddLink(GetText("unitedModsManage"), GetInfo("unitedModsManage"), "unitedOpen",
                    () => uiManager.PushWindow(new ModLoaderInterfaceWindow(uiManager)));
                AddLink(GetText("unitedModsFolder"), ModManager.Instance.ModDirectory, "unitedOpen",
                    () => OpenFolder(ModManager.Instance.ModDirectory));
                AddLink(GetText("unitedModsRescan"), GetInfo("unitedModsRescan"), "unitedRefresh", () =>
                {
                    ModManager.Instance.Refresh();
                    shell.Note(GetText("unitedModsRescanned"));
                });
                AddNote(GetText("unitedModsHint"));
            }

            // Second entry of the list: leads to the built-in add-ons
            UnitedPage link = BeginPage(groupMods, "unitedBuiltInAddons", "unitedBuiltInAddons", "shield");
            link.Jump = () => shell.Show(firstAddonPage);
        }
    }
}
