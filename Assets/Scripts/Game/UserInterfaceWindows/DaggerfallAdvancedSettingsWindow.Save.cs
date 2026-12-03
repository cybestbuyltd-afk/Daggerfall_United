// Reason: reading the controls back into the settings, kept apart so the window file stays a screenful of
// structure. The controls are the same ones as before the redesign; only how they are shown changed.
using UnityEngine;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.Utility;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    public partial class AdvancedSettingsWindow
    {
        private void SaveSettings()
        {
            /* GamePlay */

            DaggerfallUnity.Settings.StartInDungeon = startInDungeon.IsChecked;
            DaggerfallUnity.Settings.SmallerDungeons = smallerDungeons.IsChecked;
            DaggerfallUnity.Settings.RandomDungeonTextures = randomDungeonTextures.ScrollIndex;

            DaggerfallUnity.Settings.MouseLookSensitivity = mouseSensitivity.GetValue();
            //DaggerfallUnity.Settings.WeaponSensitivity = weaponSensitivity.GetValue();
            DaggerfallUnity.Settings.MovementAcceleration = movementAcceleration.IsChecked;
            float weaponAttackThresholdValue;
            if (float.TryParse(weaponAttackThreshold.Text, out weaponAttackThresholdValue))
                DaggerfallUnity.Settings.WeaponAttackThreshold = Mathf.Clamp(weaponAttackThresholdValue, 0.001f, 1.0f);
            DaggerfallUnity.Settings.BowDrawback = bowDrawback.IsChecked;
            DaggerfallUnity.Settings.ToggleSneak = toggleSneak.IsChecked;

            DaggerfallUnity.Settings.AlternateMusic = alternateMusic.IsChecked;
            DaggerfallUnity.Settings.SoundVolume = soundVolume.GetValue() / 100f;
            DaggerfallUnity.Settings.MusicVolume = musicVolume.GetValue() / 100f;

            DaggerfallUnity.Settings.EnableSpellLighting = spellLighting.IsChecked;
            DaggerfallUnity.Settings.EnableSpellShadows = spellShadows.IsChecked;

            DaggerfallUnity.Settings.MeleeAttackDetection = meleeAttackDetection.ScrollIndex;
            DaggerfallUnity.Settings.MeleeAttackFriendlyProtection = meleeAttackFriendlyProtection.IsChecked;

            /* GUI */

            DaggerfallUnity.Settings.EnableToolTips = toolTips.IsChecked;
            DaggerfallUnity.Settings.ToolTipDelayInSeconds = toolTipDelayInSeconds.GetValue();
            DaggerfallUnity.Settings.ToolTipTextColor = toolTipTextColor.BackgroundColor;
            DaggerfallUnity.Settings.ToolTipBackgroundColor = toolTipBackgroundColor.BackgroundColor;

            DaggerfallUnity.Settings.Crosshair = crosshair.IsChecked;
            DaggerfallUnity.Settings.InteractionModeIcon = ((InteractionModeIconModes)interactionModeIcon.Value).ToString();
            DaggerfallUnity.Settings.EnableVitalsIndicators = vitalsIndicators.IsChecked;
            DaggerfallUnity.Settings.EnableArrowCounter = arrowCounter.IsChecked;

            DaggerfallUnity.Settings.ShowQuestJournalClocksAsCountdown = showQuestJournalClocksAsCountdown.IsChecked;
            DaggerfallUnity.Settings.EnableInventoryInfoPanel = inventoryInfoPanel.IsChecked;
            DaggerfallUnity.Settings.EnableEnhancedItemLists = enhancedItemLists.IsChecked;
            DaggerfallUnity.Settings.EnableModernConversationStyleInTalkWindow = enableModernConversationStyleInTalkWindow.IsChecked;
            DaggerfallUnity.Settings.IconsPositioningScheme = ((IconsPositioningSchemes)iconsPositioningScheme.Value).ToString();
            DaggerfallUnity.Settings.HelmAndShieldMaterialDisplay = helmAndShieldMaterialDisplay.ScrollIndex;
            DaggerfallUnity.Settings.EnableGeographicBackgrounds = geographicBackgrounds.IsChecked;
            DaggerfallUnity.Settings.DungeonExitWagonPrompt = dungeonExitWagonPrompt.IsChecked;
            DaggerfallUnity.Settings.LoiterLimitInHours = loiterLimitInHours.Value;

            /* Enhancements */

            DaggerfallUnity.Settings.LypyL_GameConsole = gameConsole.IsChecked;
            DaggerfallUnity.Settings.LypyL_ModSystem = modSystem.IsChecked;
            DaggerfallUnity.Settings.AssetInjection = assetInjection.IsChecked;
            DaggerfallUnity.Settings.CompressModdedTextures = compressModdedTextures.IsChecked;

            DaggerfallUnity.Settings.NearDeathWarning = nearDeathWarning.IsChecked;
            DaggerfallUnity.Settings.AlternateRandomEnemySelection = alternateRandomEnemySelection.IsChecked;
            DaggerfallUnity.Settings.CameraRecoilStrength = cameraRecoilStrength.ScrollIndex;
            DaggerfallUnity.Settings.AdvancedClimbing = advancedClimbing.IsChecked;
            DaggerfallUnity.Settings.CombatVoices = combatVoices.IsChecked;
            DaggerfallUnity.Settings.EnemyInfighting = enemyInfighting.IsChecked;
            DaggerfallUnity.Settings.EnhancedCombatAI = enhancedCombatAI.IsChecked;
            DaggerfallUnity.Settings.AllowMagicRepairs = allowMagicRepairs.IsChecked;
            DaggerfallUnity.Settings.InstantRepairs = instantRepairs.IsChecked;
            DaggerfallUnity.Settings.GuildQuestListBox = guildQuestListBox.IsChecked;
            DaggerfallUnity.Settings.BowLeftHandWithSwitching = bowLeftHandWithSwitching.IsChecked;
            DaggerfallUnity.Settings.TravelMapLocationsOutline = travelMapLocationsOutline.IsChecked;
            SaveAdditionalsSettings();

            DaggerfallUnity.Settings.DungeonAmbientLightScale = dungeonAmbientLightScale.GetValue();
            DaggerfallUnity.Settings.NightAmbientLightScale = nightAmbientLightScale.GetValue();
            DaggerfallUnity.Settings.PlayerTorchLightScale = playerTorchLightScale.GetValue();
            DaggerfallUnity.Settings.PlayerTorchFromItems = playerTorchFromItems.IsChecked;

            /* Video */

            if (applyScreenChanges)
            {
                Resolution selectedResolution = resolutions[resolution.ScrollIndex];
                DaggerfallUnity.Settings.ResolutionWidth = selectedResolution.width;
                DaggerfallUnity.Settings.ResolutionHeight = selectedResolution.height;
                DaggerfallUnity.Settings.Fullscreen = fullscreen.IsChecked;
                //DaggerfallUnity.Settings.ExclusiveFullscreen = exclusiveFullscreen.IsChecked;

                if (DaggerfallUnity.Settings.ExclusiveFullscreen && DaggerfallUnity.Settings.Fullscreen)
                {
                    Screen.SetResolution(
                        selectedResolution.width,
                        selectedResolution.height,
                        FullScreenMode.ExclusiveFullScreen);
                }
                else
                {
                    Screen.SetResolution(
                        selectedResolution.width,
                        selectedResolution.height,
                        fullscreen.IsChecked);
                }

                DaggerfallUnity.Settings.QualityLevel = qualityLevel.ScrollIndex;
                QualitySettings.SetQualityLevel(qualityLevel.ScrollIndex);
            }
            Application.runInBackground = DaggerfallUnity.Settings.RunInBackground = runInBackground.IsChecked;
            DaggerfallUnity.Settings.Upscaler = upscaler.ScrollIndex;
            GraphicsUpscale.Apply();
            DaggerfallUnity.Settings.MainFilterMode = mainFilterMode.ScrollIndex;
            DaggerfallUnity.Settings.GUIFilterMode = guiFilterMode.ScrollIndex;
            DaggerfallUnity.Settings.VideoFilterMode = videoFilterMode.ScrollIndex;

            DaggerfallUnity.Settings.FieldOfView = fovSlider.Value;
            DaggerfallUnity.Settings.TerrainDistance = terrainDistance.Value;
            DaggerfallUnity.Settings.ShadowResolutionMode = shadowResolutionMode.ScrollIndex;
            DaggerfallUnity.Settings.DungeonLightShadows = dungeonLightShadows.IsChecked;
            DaggerfallUnity.Settings.InteriorLightShadows = interiorLightShadows.IsChecked;
            DaggerfallUnity.Settings.ExteriorLightShadows = exteriorLightShadows.IsChecked;
            DaggerfallUnity.Settings.AmbientLitInteriors = ambientLitInteriors.IsChecked;
            DaggerfallUnity.Settings.EnableObjectCulling = enableObjectCulling.IsChecked;

            /* Accessibility */
            DaggerfallUnity.Settings.AutomapTempleColor = automapTempleColor.BackgroundColor;
            DaggerfallUnity.Settings.AutomapShopColor = automapShopColor.BackgroundColor;
            DaggerfallUnity.Settings.AutomapTavernColor = automapTavernColor.BackgroundColor;
            DaggerfallUnity.Settings.AutomapHouseColor = automapHouseColor.BackgroundColor;
            DaggerfallUnity.Settings.DungeonMicMapQoL = dungeonMicMapQoL.IsChecked;
            DaggerfallUnity.Settings.DunMicMapInnerColor = dunMicMapInnerColor.BackgroundColor;
            DaggerfallUnity.Settings.DunMicMapBorderColor = dunMicMapBorderColor.BackgroundColor;

            /* Options that used to sit on the start screen */
            DaggerfallUnity.Settings.ShowOptionsAtStart = alwayShowOptions.IsChecked;
            DaggerfallUnity.Settings.VSync = vsync.IsChecked;
            DaggerfallUnity.Settings.SwapHealthAndFatigueColors = swapHealthAndFatigue.IsChecked;
            DaggerfallUnity.Settings.InvertMouseVertical = invertMouseVertical.IsChecked;
            DaggerfallUnity.Settings.MouseLookSmoothingFactor = SettingsManager.GetMouseLookSmoothingFactor(mouseSmoothing.ScrollIndex);
            // Reason: the line only knows right or left; another saved value stays unless the line was changed
            if (leftHandWeapons.IsChecked != (DaggerfallUnity.Settings.Handedness == 1))
                DaggerfallUnity.Settings.Handedness = leftHandWeapons.IsChecked ? 1 : 0;
            DaggerfallUnity.Settings.PlayerNudity = playerNudity.IsChecked;
            DaggerfallUnity.Settings.WeaponSwingMode = weaponSwingMode.ScrollIndex;
            DaggerfallUnity.Settings.EnableController = enableController.IsChecked;
            DaggerfallUnity.Settings.SDFFontRendering = sdfFontRendering.IsChecked;

            DaggerfallUnity.Settings.SaveSettings();
        }
    }
}
