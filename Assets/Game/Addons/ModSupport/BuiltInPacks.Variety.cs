// Reason: Dungeon Variety swaps the walls of an ordinary dungeon for pictures that match
// that kind of place. A copy in Mods must not run a second swap on the same walls.
using System;
using System.IO;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static partial class BuiltInPacks
    {
        public const string VarietyFolder = "DungeonVariety";

        /// <summary>ModInfo.GUID of Daggerfall Dungeon Variety. A standalone copy is recognised by this, whatever its file name.</summary>
        public const string VarietyGuid = "71f72c03-8795-4cc8-9d10-49a9ddabddce";

        /// <summary>Standalone Dungeon Variety copies found in the Mods folder and left unloaded.</summary>
        public static int VarietyCopies;

        /// <summary>True when this file is the original Dungeon Variety package.</summary>
        public static bool IsVarietyFile(string path)
        {
            string name = Path.GetFileName(path);
            return string.Equals(name, "daggerfall dungeon variety.dfmod", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>True when this loaded mod is Dungeon Variety, by its GUID.</summary>
        public static bool IsVarietyMod(string guid)
        {
            return string.Equals(guid, VarietyGuid, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>The add-on switch, unless this run was started with -dungeons or -dungeons off.</summary>
        public static bool DungeonVarietyWanted()
        {
            return SwitchOrSetting("-dungeons", DaggerfallUnity.Settings.DungeonVariety);
        }
    }
}
