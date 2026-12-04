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
        Checkbox addonLivingWorldEnabled;
        Checkbox addonWildernessEnabled;
        Checkbox addonVisualEnabled;
        Checkbox addonBlockFixesEnabled;
        Checkbox addonSnowEnabled;
        Checkbox addonDecoratorEnabled;
        Checkbox addonErodedEnabled;
        Checkbox addonCropsEnabled;
        Checkbox addonDetCropsEnabled;
        Checkbox addonExteriorsEnabled;
        Checkbox addonShieldEnabled;
        Checkbox addonVarietyEnabled;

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

        void BuildWildernessPage()
        {
            addonWildernessEnabled = BeginAddonPage("addonWilderness", "grass", DaggerfallUnity.Settings.WildernessOverhaul);
            AddPackFiles("packsFiles", BuiltInPacks.WildernessFolder);
            AddLink(GetText("wildernessSettings"), GetInfo("wildernessSettings"), "unitedConfigure",
                () => OpenPackSettings(BuiltInPacks.WildernessFolder));
            AddNote(GetText("addonWildernessBlurb"));
        }

        void BuildVisualOverhaulPage()
        {
            addonVisualEnabled = BeginAddonPage("addonVisual", "gem", DaggerfallUnity.Settings.VisualOverhaul);
            AddPackFiles("packsFiles", BuiltInPacks.VisualFolder);
            AddLink(GetText("visualSettings"), GetInfo("visualSettings"), "unitedConfigure",
                () => OpenPackSettings(BuiltInPacks.VisualFolder));
            AddNote(GetText("addonVisualBlurb"));
        }

        void BuildBlockFixesPage()
        {
            addonBlockFixesEnabled = BeginAddonPage("addonBlockFixes", "wall", DaggerfallUnity.Settings.BlockFixes);
            AddPackFiles("packsFiles", BuiltInPacks.BlockFixesFolder);
            AddLink(GetText("blockFixesSettings"), GetInfo("blockFixesSettings"), "unitedConfigure",
                () => OpenPackSettings(BuiltInPacks.BlockFixesFolder));
            AddNote(GetText("addonBlockFixesBlurb"));
        }

        void BuildFixedDungeonExteriorsPage()
        {
            addonExteriorsEnabled = BeginAddonPage("addonExteriors", "door", DaggerfallUnity.Settings.FixedDungeonExteriors);
            AddPackFiles("packsFiles", BuiltInPacks.ExteriorsFolder);
            AddNote(GetText("addonExteriorsBlurb"));
        }

        void BuildShieldWidgetPage()
        {
            addonShieldEnabled = BeginAddonPage("addonShield", "shield", DaggerfallUnity.Settings.ShieldWidget);
            AddPackFiles("packsFiles", BuiltInPacks.ShieldFolder);
            AddLink(GetText("addonShieldSettings"), GetInfo("addonShieldSettings"), "unitedConfigure",
                () => OpenPackSettings(BuiltInPacks.ShieldFolder));
            AddNote(GetText("addonShieldBlurb"));
        }

        void BuildDungeonVarietyPage()
        {
            addonVarietyEnabled = BeginAddonPage("addonVariety", "sword", DaggerfallUnity.Settings.DungeonVariety);
            AddPackFiles("packsFiles", BuiltInPacks.VarietyFolder);
            AddLink(GetText("addonVarietySettings"), GetInfo("addonVarietySettings"), "unitedConfigure",
                () => OpenPackSettings(BuiltInPacks.VarietyFolder));
            AddNote(GetText("addonVarietyBlurb"));
        }

        void BuildEnhancedSnowPage()
        {
            addonSnowEnabled = BeginAddonPage("addonSnow", "scroll", DaggerfallUnity.Settings.EnhancedSnow);
            AddPackFiles("packsFiles", BuiltInPacks.SnowFolder);
            AddNote(GetText("addonSnowBlurb"));
        }

        void BuildErodedTerrainPage()
        {
            addonErodedEnabled = BeginAddonPage("addonEroded", "grass", DaggerfallUnity.Settings.ErodedTerrain);
            AddPackFiles("packsFiles", BuiltInPacks.ErodedFolder);
            AddNote(GetText("addonErodedBlurb"));
        }

        void BuildHarvestableCropsPage()
        {
            addonCropsEnabled = BeginAddonPage("addonCrops", "torch", DaggerfallUnity.Settings.HarvestableCrops);
            AddPackFiles("packsFiles", BuiltInPacks.CropsFolder);
            AddLink(GetText("addonCropsSettings"), GetInfo("addonCropsSettings"), "unitedConfigure",
                () => OpenPackSettings(BuiltInPacks.CropsFolder));
            AddNote(GetText("addonCropsBlurb"));
        }

        void BuildDetHarvestableCropsPage()
        {
            addonDetCropsEnabled = BeginAddonPage("addonDetCrops", "horn", DaggerfallUnity.Settings.DetHarvestableCrops);
            AddPackFiles("packsFiles", BuiltInPacks.DetCropsFolder);
            AddLink(GetText("addonDetCropsSettings"), GetInfo("addonDetCropsSettings"), "unitedConfigure",
                () => OpenPackSettings(BuiltInPacks.DetCropsFolder));
            AddNote(GetText("addonDetCropsBlurb"));
        }

        void BuildDecoratorPage()
        {
            addonDecoratorEnabled = BeginAddonPage("addonDecorator", "key", DaggerfallUnity.Settings.Decorator);
            AddPackFiles("packsFiles", BuiltInPacks.DecoratorFolder);
            AddLink(GetText("decoratorSettings"), GetInfo("decoratorSettings"), "unitedConfigure",
                () => OpenPackSettings(BuiltInPacks.DecoratorFolder));
            AddNote(GetText("addonDecoratorBlurb"));
        }

        void BuildLivingWorldPage()
        {
            // Reason: "book" is not a menu picture, so this row had no icon and the title sat in the middle.
            addonLivingWorldEnabled = BeginAddonPage("addonLivingWorld", "scroll", DaggerfallUnity.Settings.LivingWorld);
            AddPackFiles("packsFiles", BuiltInPacks.LivingWorldFolder);
            // Reason: every dfmod in the folder, including ones added later, gets a line. Configure opens that module's settings.
            string[] living = LivingWorldList.Files();
            Debug.Log("Living World page: " + living.Length + " modules listed.");
            if (DaggerfallWorkshop.Game.Utility.SceneControl.HasLaunchArg("-uishot"))
                LogLivingSettings(living);
            for (int i = 0; i < living.Length; i++)
            {
                string file = living[i];
                AddLink(LivingWorldList.Title(file), "This module's own settings.", "unitedConfigure",
                    () => OpenLivingModule(file), () => LivingWorldList.Running(file) ? "Live" : "Held");
            }
            AddNote(GetText("addonLivingWorldBlurb"));
        }

        // Reason: the picture run builds this page before it can be seen. Confirm a live module and a held one both open their settings.
        static void LogLivingSettings(string[] living)
        {
            string live = null;
            string held = null;
            for (int i = 0; i < living.Length; i++)
            {
                if (live == null && LivingWorldList.Running(living[i]))
                    live = living[i];
                else if (held == null && !LivingWorldList.Running(living[i]))
                    held = living[i];
            }
            LogOne(live, "live");
            LogOne(held, "held");
        }

        static void LogOne(string file, string kind)
        {
            if (file == null)
                return;
            try
            {
                Mod mod = LivingWorldList.ForSettings(file);
                Debug.Log("Living World settings " + kind + ": " + LivingWorldList.Title(file) + " " + (mod == null ? "has none" : "opens (" + mod.Title + ")"));
            }
            catch (Exception ex)
            {
                Debug.Log("Living World settings " + kind + ": " + ex.Message);
            }
        }

        void OpenLivingModule(string file)
        {
            ApplyPackSettings();
            Mod mod = null;
            try
            {
                mod = LivingWorldList.ForSettings(file);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("Living World settings: " + ex.Message);
            }
            if (mod == null)
            {
                shell.Note("This module has no settings of its own.");
                return;
            }
            uiManager.PushWindow(new DaggerfallWorkshop.Game.Utility.ModSupport.ModSettings.ModSettingsWindow(uiManager, mod));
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
            if (addonLivingWorldEnabled != null)
                settings.LivingWorld = addonLivingWorldEnabled.IsChecked;
            if (addonWildernessEnabled != null)
                settings.WildernessOverhaul = addonWildernessEnabled.IsChecked;
            if (addonVisualEnabled != null)
                settings.VisualOverhaul = addonVisualEnabled.IsChecked;
            if (addonBlockFixesEnabled != null)
                settings.BlockFixes = addonBlockFixesEnabled.IsChecked;
            if (addonSnowEnabled != null)
                settings.EnhancedSnow = addonSnowEnabled.IsChecked;
            if (addonDecoratorEnabled != null)
                settings.Decorator = addonDecoratorEnabled.IsChecked;
            if (addonErodedEnabled != null)
                settings.ErodedTerrain = addonErodedEnabled.IsChecked;
            if (addonCropsEnabled != null)
                settings.HarvestableCrops = addonCropsEnabled.IsChecked;
            if (addonDetCropsEnabled != null)
                settings.DetHarvestableCrops = addonDetCropsEnabled.IsChecked;
            if (addonExteriorsEnabled != null)
                settings.FixedDungeonExteriors = addonExteriorsEnabled.IsChecked;
            if (addonShieldEnabled != null)
                settings.ShieldWidget = addonShieldEnabled.IsChecked;
            if (addonVarietyEnabled != null)
                settings.DungeonVariety = addonVarietyEnabled.IsChecked;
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
