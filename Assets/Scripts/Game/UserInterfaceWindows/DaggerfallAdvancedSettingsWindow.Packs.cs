// Reason: add-on pages of the built-in packs (DREAM in its two styles, Enemy Expansion, Expanded Textures):
// on/off, the choices between their variants, and a way to the settings a pack brings along. The packs are
// loaded by the mod manager (BuiltInPacks); these pages only change which ones it is asked for.
using System;
using System.IO;
using UnityEngine;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    public partial class AdvancedSettingsWindow
    {
        Checkbox addonDreamEnabled;
        HorizontalSlider addonDreamStyle;
        Checkbox addonEnemiesEnabled;
        Checkbox addonEnemiesDreamArt;
        Checkbox addonTexturesEnabled;
        Checkbox addonTexturesDreamArt;
        Checkbox addonGrassEnabled;
        Checkbox addonTreesEnabled;
        Checkbox addonHdTreesEnabled;
        Checkbox addonTavernsEnabled;
        Checkbox addonModelsEnabled;
        Checkbox addonModelBuildings;
        Checkbox addonWindowsEnabled;
        Checkbox addonSkillProgressEnabled;
        Checkbox addonWorldEnabled;
        Checkbox addonWorldBiomes;
        Checkbox addonWorldTerrain;

        void BuildDreamPage()
        {
            SettingsManager settings = DaggerfallUnity.Settings;
            addonDreamEnabled = BeginAddonPage("addonDream", "gem", settings.DreamGraphics);
            addonDreamStyle = AddSlider("dreamStyle", settings.DreamStyle, "dreamStyleRemaster", "dreamStyle90s");
            AddPackFiles("packsRemaster", BuiltInPacks.DreamFolder);
            AddPackFiles("packs90s", BuiltInPacks.Dream90sFolder);
            AddLink(GetText("dreamBackgrounds"), GetInfo("dreamBackgrounds"), "unitedConfigure",
                () => OpenPackSettings(BuiltInPacks.DreamStyleFolder));
            AddNote(GetText("addonDreamBlurb"));
        }

        void BuildEnemyExpansionPage()
        {
            SettingsManager settings = DaggerfallUnity.Settings;
            addonEnemiesEnabled = BeginAddonPage("addonEnemies", "skull", settings.EnemyExpansion);
            addonEnemiesDreamArt = AddCheckbox("enemiesDreamArt", settings.EnemyExpansionDreamArt);
            AddPackFiles("packsFiles", BuiltInPacks.EnemiesFolder);
            AddLink(GetText("enemiesSettings"), GetInfo("enemiesSettings"), "unitedConfigure",
                () => OpenPackSettings(BuiltInPacks.EnemiesFolder));
            AddNote(GetText("addonEnemiesBlurb"));
        }

        void BuildExpandedTexturesPage()
        {
            SettingsManager settings = DaggerfallUnity.Settings;
            addonTexturesEnabled = BeginAddonPage("addonTextures", "wall", settings.ExpandedTextures);
            addonTexturesDreamArt = AddCheckbox("texturesDreamArt", settings.ExpandedTexturesDreamArt);
            AddPackFiles("packsFiles", BuiltInPacks.TexturesFolder);
            AddNote(GetText("addonTexturesBlurb"));
        }

        void BuildRealGrassPage()
        {
            addonGrassEnabled = BeginAddonPage("addonGrass", "grass", DaggerfallUnity.Settings.RealGrass);
            AddPackFiles("packsFiles", BuiltInPacks.GrassFolder);
            AddLink(GetText("grassSettings"), GetInfo("grassSettings"), "unitedConfigure",
                () => OpenPackSettings(BuiltInPacks.GrassFolder));
            AddNote(GetText("addonGrassBlurb"));
        }

        void BuildLowPolyTreesPage()
        {
            addonTreesEnabled = BeginAddonPage("addonTrees", "grass", DaggerfallUnity.Settings.LowPolyTrees);
            AddPackFiles("packsFiles", BuiltInPacks.TreesFolder);
            AddNote(GetText("addonTreesBlurb"));
        }

        void BuildHdTreesPage()
        {
            addonHdTreesEnabled = BeginAddonPage("addonHdTrees", "grass", DaggerfallUnity.Settings.Simple3dTreesHD);
            AddPackFiles("packsFiles", BuiltInPacks.HdTreesFolder);
            AddNote(GetText("addonHdTreesBlurb"));
        }

        void BuildModelsPage()
        {
            SettingsManager settings = DaggerfallUnity.Settings;
            addonModelsEnabled = BeginAddonPage("addonModels", "torch", settings.HandpaintedModels);
            addonModelBuildings = AddCheckbox("modelBuildings", settings.HandpaintedBuildings);
            AddPackFiles("packsFiles", BuiltInPacks.ModelsFolder);
            AddNote(GetText("addonModelsBlurb"));
        }

        void BuildWindowsPage()
        {
            addonWindowsEnabled = BeginAddonPage("addonWindows", "shield", DaggerfallUnity.Settings.TransparentWindows);
            AddPackFiles("packsFiles", BuiltInPacks.WindowsFolder);
            AddLink(GetText("windowsSettings"), GetInfo("windowsSettings"), "unitedConfigure",
                () => OpenPackSettings(BuiltInPacks.WindowsFolder));
            AddNote(GetText("addonWindowsBlurb"));
        }

        void BuildTavernsPage()
        {
            addonTavernsEnabled = BeginAddonPage("addonTaverns", "door", DaggerfallUnity.Settings.TavernsRedone);
            AddPackFiles("packsFiles", BuiltInPacks.TavernsFolder);
            AddNote(GetText("addonTavernsBlurb"));
        }

        void BuildWorldPage()
        {
            SettingsManager settings = DaggerfallUnity.Settings;
            addonWorldEnabled = BeginAddonPage("addonWorld", "horn", settings.WorldOfDaggerfall);
            addonWorldBiomes = AddCheckbox("worldBiomes", settings.WorldOfDaggerfallBiomes);
            addonWorldTerrain = AddCheckbox("worldTerrain", settings.WorldOfDaggerfallTerrain);
            AddPackFiles("packsFiles", BuiltInPacks.WorldFolder);
            AddNote(GetText("addonWorldBlurb"));
        }

        void BuildSkillProgressPage()
        {
            addonSkillProgressEnabled = BeginAddonPage("addonSkillProgress", "scroll", DaggerfallUnity.Settings.ViewableSkillProgress);
            AddPackFiles("packsFiles", BuiltInPacks.SkillProgressFolder);
            AddLink(GetText("skillProgressSettings"), GetInfo("skillProgressSettings"), "unitedConfigure",
                () => OpenPackSettings(BuiltInPacks.SkillProgressFolder));
            AddNote(GetText("addonSkillProgressBlurb"));
        }

        /// <summary>A line that tells whether the files of a pack folder are there ("14 found" / "Not installed").</summary>
        void AddPackFiles(string key, string folder)
        {
            // Reason: counted once; the line is drawn every frame and must not read the disk each time
            int count = BuiltInPacks.Count(folder);
            string state = count > 0 ? string.Format(GetText("packsFound"), count) : GetText("packsMissing");
            AddInfo(GetText(key), GetText("packsInfo"), () => state);
        }

        /// <summary>The loaded pack of a folder that has settings of its own; null when there is none.</summary>
        static Mod FindPackWithSettings(string folder)
        {
            if (ModManager.Instance == null)
                return null;
            foreach (Mod mod in ModManager.Instance.Mods)
            {
                if (mod.IsBuiltIn && !mod.IsCore && mod.HasSettings &&
                    string.Equals(Path.GetFileName(mod.DirPath), folder, StringComparison.OrdinalIgnoreCase))
                    return mod;
            }
            return null;
        }

        /// <summary>Opens the settings a pack brings along in the game's mod settings window.</summary>
        void OpenPackSettings(string folder)
        {
            // Reason: a change made a moment ago on this page may still wait to be applied
            ApplyPackSettings();
            Mod mod = FindPackWithSettings(folder);
            if (mod == null)
            {
                shell.Note(GetText(BuiltInPacks.Count(folder) > 0 ? "packsSettingsOff" : "packsMissing"));
                return;
            }
            uiManager.PushWindow(new DaggerfallWorkshop.Game.Utility.ModSupport.ModSettings.ModSettingsWindow(uiManager, mod));
        }

        /// <summary>True when a pack of this folder with settings is loaded ("-uishot" test runs).</summary>
        public bool ShowPackSettings(string folder)
        {
            if (FindPackWithSettings(folder) == null)
                return false;
            OpenPackSettings(folder);
            return true;
        }

        void SavePackSettings()
        {
            SettingsManager settings = DaggerfallUnity.Settings;
            if (addonDreamEnabled != null)
                settings.DreamGraphics = addonDreamEnabled.IsChecked;
            if (addonDreamStyle != null)
                settings.DreamStyle = addonDreamStyle.ScrollIndex;
            if (addonEnemiesEnabled != null)
            {
                settings.EnemyExpansion = addonEnemiesEnabled.IsChecked;
                settings.EnemyExpansionDreamArt = addonEnemiesDreamArt.IsChecked;
            }
            if (addonTexturesEnabled != null)
            {
                settings.ExpandedTextures = addonTexturesEnabled.IsChecked;
                settings.ExpandedTexturesDreamArt = addonTexturesDreamArt.IsChecked;
            }
            if (addonGrassEnabled != null)
                settings.RealGrass = addonGrassEnabled.IsChecked;
            if (addonTreesEnabled != null)
                settings.LowPolyTrees = addonTreesEnabled.IsChecked;
            if (addonHdTreesEnabled != null)
                settings.Simple3dTreesHD = addonHdTreesEnabled.IsChecked;
            if (addonTavernsEnabled != null)
                settings.TavernsRedone = addonTavernsEnabled.IsChecked;
            if (addonModelsEnabled != null)
            {
                settings.HandpaintedModels = addonModelsEnabled.IsChecked;
                settings.HandpaintedBuildings = addonModelBuildings.IsChecked;
            }
            if (addonWindowsEnabled != null)
                settings.TransparentWindows = addonWindowsEnabled.IsChecked;
            if (addonSkillProgressEnabled != null)
                settings.ViewableSkillProgress = addonSkillProgressEnabled.IsChecked;
            if (addonWorldEnabled != null)
            {
                settings.WorldOfDaggerfall = addonWorldEnabled.IsChecked;
                settings.WorldOfDaggerfallBiomes = addonWorldBiomes.IsChecked;
                settings.WorldOfDaggerfallTerrain = addonWorldTerrain.IsChecked;
                // Reason: locations and biomes are peers of Expanded Textures. Leaving textures off makes them refuse to load.
                if (settings.WorldOfDaggerfall && !settings.ExpandedTextures)
                {
                    settings.ExpandedTextures = true;
                    if (addonTexturesEnabled != null)
                        addonTexturesEnabled.IsChecked = true;
                }
            }
            ApplyPackSettings();
        }

        // Asks the mod manager for the packs the settings now name; on the start screen that happens at once
        void ApplyPackSettings()
        {
            if (ModManager.Instance != null && !ModManager.Instance.ReloadBuiltInPacks())
                shell.Note(GetText("packsNextLaunch"));
        }
    }
}
