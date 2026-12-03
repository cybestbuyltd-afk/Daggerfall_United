// Reason: Harvestable Crops replaces the farm-plant pictures (archive 301) with ones you can pick.
// Trees, towns and the picture packs use other pictures, so this pack does not take their place.
using System;
using System.IO;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static partial class BuiltInPacks
    {
        public const string CropsFolder = "HarvestableCrops";

        /// <summary>ModInfo.GUID of Harvestable Crops. A standalone copy is recognised by this, whatever its file name.</summary>
        public const string CropsGuid = "69425352-4fc3-4ede-8332-66a881047878";

        /// <summary>Standalone Harvestable Crops copies found in the Mods folder and left unloaded.</summary>
        public static int CropsCopies;

        /// <summary>True when this file is the original Harvestable Crops package.</summary>
        public static bool IsCropsFile(string path)
        {
            string name = Path.GetFileName(path);
            return string.Equals(name, "harvestablecrops.dfmod", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "harvestable crops.dfmod", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>True when this loaded mod is Harvestable Crops, by its GUID.</summary>
        public static bool IsCropsMod(string guid)
        {
            return string.Equals(guid, CropsGuid, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>The add-on switch, unless this run was started with -crops or -crops off.</summary>
        public static bool HarvestableCropsWanted()
        {
            return SwitchOrSetting("-crops", DaggerfallUnity.Settings.HarvestableCrops);
        }
    }
}
