// Reason: Interesting Eroded Terrains shares the height hook with World of Daggerfall terrain and the
// ground-paint hook with Wilderness Overhaul. These switches are what both the pack list and the pack itself read.
using System;
using System.IO;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static partial class BuiltInPacks
    {
        public const string ErodedFolder = "ErodedTerrain";

        /// <summary>ModInfo.GUID of Interesting Eroded Terrains. A standalone copy is recognised by this, whatever its file name.</summary>
        public const string ErodedGuid = "45339f97-bcef-437c-a270-363a70993dc5";

        /// <summary>Standalone Interesting Eroded Terrains copies found in the Mods folder and left unloaded.</summary>
        public static int ErodedCopies;

        /// <summary>True when this file is the original Interesting Eroded Terrains package.</summary>
        public static bool IsErodedFile(string path)
        {
            string name = Path.GetFileName(path);
            return string.Equals(name, "interesting-eroded-terrains.dfmod", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "interesting eroded terrains.dfmod", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>True when this loaded mod is Interesting Eroded Terrains, by its GUID.</summary>
        public static bool IsErodedMod(string guid)
        {
            return string.Equals(guid, ErodedGuid, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>The add-on switch, unless this run was started with -eroded or -eroded off.</summary>
        public static bool ErodedTerrainWanted()
        {
            return SwitchOrSetting("-eroded", DaggerfallUnity.Settings.ErodedTerrain);
        }

        /// <summary>
        /// World of Daggerfall's height pack. Off when the world pack is off, or when this run was started with -wodterrain off.
        /// </summary>
        public static bool WorldTerrainWanted()
        {
            if (!DaggerfallUnity.Settings.WorldOfDaggerfall)
                return false;
            return SwitchOrSetting("-wodterrain", DaggerfallUnity.Settings.WorldOfDaggerfallTerrain);
        }
    }
}
