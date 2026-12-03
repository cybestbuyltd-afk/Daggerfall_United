// Reason: Handpainted Models is already part of the game. A copy dropped in Mods must not
// load a second set of the same meshes on top of it.
using System;
using System.IO;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static partial class BuiltInPacks
    {
        /// <summary>ModInfo.GUID of Handpainted Models - Main. A standalone copy is recognised by this, whatever its file name.</summary>
        public const string ModelsMainGuid = "b268a8cd-4f57-454c-b820-53fd780dd051";

        /// <summary>ModInfo.GUID of Handpainted Models - Buildings.</summary>
        public const string ModelsBuildingsGuid = "7b2b7cbf-9d37-44b2-baac-598ca2d3bf85";

        /// <summary>ModInfo.GUID of Handpainted Models - Treasure piles.</summary>
        public const string ModelsTreasureGuid = "58cd40f4-d842-4cbb-a245-c99e05e93a16";

        /// <summary>Standalone Handpainted Models copies found in the Mods folder and left unloaded.</summary>
        public static int ModelsCopies;

        /// <summary>True when this file is one of the three Handpainted Models packs.</summary>
        public static bool IsHandpaintedFile(string path)
        {
            string name = Path.GetFileName(path);
            return string.Equals(name, "handpainted models - main.dfmod", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "handpainted models - buildings.dfmod", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "handpainted models - treasure piles.dfmod", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>True when this loaded mod is one of the three Handpainted Models packs, by GUID.</summary>
        public static bool IsHandpaintedMod(string guid)
        {
            return string.Equals(guid, ModelsMainGuid, StringComparison.OrdinalIgnoreCase)
                || string.Equals(guid, ModelsBuildingsGuid, StringComparison.OrdinalIgnoreCase)
                || string.Equals(guid, ModelsTreasureGuid, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>The add-on switch, unless this run was started with -models or -models off.</summary>
        public static bool HandpaintedModelsWanted()
        {
            return SwitchOrSetting("-models", DaggerfallUnity.Settings.HandpaintedModels);
        }
    }
}
