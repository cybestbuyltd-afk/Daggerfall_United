// Project:         Daggerfall Unity
// Copyright:       Copyright (C) 2009-2023 Daggerfall Workshop
// Web Site:        http://www.dfworkshop.net
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
// Source Code:     https://github.com/Interkarma/daggerfall-unity
// Original Author: TheLacus
// Contributors:    Daggerfall United (new layout: page list on the left, one line per option)
// 
// Notes:           Split over partial files: this one holds the window and the controls behind the options,
//                  .Pages the settings pages, .Rows the line helpers, .Save reading the controls back,
//                  .Additionals and the add-on files the pages of the built-in add-ons.
//

using System;
using UnityEngine;
using DaggerfallWorkshop.Game.UserInterface;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// Settings window of Daggerfall United: game settings, built-in add-ons and the mod manager entry,
    /// each a list of pages on the left with the open page's options on the right.
    /// </summary>
    public partial class AdvancedSettingsWindow : DaggerfallPopupWindow
    {
        #region Constructors

        public AdvancedSettingsWindow(IUserInterfaceManager uiManager)
            : this(uiManager, null)
        {
        }

        /// <param name="startPage">Page to open first: one of the Page* names of this class; null opens Gameplay.</param>
        public AdvancedSettingsWindow(IUserInterfaceManager uiManager, string startPage)
            : base(uiManager, null, UnitedTheme.Width, UnitedTheme.Height)
        {
            this.startPage = startPage;
        }

        #endregion

        #region Fields

        public const string PageGameplay = "gamePlay";
        public const string PageVideo = "video";
        public const string PageControls = "controls";
        public const string PageAddons = "addons";
        public const string PageMods = "mods";

        // Names of the page lists
        const string groupSettings = "settings";
        const string groupAddons = "addons";
        const string groupMods = "mods";

        enum InteractionModeIconModes { none, minimal, large, classic, colour, monochrome, classicXhair, colourXhair };
        enum IconsPositioningSchemes { classic, medium, small, smalldeckleft, smalldeckright, smallvertleft, smallvertright, smallhorzbottom };

        const string textTable = "GameSettings";
        const string menuTable = "MainMenu";

        readonly Resolution[] resolutions = DaggerfallUI.GetDistinctResolutions();
        readonly string startPage;

        UnitedShell shell;
        // Page being filled by the Add* helpers
        UnitedPage page;
        UnitedPage firstAddonPage;
        UnitedPage modsPage;

        bool applyScreenChanges = false;
        float nextVolumeSound;

        protected GameObject gameObject;

        #endregion

        #region Settings Controls

        // GamePlay
        Checkbox startInDungeon;
        Checkbox smallerDungeons;
        HorizontalSlider randomDungeonTextures;
        HorizontalSlider cameraRecoilStrength;
        HorizontalSlider mouseSensitivity;
        TextBox weaponAttackThreshold;
        HorizontalSlider soundVolume;
        HorizontalSlider musicVolume;
        DaggerfallAudioSource dfAudioSource;
        Checkbox movementAcceleration;
        Checkbox spellLighting;
        Checkbox spellShadows;
        Checkbox bowDrawback;
        Checkbox toggleSneak;
        Checkbox alternateMusic;

        // Interface
        Checkbox toolTips;
        HorizontalSlider toolTipDelayInSeconds;
        Button toolTipTextColor;
        Button toolTipBackgroundColor;
        Checkbox crosshair;
        Checkbox vitalsIndicators;
        Checkbox arrowCounter;
        HorizontalSlider interactionModeIcon;
        Checkbox showQuestJournalClocksAsCountdown;
        Checkbox inventoryInfoPanel;
        Checkbox enhancedItemLists;  
        Checkbox enableModernConversationStyleInTalkWindow;
        HorizontalSlider iconsPositioningScheme;
        HorizontalSlider helmAndShieldMaterialDisplay;
        Checkbox geographicBackgrounds;
        Checkbox dungeonExitWagonPrompt;
        Checkbox travelMapLocationsOutline;

        // Enhancements
        Checkbox modSystem;
        Checkbox assetInjection;
        Checkbox compressModdedTextures;
        Checkbox gameConsole;
        Checkbox nearDeathWarning;
        Checkbox alternateRandomEnemySelection;
        Checkbox advancedClimbing;
        Checkbox combatVoices;
        Checkbox enemyInfighting;
        Checkbox enhancedCombatAI;
        Checkbox allowMagicRepairs;
        Checkbox instantRepairs;
        Checkbox playerTorchFromItems;
        Checkbox guildQuestListBox;
        Checkbox bowLeftHandWithSwitching;
        HorizontalSlider loiterLimitInHours;
        HorizontalSlider dungeonAmbientLightScale;
        HorizontalSlider nightAmbientLightScale;
        HorizontalSlider playerTorchLightScale;
        HorizontalSlider meleeAttackDetection;
        Checkbox meleeAttackFriendlyProtection;

        // Video
        HorizontalSlider resolution;
        Checkbox fullscreen;
        Checkbox runInBackground;
        HorizontalSlider qualityLevel;
        HorizontalSlider upscaler;
        HorizontalSlider mainFilterMode;
        HorizontalSlider guiFilterMode;
        HorizontalSlider videoFilterMode;
        HorizontalSlider fovSlider;
        HorizontalSlider terrainDistance;
        HorizontalSlider shadowResolutionMode;
        Checkbox dungeonLightShadows;
        Checkbox interiorLightShadows;
        Checkbox exteriorLightShadows;
        Checkbox ambientLitInteriors;
        Checkbox enableObjectCulling;

        // Accessibility
        Button automapTempleColor;
        Button automapShopColor;
        Button automapTavernColor;
        Button automapHouseColor;
        Checkbox dungeonMicMapQoL;
        Button dunMicMapInnerColor;
        Button dunMicMapBorderColor;

        // Options that used to sit on the start screen itself
        Checkbox alwayShowOptions;
        Checkbox vsync;
        Checkbox swapHealthAndFatigue;
        Checkbox invertMouseVertical;
        HorizontalSlider mouseSmoothing;
        Checkbox leftHandWeapons;
        Checkbox playerNudity;
        HorizontalSlider weaponSwingMode;
        Checkbox sdfFontRendering;
        Checkbox enableController;

        #endregion

        #region Override Methods

        protected override void Setup()
        {
            AllowCancel = false;
            allowFreeScaling = false;
            UnitedTheme.ApplyBackdrop(ParentPanel);

            gameObject = new GameObject();
            gameObject.name = "DaggerfallAdvancedSettingsWindow";
            gameObject.AddComponent<AudioSource>();
            dfAudioSource = gameObject.AddComponent<DaggerfallAudioSource>();

            shell = new UnitedShell(NativePanel, GetText("unitedBack"), GetText("unitedSave"));
            shell.AddGroup(groupSettings, GetText("unitedSettings"));
            shell.AddGroup(groupAddons, GetText("unitedAddonList"));
            shell.AddGroup(groupMods, GetText("unitedModManagement"));
            shell.BackButton.OnMouseClick += CloseButton_OnMouseClick;
            shell.BackButton.Hotkey = DaggerfallShortcut.GetBinding(DaggerfallShortcut.Buttons.GameSetupClose);
            shell.SaveButton.OnMouseClick += SaveButton_OnMouseClick;

            BuildSettingsPages();
            Additionals();
            BuildModsPage();

            ShowPage(startPage);
        }

        public override void Update()
        {
            base.Update();
            // Reason: the screen can change size while the window is open (resolution, fullscreen)
            UnitedTheme.ApplyBackdrop(ParentPanel);
            SaveAdditionalsWhenChanged();
            shell.Update();

            // Reason: these two change at once and can also be changed elsewhere, so the lines follow the setting
            sdfFontRendering.IsChecked = DaggerfallUnity.Settings.SDFFontRendering;
            enableController.IsChecked = DaggerfallUnity.Settings.EnableController;
            InputManager.Instance.EnableController = DaggerfallUnity.Settings.EnableController;

            if (DaggerfallUI.Instance.HotkeySequenceProcessed == HotkeySequence.HotkeySequenceProcessStatus.NotFound)
            {
                if (Input.GetKeyDown(KeyCode.Tab))
                    shell.ShowNext();
                else if (Input.GetKeyDown(KeyCode.Escape))
                    CloseButton_OnMouseClick(null, Vector2.zero);
            }
        }

        #endregion

        #region Pages

        /// <summary>Opens a page by name (one of the Page* names); unknown or null opens Gameplay.</summary>
        public void ShowPage(string name)
        {
            if (name == PageAddons)
                shell.Show(firstAddonPage);
            else if (name == PageMods)
                shell.Show(modsPage);
            else
                shell.Show(FindSettingsPage(name) ?? shell.Pages[0]);
        }

        UnitedPage FindSettingsPage(string name)
        {
            if (string.IsNullOrEmpty(name))
                return null;
            string title = GetText(name);
            foreach (UnitedPage candidate in shell.Pages)
                if (candidate.Group == groupSettings && candidate.Title == title)
                    return candidate;
            return null;
        }

        // The n-th page of a list, or null
        UnitedPage PageOf(string group, int index)
        {
            foreach (UnitedPage candidate in shell.Pages)
                if (candidate.Group == group && candidate.Jump == null && index-- == 0)
                    return candidate;
            return null;
        }

        int CountOf(string group)
        {
            int count = 0;
            foreach (UnitedPage candidate in shell.Pages)
                if (candidate.Group == group && candidate.Jump == null)
                    count++;
            return count;
        }

        /// <summary>Number of settings pages ("-uishot" test runs).</summary>
        public int SettingsPageCount { get { return CountOf(groupSettings); } }

        /// <summary>Opens one of the settings pages ("-uishot" test runs).</summary>
        public void ShowSettingsPage(int index)
        {
            shell.Show(PageOf(groupSettings, index));
        }

        /// <summary>Scrolls the open page by a number of lines ("-uishot" test runs).</summary>
        public void ScrollPage(int rows)
        {
            shell.ScrollBy(rows);
        }

        /// <summary>Opens the mod manager page ("-uishot" test runs).</summary>
        public void ShowModsPage()
        {
            shell.Show(modsPage);
        }

        #endregion

        #region Event Handlers

        /// <summary>
        /// Save settings and close the window.
        /// </summary>
        private void CloseButton_OnMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            // Reason: Configure opens the VR list in this same window; Back returns to Virtual Reality instead of leaving
            if (shell.Current != null && shell.Current.Group == groupVr && vrListPage != null)
            {
                shell.Show(vrListPage);
                return;
            }
            SaveSettings();
            UnityEngine.Object.Destroy(gameObject);
            DaggerfallUI.UIManager.PopWindow();
        }

        /// <summary>Saves now and stays in the window.</summary>
        private void SaveButton_OnMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            SaveSettings();
            shell.Note(GetText("unitedSaved"));
        }

        private void QualityLevel_OnScroll()
        {
            applyScreenChanges = true;
        }

        private void Fullscreen_OnToggleState()
        {
            applyScreenChanges = true;
        }

        private void Resolution_OnScroll()
        {
            applyScreenChanges = true;
        }

         private void MusicVolume_OnScroll()
        {
            DaggerfallUnity.Settings.MusicVolume = musicVolume.GetValue() / 100f;
        }

        private void SoundVolume_OnScroll()
        {
            DaggerfallUnity.Settings.SoundVolume = soundVolume.GetValue() / 100f;
            if (!dfAudioSource)
                return;
                dfAudioSource.AudioSource.volume = 1.0f * DaggerfallUnity.Settings.SoundVolume;
            // Reason: a sample at the new volume, but not one per step while the number is held down
            if (Time.realtimeSinceStartup >= nextVolumeSound)
            {
                nextVolumeSound = Time.realtimeSinceStartup + 0.5f;
                dfAudioSource.PlayOneShot(SoundClips.DungeonDoorOpen, 0f, 1f);
            }
        }

        private void SDFFontRendering_OnToggleState()
        {
            // Immediately switch font rendering
            DaggerfallUnity.Settings.SDFFontRendering = sdfFontRendering.IsChecked;
        }

        private void EnableController_OnToggleState()
        {
            // Immediately toggle controller
            DaggerfallUnity.Settings.EnableController = enableController.IsChecked;
        }

        private void AutomapReset()
        {
            automapTempleColor.BackgroundColor = DaggerfallUI.DaggerfallDefaultTempleAutomapColor;
            automapShopColor.BackgroundColor = DaggerfallUI.DaggerfallDefaultShopAutomapColor;
            automapTavernColor.BackgroundColor = DaggerfallUI.DaggerfallDefaultTavernAutomapColor;
            automapHouseColor.BackgroundColor = DaggerfallUI.DaggerfallDefaultHouseAutomapColor;
        }

        private void MicMapQoLReset()
        {
            dunMicMapInnerColor.BackgroundColor = DaggerfallUI.DaggerfallDefaultMicMapInnerQoLColor;
            dunMicMapBorderColor.BackgroundColor = DaggerfallUI.DaggerfallDefaultMicMapBorderQoLColor;
        }

        #endregion
    }
}
