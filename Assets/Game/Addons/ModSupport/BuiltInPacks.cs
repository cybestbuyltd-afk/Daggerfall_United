// Built-in packs: mods that are part of this game as files (.dfmod) rather than as compiled code.
// Each kind has its own folder under StreamingAssets and its own switch on the Built-in add-ons pages:
//
//   Dream             DREAM remaster art and sound          [Enhancements] DreamGraphics + DreamStyle=0
//   Dream90s          DREAM 90s (the same art, pixelated)   [Enhancements] DreamGraphics + DreamStyle=1
//   EnemyExpansion    Daggerfall Enemy Expansion            [Enhancements] EnemyExpansion (+ EnemyExpansionDreamArt)
//   ExpandedTextures  Daggerfall Expanded Textures          [Enhancements] ExpandedTextures (+ ExpandedTexturesDreamArt)
//   RealGrass         Real Grass                            [Enhancements] RealGrass
//   LowPolyTrees      Low Poly Trees                       [Enhancements] LowPolyTrees
//   Simple3dTreesHD   Simple 3D Trees HD                   [Enhancements] Simple3dTreesHD
//   HandpaintedModels painted models (buildings optional)  [Enhancements] HandpaintedModels + HandpaintedBuildings
//   TransparentWindows clear glass in windows             [Enhancements] TransparentWindows
//   TavernsRedone     Taverns Redone                       [Enhancements] TavernsRedone
//   ViewableSkillProgress  skill progress on the character sheet  [Enhancements] ViewableSkillProgress
//   WorldOfDaggerfall   locations, biomes and terrain          [Enhancements] WorldOfDaggerfall (+ biomes, terrain)
//   WildernessOverhaul  forests, fields, deserts               [Enhancements] WildernessOverhaul
//   VisualOverhaul      light, shadows and the screen look    [Enhancements] VisualOverhaul
//   BlockFixes          fixed blocks, locations and models    [Enhancements] BlockFixes
//   EnhancedSnow        snow that settles on the ground       [Enhancements] EnhancedSnow
//   Decorator           furniture in an owned home or ship   [Enhancements] Decorator
//   HarvestableCrops    crops you can pick for ingredients  [Enhancements] HarvestableCrops
//   DetHarvestableCrops DET crops you can pick             [Enhancements] DetHarvestableCrops
//   FixedDungeonExteriors dungeon outsides that match the place [Enhancements] FixedDungeonExteriors
//   ShieldWidget        a shield on the view when one is held [Enhancements] ShieldWidget
//   DungeonVariety      dungeon walls that match the place    [Enhancements] DungeonVariety
// The packs themselves are other people's work. A missing folder gives nothing.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static partial class BuiltInPacks
    {
        public const string DreamFolder = "Dream";
        public const string Dream90sFolder = "Dream90s";
        public const string EnemiesFolder = "EnemyExpansion";
        public const string TexturesFolder = "ExpandedTextures";
        public const string GrassFolder = "RealGrass";
        public const string TreesFolder = "LowPolyTrees";
        public const string HdTreesFolder = "Simple3dTreesHD";
        public const string ModelsFolder = "HandpaintedModels";
        public const string WindowsFolder = "TransparentWindows";
        public const string TavernsFolder = "TavernsRedone";
        public const string SkillProgressFolder = "ViewableSkillProgress";
        public const string WorldFolder = "WorldOfDaggerfall";
        public const string WildernessFolder = "WildernessOverhaul";
        public const string VisualFolder = "VisualOverhaul";
        public const string BlockFixesFolder = "BlockFixes";
        public const string SnowFolder = "EnhancedSnow";
        public const string DecoratorFolder = "Decorator";
        public const string LivingWorldFolder = "LivingWorld";

        /// <summary>ModInfo.GUID of Wilderness Overhaul. A standalone copy is recognised by this, whatever its file name.</summary>
        public const string WildernessGuid = "2beb90e5-de58-43cf-b61c-46652f5ecbe3";

        /// <summary>ModInfo.GUID of Visual Overhaul. A standalone copy is recognised by this, whatever its file name.</summary>
        public const string VisualOverhaulGuid = "5e68303f-d95c-4ab9-a406-c24dec2fe320";

        /// <summary>ModInfo.GUID of Enhanced Snow Effects. A standalone copy is recognised by this, whatever its file name.</summary>
        public const string EnhancedSnowGuid = "7265d003-f584-4cac-9803-dc7f1c9e1961";

        /// <summary>ModInfo.GUID of Decorator. A standalone copy is recognised by this, whatever its file name.</summary>
        public const string DecoratorGuid = "6ab6179e-6d27-40c7-aa6a-648b7e8d997d";

        /// <summary>Values of [Enhancements] DreamStyle.</summary>
        public const int StyleRemaster = 0, Style90s = 1;

        // Reason: a pack named "... - dream" is the DREAM art for the mod next to it and has its own switch
        const string dreamArtSuffix = " - dream";

        // Reason: the order the DREAM author gives for his packs (his load order document); a later pack wins
        // where two hold the same picture, and the compatibility patch must come last
        static readonly string[] dreamOrder =
        {
            "sky", "hud & menu", "paperdoll", "backgrounds", "mobs", "npcs", "sprites", "commoners", "portraits",
            "sound", "music", "cinematics", "handheld", "textures", "mod compatibility patch"
        };

        /// <summary>The folder of the DREAM style chosen in the settings.</summary>
        public static string DreamStyleFolder
        {
            get { return DaggerfallUnity.Settings.DreamStyle == Style90s ? Dream90sFolder : DreamFolder; }
        }

        public static string PathOf(string folder)
        {
            return Path.Combine(Application.streamingAssetsPath, folder);
        }

        /// <summary>Number of packs present in a folder (0 when the folder is not there).</summary>
        public static int Count(string folder)
        {
            return FilesOf(folder).Length;
        }

        /// <summary>
        /// The packs the settings ask for, lowest layer first: expanded textures, new enemies, then DREAM on top,
        /// as in the DREAM load order. Every installed mod is loaded above all of them.
        /// </summary>
        public static List<string> WantedFiles()
        {
            List<string> wanted = new List<string>();
            SettingsManager settings = DaggerfallUnity.Settings;
            // Reason: these are patches to the original files. Everything loaded after them still wins on the same model, block or location.
            if (BlockFixesWanted())
                AddBlockFixes(wanted);
            // Reason: locations and biomes name Expanded Textures as required, so it loads with them even if its own switch was off.
            if (settings.ExpandedTextures || settings.WorldOfDaggerfall)
                AddModWithArt(wanted, TexturesFolder, settings.ExpandedTexturesDreamArt);
            // Reason: before DREAM, so DREAM still wins where both replace the same picture. Biomes only add climates DREAM does not ship.
            if (settings.WorldOfDaggerfall)
            {
                AddNamed(wanted, WorldFolder, "location loader");
                if (settings.WorldOfDaggerfallBiomes)
                    AddNamed(wanted, WorldFolder, "world of daggerfall - biomes");
            }
            if (settings.RealGrass)
                wanted.AddRange(FilesOf(GrassFolder));
            if (settings.EnemyExpansion)
                AddModWithArt(wanted, EnemiesFolder, settings.EnemyExpansionDreamArt);
            if (settings.DreamGraphics)
            {
                string[] files = FilesOf(DreamStyleFolder);
                Array.Sort(files, CompareDreamPacks);
                wanted.AddRange(files);
            }
            // Reason: after DREAM, so a painted model wins where DREAM also holds that model. Trees still come after.
            if (HandpaintedModelsWanted())
                AddHandpainted(wanted, settings.HandpaintedBuildings);
            // Reason: after the painted models, so clear glass wins where both replace the same window.
            if (settings.TransparentWindows)
                wanted.AddRange(FilesOf(WindowsFolder));
            // Reason: after DREAM, so these solid trees win where DREAM also holds the flat tree pictures.
            // An installed mod still loads above them.
            if (settings.LowPolyTrees)
                wanted.AddRange(FilesOf(TreesFolder));
            // Reason: after the low poly trees, so these models win where both replace the same tree or rock.
            if (settings.Simple3dTreesHD)
                wanted.AddRange(FilesOf(HdTreesFolder));
            // Reason: tavern layouts, after the picture packs. They replace buildings, not the pictures those packs supply.
            if (settings.TavernsRedone)
                wanted.AddRange(FilesOf(TavernsFolder));
            // Reason: a script pack, after the art packs, so it does not sit under a picture pack and does not replace their files.
            if (settings.ViewableSkillProgress)
                wanted.AddRange(FilesOf(SkillProgressFolder));
            // Reason: after the picture packs. Terrain reshapes the ground; the locations sit on that ground. An installed mod still loads above them.
            if (settings.WorldOfDaggerfall)
            {
                if (WorldTerrainWanted())
                    AddNamed(wanted, WorldFolder, "world of daggerfall - terrain");
                AddNamed(wanted, WorldFolder, "world of daggerfall");
            }
            // Reason: after World of Daggerfall terrain. It takes the heights only when that terrain pack is off, and the ground paint only when Wilderness is off.
            if (ErodedTerrainWanted())
                AddNamed(wanted, ErodedFolder, "interesting-eroded-terrains");
            // Reason: after World of Daggerfall, so that terrain is already in the list when this one looks for it.
            // It replaces the wilderness layout and the ground texturing. It does not replace heights, towns or people.
            if (WildernessWanted())
                AddNamed(wanted, WildernessFolder, "wilderness overhaul");
            // Reason: a script pack. It paints light and the screen; it does not replace pictures or the ground.
            if (VisualOverhaulWanted())
                AddNamed(wanted, VisualFolder, "visualoverhaul");
            // Reason: after the picture packs. These add festivals, sites, an atlas and weather. They do not replace the town.
            if (LivingWorldWanted())
                AddLivingWorld(wanted);
            // Reason: after Transparent Windows, so snow through clear glass can find that pack. It only changes the game's own snow.
            if (EnhancedSnowWanted())
                AddNamed(wanted, SnowFolder, "enhanced snow effects");
            // Reason: after the picture packs, so a placed object uses the painted or DREAM mesh when those are on.
            if (DecoratorWanted())
                AddNamed(wanted, DecoratorFolder, "decorator");
            AddLatePacks(wanted);
            return wanted;
        }

        /// <summary>Standalone Wayside copies found in the Mods folder and left unloaded.</summary>
        public static int StandaloneCopies;

        /// <summary>Standalone Wilderness Overhaul copies found in the Mods folder and left unloaded.</summary>
        public static int WildernessCopies;

        /// <summary>Standalone Visual Overhaul copies found in the Mods folder and left unloaded.</summary>
        public static int VisualOverhaulCopies;

        /// <summary>Standalone Block Fixes copies found in the Mods folder and left unloaded.</summary>
        public static int BlockFixesCopies;

        /// <summary>Standalone Enhanced Snow copies found in the Mods folder and left unloaded.</summary>
        public static int EnhancedSnowCopies;

        /// <summary>Standalone Decorator copies found in the Mods folder and left unloaded.</summary>
        public static int DecoratorCopies;

        /// <summary>
        /// True when this file is one of the Living World modules. The built-in copy is the one that runs,
        /// so a second copy dropped into Mods is never loaded.
        /// </summary>
        public static bool IsStandaloneCopy(string path)
        {
            string name = Path.GetFileName(path);
            return name.StartsWith("wayside", StringComparison.OrdinalIgnoreCase)
                && name.EndsWith(ModManager.MODEXTENSION, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>True when this file is the original Wilderness Overhaul package.</summary>
        public static bool IsWildernessFile(string path)
        {
            return string.Equals(Path.GetFileName(path), "wilderness overhaul.dfmod", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>True when this loaded mod is Wilderness Overhaul, by its GUID.</summary>
        public static bool IsWildernessMod(string guid)
        {
            return string.Equals(guid, WildernessGuid, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>True when this file is the original Visual Overhaul package.</summary>
        public static bool IsVisualOverhaulFile(string path)
        {
            return string.Equals(Path.GetFileName(path), "visualoverhaul.dfmod", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>True when this loaded mod is Visual Overhaul, by its GUID.</summary>
        public static bool IsVisualOverhaulMod(string guid)
        {
            return string.Equals(guid, VisualOverhaulGuid, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>True when this file is one module of Unofficial Block, Location and Model Fixes, including the older single-file name.</summary>
        public static bool IsBlockFixesFile(string path)
        {
            string name = Path.GetFileName(path);
            if (name == null || !name.EndsWith(ModManager.MODEXTENSION, StringComparison.OrdinalIgnoreCase))
                return false;
            return name.StartsWith("ublamf", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("unofficial block", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>True when this loaded mod is one Block Fixes module, by its GUID.</summary>
        public static bool IsBlockFixesMod(string guid)
        {
            for (int i = 0; i < blockFixesGuids.Length; i++)
            {
                if (string.Equals(guid, blockFixesGuids[i], StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        /// <summary>True when this file is the original Enhanced Snow Effects package.</summary>
        public static bool IsEnhancedSnowFile(string path)
        {
            return string.Equals(Path.GetFileName(path), "enhanced snow effects.dfmod", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>True when this loaded mod is Enhanced Snow Effects, by its GUID.</summary>
        public static bool IsEnhancedSnowMod(string guid)
        {
            return string.Equals(guid, EnhancedSnowGuid, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>True when this file is the original Decorator package.</summary>
        public static bool IsDecoratorFile(string path)
        {
            return string.Equals(Path.GetFileName(path), "decorator.dfmod", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>True when this loaded mod is Decorator, by its GUID.</summary>
        public static bool IsDecoratorMod(string guid)
        {
            return string.Equals(guid, DecoratorGuid, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>The add-on switch, unless this run was started with -decorator or -decorator off.</summary>
        public static bool DecoratorWanted()
        {
            return SwitchOrSetting("-decorator", DaggerfallUnity.Settings.Decorator);
        }

        /// <summary>The add-on switch, unless this run was started with -blockfixes or -blockfixes off.</summary>
        public static bool BlockFixesWanted()
        {
            return SwitchOrSetting("-blockfixes", DaggerfallUnity.Settings.BlockFixes);
        }

        /// <summary>The add-on switch, unless this run was started with -snow or -snow off.</summary>
        public static bool EnhancedSnowWanted()
        {
            return SwitchOrSetting("-snow", DaggerfallUnity.Settings.EnhancedSnow);
        }

        /// <summary>The add-on switch, unless this run was started with -visualoverhaul or -visualoverhaul off.</summary>
        public static bool VisualOverhaulWanted()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (!string.Equals(args[i], "-visualoverhaul", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (i + 1 < args.Length && string.Equals(args[i + 1], "off", StringComparison.OrdinalIgnoreCase))
                    return false;
                return true;
            }
            return DaggerfallUnity.Settings.VisualOverhaul;
        }

        /// <summary>The add-on switch, unless this run was started with -wilderness or -wilderness off.</summary>
        public static bool WildernessWanted()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (!string.Equals(args[i], "-wilderness", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (i + 1 < args.Length && string.Equals(args[i + 1], "off", StringComparison.OrdinalIgnoreCase))
                    return false;
                return true;
            }
            return DaggerfallUnity.Settings.WildernessOverhaul;
        }

        /// <summary>The add-on switch, unless this run was started with -livingworld or -livingworld off.</summary>
        public static bool LivingWorldWanted()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (!string.Equals(args[i], "-livingworld", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (i + 1 < args.Length && string.Equals(args[i + 1], "off", StringComparison.OrdinalIgnoreCase))
                    return false;
                return true;
            }
            return DaggerfallUnity.Settings.LivingWorld;
        }

        /// <summary>One line for the log: what loaded, and what stays off while NPC Minds runs the town.</summary>
        public static string LivingWorldReport(int loaded)
        {
            if (!LivingWorldWanted())
                return "Living World: off";
            return "Living World: loaded " + loaded + " modules (asset forge, weather, festivals, atlas, wilderness sites, ruins and camps, settlement catalog, house designs, npc looks, actor plans, work catalog, journey records, faction records, war records, hero records, company records, crime records, vampire families, bloodlines, coven records, evidence records, quest leads, main-quest records, builder catalog, realms, directions, dungeons, rivers and roads, legends, diagnostics). "
                + "Realms open only when you enter one; the Iliac Bay stays NPC Minds. Held back: denizens (its own crowd stays out; its talk overheard indoors is spoken by our own people). "
                + "The builder is the player's tool on Scroll Lock (Pause for test mode); F8 and F9 stay the game's.";
        }

        // Reason: one GUID per module. A renamed file in Mods is still this pack.
        static readonly string[] blockFixesGuids =
        {
            "6892120c-562e-4599-809a-d81a7b131086",
            "ea0ca778-4f9e-4702-a9f7-46aebfebcb1a",
            "16fabce3-ce45-418c-8071-9914a7d1983a",
            "04e0bd79-2dbb-49da-9e29-497101b6ab4f",
            "a6d2c739-4e73-46a6-94ba-1bba2a0fdb91",
            "31020250-80c5-43db-83fc-823b9103f9d4",
            "099d2a2d-2b8e-4df9-914c-000ad5affc05"
        };

        static readonly string[] blockFixesFiles =
        {
            "ublamf - textures",
            "ublamf - models",
            "ublamf - map blocks",
            "ublamf - dungeon blocks",
            "ublamf - building overrides",
            "ublamf - locations",
            "ublamf - scripting"
        };

        static void AddBlockFixes(List<string> wanted)
        {
            for (int i = 0; i < blockFixesFiles.Length; i++)
                AddNamed(wanted, BlockFixesFolder, blockFixesFiles[i]);
        }

        static bool SwitchOrSetting(string flag, bool setting)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (!string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (i + 1 < args.Length && string.Equals(args[i + 1], "off", StringComparison.OrdinalIgnoreCase))
                    return false;
                return true;
            }
            return setting;
        }

        // Reason: forge first, then the realm packs, then the mood that follows the realm you are in.
        // These do not spawn a second population over the Iliac Bay.
        static readonly string[] livingWorldWithTown =
        {
            "waysideassetforge",
            "waysidefoundryworlds",
            "waysidearchitecturefoundry",
            "waysidefoundryatmospheres",
            "waysidelifeeffects",
            "waysidefestivals",
            "waysidecartography",
            "waysidescenery", "waysidelifestructures", "waysidesettlements", "waysidehouses", "waysidelifenpcfoundry", "waysidelivingactorai", "waysideprofessions", "waysidelife", "waysidefactions", "waysidepolitics", "waysideheroes", "waysidelifeadventuringparties", "waysidenightcrimes", "waysidevampiresociety", "waysidenightstalkers", "waysidewitches", "waysideinvestigations", "waysidelifequest", "waysidelifemainquest", "waysideworldbuilder", "waysidedungeons", "waysidedirections", "waysidediagnostics", "waysidelandscape", "waysidelegends"
        };

        static void AddLivingWorld(List<string> wanted)
        {
            for (int i = 0; i < livingWorldWithTown.Length; i++)
                AddNamed(wanted, LivingWorldFolder, livingWorldWithTown[i]);
        }

        /// <summary>One line that changes whenever the set or order of wanted packs changes.</summary>
        public static string Signature(List<string> files)
        {
            return string.Join("|", files.ToArray());
        }

        // Reason: the buildings pack redraws town walls and is the part that hitches outdoors with DREAM, so it has its own switch.
        static void AddHandpainted(List<string> wanted, bool buildings)
        {
            List<string> walls = new List<string>();
            foreach (string file in FilesOf(ModelsFolder))
            {
                if (NameOf(file).IndexOf("buildings", StringComparison.Ordinal) >= 0)
                    walls.Add(file);
                else
                    wanted.Add(file);
            }
            if (buildings)
                wanted.AddRange(walls);
        }

        static string[] FilesOf(string folder)
        {
            string directory = PathOf(folder);
            if (!Directory.Exists(directory))
                return new string[0];
            return Directory.GetFiles(directory, "*" + ModManager.MODEXTENSION, SearchOption.TopDirectoryOnly);
        }

        // Reason: directory order is not the load order. Each pack is picked by its file name.
        static void AddNamed(List<string> wanted, string folder, string name)
        {
            foreach (string file in FilesOf(folder))
            {
                if (string.Equals(NameOf(file), name, StringComparison.OrdinalIgnoreCase))
                    wanted.Add(file);
            }
        }

        static string NameOf(string file)
        {
            return Path.GetFileNameWithoutExtension(file).ToLowerInvariant();
        }

        static bool IsDreamArt(string file)
        {
            return NameOf(file).EndsWith(dreamArtSuffix, StringComparison.Ordinal);
        }

        // The mod itself first, then (when wanted) its DREAM art, which needs the mod under it
        static void AddModWithArt(List<string> wanted, string folder, bool dreamArt)
        {
            string[] files = FilesOf(folder);
            // Reason: by name without ".dfmod", so "x" comes before "x - dream" (with the extension it does not)
            Array.Sort(files, (a, b) => string.CompareOrdinal(NameOf(a), NameOf(b)));
            int mods = 0;
            foreach (string file in files)
            {
                if (IsDreamArt(file))
                    continue;
                wanted.Add(file);
                mods++;
            }
            if (!dreamArt || mods == 0)
                return;
            foreach (string file in files)
            {
                if (IsDreamArt(file))
                    wanted.Add(file);
            }
        }

        static int CompareDreamPacks(string a, string b)
        {
            int rankA = DreamRank(a), rankB = DreamRank(b);
            return rankA != rankB ? rankA - rankB : string.CompareOrdinal(NameOf(a), NameOf(b));
        }

        // Place of a pack in the author's order, read from the part of its name after the last " - "
        static int DreamRank(string file)
        {
            string name = NameOf(file);
            int dash = name.LastIndexOf(" - ", StringComparison.Ordinal);
            string part = dash >= 0 ? name.Substring(dash + 3) : name;
            int rank = Array.IndexOf(dreamOrder, part);
            // Reason: a pack this list does not know goes above the known ones but under the compatibility patch
            return rank >= 0 ? rank : dreamOrder.Length - 2;
        }
    }
}
