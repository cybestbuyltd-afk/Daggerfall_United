// Reason: the built-in add-ons (list "ADD-ON LIST") — one page per add-on folded into the game: on/off and its
// own options. Every built-in addition is reached from here and nowhere else.
using UnityEngine;
using DaggerfallWorkshop.Game.StatRollHelper;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.VR;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    public partial class AdvancedSettingsWindow
    {
        // Per-addon enable (defaults on via settings.ini / defaults.ini)
        Checkbox addonCustomClassLibraryEnabled;
        Checkbox addonStatRollHelperEnabled;
        Checkbox addonVrEnabled;
        Checkbox addonVrShowBody;
        Checkbox addonVrWeaponCollision;
        Checkbox addonVrBodyCollision;

        // Stat Roll Helper options
        HorizontalSlider addonStatRollTargetBelowMax;
        HorizontalSlider addonVrRenderScale;

        // Place of the Hotkey Bar page in the add-on list (the Controls page leads to it)
        const int hotkeyBarPageIndex = 7;

        void Additionals()
        {
            // Reason: the order is the order of the list on screen; hotkeyBarPageIndex counts on it
            firstAddonPage = BuildCustomClassLibraryPage();
            BuildStatRollHelperPage();
            BuildVirtualRealityPage();
            BuildDreamPage();
            BuildNpcMindsPage();
            BuildNpcVoicesPage();
            BuildLiveSkyPage();
            BuildHotkeyBarPage();
            BuildEnemyExpansionPage();
            BuildExpandedTexturesPage();
            BuildRealGrassPage();
            BuildModelsPage();
            BuildWindowsPage();
            BuildLowPolyTreesPage();
            BuildHdTreesPage();
            BuildTavernsPage();
            BuildSkillProgressPage();
            BuildWorldPage();
            BuildErodedTerrainPage();
            BuildWildernessPage();
            BuildVisualOverhaulPage();
            BuildBlockFixesPage();
            BuildFixedDungeonExteriorsPage();
            BuildShieldWidgetPage();
            BuildDungeonVarietyPage();
            BuildEnhancedSnowPage();
            BuildDecoratorPage();
            BuildHarvestableCropsPage();
            BuildDetHarvestableCropsPage();
            BuildLivingWorldPage();
            BuildPeoplePage();
            BuildNewClassicPage();
            WatchAdditionals();
        }

        /// <summary>Starts an add-on's page: entry in the list, and the "Enable ..." line every add-on has.</summary>
        Checkbox BeginAddonPage(string titleKey, string icon, bool enabled, string enableKey = "addonEnable")
        {
            BeginPage(groupAddons, titleKey, "unitedBuiltInAddons", icon);
            return AddCheckbox(string.Format(GetText(enableKey), GetText(titleKey)), GetText("addonEnabledInfo"), enabled);
        }

        // Time at which a change on these pages is written to disk; negative when nothing waits
        float addonSaveAt = -1;

        /// <summary>
        /// Makes every box and number of the add-on pages save itself shortly after it is changed.
        /// Reason: these pages say "restart after toggling", and a player who then quits straight away (without
        /// leaving the window) would lose the change. A held-down number reports every step, hence the short wait.
        /// </summary>
        void WatchAdditionals()
        {
            Checkbox[] boxes =
            {
                addonCustomClassLibraryEnabled, addonStatRollHelperEnabled, addonDreamEnabled, addonVrEnabled,
                addonVrShowBody, addonVrWeaponCollision, addonVrBodyCollision, addonNpcMindsEnabled, addonClassicTalk, addonNpcVoicesEnabled,
                addonLiveSkyEnabled, addonLiveSkyLand,
                addonHotkeyBarEnabled, addonHotkeyShow, addonHotkeyPictures,
                addonEnemiesEnabled, addonEnemiesDreamArt, addonTexturesEnabled, addonTexturesDreamArt,
                addonGrassEnabled, addonModelsEnabled, addonModelBuildings, addonWindowsEnabled, addonTreesEnabled, addonHdTreesEnabled, addonTavernsEnabled, addonSkillProgressEnabled,
                addonWorldEnabled, addonWorldBiomes, addonWorldTerrain, addonErodedEnabled, addonWildernessEnabled, addonVisualEnabled, addonBlockFixesEnabled, addonExteriorsEnabled, addonShieldEnabled, addonVarietyEnabled, addonSnowEnabled, addonDecoratorEnabled, addonCropsEnabled, addonDetCropsEnabled, addonLivingWorldEnabled, addonPeopleEnabled, addonPeopleRounded,
                addonNewClassicEnabled, addonNewClassicHud, addonNewClassicWindows
            };
            foreach (Checkbox box in boxes)
            {
                if (box != null)
                    box.OnToggleState += MarkAdditionalsChanged;
            }
            HorizontalSlider[] sliders = { addonStatRollTargetBelowMax, addonVrRenderScale, addonHotkeySize, addonHotkeySlots, addonHotkeyRows, addonDreamStyle };
            foreach (HorizontalSlider slider in sliders)
            {
                if (slider != null)
                    slider.OnScroll += MarkAdditionalsChanged;
            }
        }

        void MarkAdditionalsChanged()
        {
            addonSaveAt = Time.realtimeSinceStartup + 0.4f;
        }

        /// <summary>Called every frame by the window; writes a waiting change of the add-on pages to disk.</summary>
        void SaveAdditionalsWhenChanged()
        {
            if (addonSaveAt < 0 || Time.realtimeSinceStartup < addonSaveAt)
                return;
            addonSaveAt = -1;
            SaveAdditionalsSettings();
            DaggerfallUnity.Settings.SaveSettings();
        }

        UnitedPage BuildCustomClassLibraryPage()
        {
            addonCustomClassLibraryEnabled = BeginAddonPage("addonCustomClassLibrary", "sword", DaggerfallUnity.Settings.CustomClassLibrary);
            AddNote(GetText("addonCustomClassLibraryBlurb"));
            return page;
        }

        void BuildStatRollHelperPage()
        {
            addonStatRollHelperEnabled = BeginAddonPage("addonStatRollHelper", "shield", DaggerfallUnity.Settings.StatRollHelper);
            int maxBelow = StatRollMath.MaxExtra - StatRollMath.MinPool;
            int below = Mathf.Clamp(StatRollStore.Settings.TargetBelowMax, 0, maxBelow);
            addonStatRollTargetBelowMax = AddSlider("statRollTargetBelowMax", 0, maxBelow, below);
            AddNote(GetText("addonStatRollHelperBlurb"));
        }

        void BuildVirtualRealityPage()
        {
            VRConfig vr = VRSession.Config;
            // Reason: the box is the saved choice; a shortcut's -vrmode decides only the run it starts
            addonVrEnabled = BeginAddonPage("addonVirtualReality", "scroll", vr.EnabledChoice, "vrEnableNextLaunch");
            string session = GetText(vr.EnabledForcedByLaunch ? (vr.Enabled ? "vrForcedOn" : "vrForcedOff") : (vr.Enabled ? "vrSessionOn" : "vrSessionOff"));
            AddInfo(GetText("vrSession"), GetText("vrForcedInfo"), () => session);
            addonVrShowBody = AddCheckbox("vrShowBody", vr.ShowBody);
            addonVrWeaponCollision = AddCheckbox("vrWeaponCollision", vr.WeaponCollision);
            addonVrBodyCollision = AddCheckbox("vrBodyCollision", vr.BodyCollision);
            int scale = Mathf.RoundToInt(Mathf.Clamp(vr.RenderScale, 0.5f, 2f) * 100f);
            addonVrRenderScale = AddSlider("vrRenderScale", 50, 200, scale, 5);
            UnitedPage addon = page;
            vrListPage = addon;
            BuildVrPages();
            page = addon;
            LinkVrSummary();
            AddLink(GetText("vrAllSettings"), GetText("vrAllSettingsInfo"), "unitedConfigure", () => shell.Show(vrFirstPage));
            AddNote(GetText("addonVirtualRealityBlurb"));
        }

        void SaveAdditionalsSettings()
        {
            if (addonCustomClassLibraryEnabled != null)
                DaggerfallUnity.Settings.CustomClassLibrary = addonCustomClassLibraryEnabled.IsChecked;

            if (addonStatRollHelperEnabled != null)
                DaggerfallUnity.Settings.StatRollHelper = addonStatRollHelperEnabled.IsChecked;

            SavePackSettings();

            if (addonStatRollTargetBelowMax != null)
            {
                StatRollStore.Settings.TargetBelowMax = addonStatRollTargetBelowMax.Value;
                StatRollStore.SaveSettings();
            }

            // Reason: before the VR block, whose Save() also writes the sky's distant-land choice
            SaveLiveSkySettings();
            SaveHotkeyBarSettings();
            SavePeopleSettings();
            SaveNewClassicSettings();

            if (addonVrEnabled != null)
            {
                VRConfig vr = VRSession.Config;
                vr.EnabledChoice = addonVrEnabled.IsChecked;
                vr.ShowBody = addonVrShowBody.IsChecked;
                vr.WeaponCollision = addonVrWeaponCollision.IsChecked;
                vr.BodyCollision = addonVrBodyCollision.IsChecked;
                vr.RenderScale = addonVrRenderScale.Value / 100f;
                vr.Save();
            }

            SaveNpcAddonSettings();
        }
    }
}
