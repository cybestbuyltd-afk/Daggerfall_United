// Reason: Fixed Dungeon Exteriors replaces dungeon location data so the outside matches the place.
// It is listed last. A shared file is this pack's. A mod in the Mods folder still loads above it.
using System;
using System.Collections.Generic;
using System.IO;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static partial class BuiltInPacks
    {
        public const string ExteriorsFolder = "FixedDungeonExteriors";

        /// <summary>ModInfo.GUID of Fixed Dungeon Exteriors. A standalone copy is recognised by this, whatever its file name.</summary>
        public const string ExteriorsGuid = "4038da33-51a4-4238-8290-8b2cc73320b3";

        /// <summary>Standalone Fixed Dungeon Exteriors copies found in the Mods folder and left unloaded.</summary>
        public static int ExteriorsCopies;

        /// <summary>True when this file is the original Fixed Dungeon Exteriors package.</summary>
        public static bool IsExteriorsFile(string path)
        {
            string name = Path.GetFileName(path);
            return string.Equals(name, "fixed dungeon exteriors.dfmod", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>True when this loaded mod is Fixed Dungeon Exteriors, by its GUID.</summary>
        public static bool IsExteriorsMod(string guid)
        {
            return string.Equals(guid, ExteriorsGuid, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>The add-on switch, unless this run was started with -exteriors or -exteriors off.</summary>
        public static bool FixedDungeonExteriorsWanted()
        {
            return SwitchOrSetting("-exteriors", DaggerfallUnity.Settings.FixedDungeonExteriors);
        }

        /// <summary>Crops, then dungeon exteriors. The exteriors pack is last so it keeps a shared dungeon file.</summary>
        static void AddLatePacks(List<string> wanted)
        {
            // Reason: DET first. Harvestable Crops then keeps archive 301. DET keeps archive 10035.
            AddCropPacks(wanted);
            // Reason: the combat handler before the widget, so a hit can move the shield. Exteriors stay last.
            if (ShieldWidgetWanted())
            {
                AddNamed(wanted, ShieldFolder, "vanilla combat event handler");
                AddNamed(wanted, ShieldFolder, "shield widget");
            }
            // Reason: wall pictures for ordinary dungeons. It does not replace a location file. Exteriors stay last.
            if (DungeonVarietyWanted())
                AddNamed(wanted, VarietyFolder, "daggerfall dungeon variety");
            if (FixedDungeonExteriorsWanted())
                AddNamed(wanted, ExteriorsFolder, "fixed dungeon exteriors");
        }
    }
}
