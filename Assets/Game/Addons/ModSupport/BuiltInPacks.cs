// Built-in packs: mods that are part of this game as files (.dfmod) rather than as compiled code.
// Each kind has its own folder under StreamingAssets and its own switch on the Built-in add-ons pages:
//
//   Dream             DREAM remaster art and sound          [Enhancements] DreamGraphics + DreamStyle=0
//   Dream90s          DREAM 90s (the same art, pixelated)   [Enhancements] DreamGraphics + DreamStyle=1
//   EnemyExpansion    Daggerfall Enemy Expansion            [Enhancements] EnemyExpansion (+ EnemyExpansionDreamArt)
//   ExpandedTextures  Daggerfall Expanded Textures          [Enhancements] ExpandedTextures (+ ExpandedTexturesDreamArt)
//   RealGrass         Real Grass                            [Enhancements] RealGrass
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
            if (settings.ExpandedTextures)
                AddModWithArt(wanted, TexturesFolder, settings.ExpandedTexturesDreamArt);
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
            return wanted;
        }

        /// <summary>One line that changes whenever the set or order of wanted packs changes.</summary>
        public static string Signature(List<string> files)
        {
            return string.Join("|", files.ToArray());
        }

        static string[] FilesOf(string folder)
        {
            string directory = PathOf(folder);
            if (!Directory.Exists(directory))
                return new string[0];
            return Directory.GetFiles(directory, "*" + ModManager.MODEXTENSION, SearchOption.TopDirectoryOnly);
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
