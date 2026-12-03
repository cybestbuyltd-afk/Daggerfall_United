// Reason: DET Harvestable Crops picks the extra plants from Daggerfall Expanded Textures (archive 10035).
// It also carries archive 301. Harvestable Crops is listed after it, so a classic plant stays with that pack.
using System;
using System.Collections.Generic;
using System.IO;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static partial class BuiltInPacks
    {
        public const string DetCropsFolder = "DetHarvestableCrops";

        /// <summary>ModInfo.GUID of DET Harvestable Crops. A standalone copy is recognised by this, whatever its file name.</summary>
        public const string DetCropsGuid = "9e03cb40-ff40-4d3f-ba6f-93239d9a8050";

        /// <summary>Standalone DET Harvestable Crops copies found in the Mods folder and left unloaded.</summary>
        public static int DetCropsCopies;

        /// <summary>True when this file is the original DET Harvestable Crops package.</summary>
        public static bool IsDetCropsFile(string path)
        {
            string name = Path.GetFileName(path);
            return string.Equals(name, "det harvestable crops.dfmod", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>True when this loaded mod is DET Harvestable Crops, by its GUID.</summary>
        public static bool IsDetCropsMod(string guid)
        {
            return string.Equals(guid, DetCropsGuid, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>The add-on switch, unless this run was started with -detcrops or -detcrops off.</summary>
        public static bool DetCropsWanted()
        {
            return SwitchOrSetting("-detcrops", DaggerfallUnity.Settings.DetHarvestableCrops);
        }

        /// <summary>
        /// DET first, then Harvestable Crops. A shared plant picture is taken by whichever is listed later,
        /// so the classic plants stay with Harvestable Crops when both are on.
        /// </summary>
        static void AddCropPacks(List<string> wanted)
        {
            if (DetCropsWanted())
                AddNamed(wanted, DetCropsFolder, "det harvestable crops");
            if (HarvestableCropsWanted())
                AddNamed(wanted, CropsFolder, "harvestablecrops");
        }
    }
}
