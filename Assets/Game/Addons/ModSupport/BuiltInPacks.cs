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
//   WorldOfDaggerfall   locations, biomes and terrain          [Enhancements] WorldOfDaggerfall
//                       (+ WorldOfDaggerfallBiomes, WorldOfDaggerfallTerrain)
//
// The packs themselves are other people's work and are not part of the source tree; a folder that is missing or
// empty simply gives nothing.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static class BuiltInPacks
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
            if (settings.HandpaintedModels)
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
                if (settings.WorldOfDaggerfallTerrain)
                    AddNamed(wanted, WorldFolder, "world of daggerfall - terrain");
                AddNamed(wanted, WorldFolder, "world of daggerfall");
            }
            return wanted;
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
