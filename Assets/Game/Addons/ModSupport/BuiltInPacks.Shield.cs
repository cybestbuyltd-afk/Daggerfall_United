// Reason: Shield Widget draws the shield you are holding on the view. The combat handler
// travels with it so a hit can move that picture. It does not replace the weapon.
using System;
using System.IO;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static partial class BuiltInPacks
    {
        public const string ShieldFolder = "ShieldWidget";

        /// <summary>ModInfo.GUID of Shield Widget. A standalone copy is recognised by this, whatever its file name.</summary>
        public const string ShieldGuid = "e59d8114-e9a2-4e8e-84e8-4666475dbb9f";

        /// <summary>ModInfo.GUID of Vanilla Combat Event Handler. It is part of the shield feature.</summary>
        public const string ShieldCombatGuid = "fb086c76-38e7-4d83-91dc-f29e6f1bb17e";

        /// <summary>Standalone Shield Widget or combat-handler copies found in the Mods folder and left unloaded.</summary>
        public static int ShieldCopies;

        /// <summary>True when this file is Shield Widget or the combat handler that travels with it.</summary>
        public static bool IsShieldFile(string path)
        {
            string name = Path.GetFileName(path);
            return string.Equals(name, "shield widget.dfmod", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "vanilla combat event handler.dfmod", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>True when this loaded mod is Shield Widget or its combat handler, by GUID.</summary>
        public static bool IsShieldMod(string guid)
        {
            return string.Equals(guid, ShieldGuid, StringComparison.OrdinalIgnoreCase)
                || string.Equals(guid, ShieldCombatGuid, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>The add-on switch, unless this run was started with -shield or -shield off.</summary>
        public static bool ShieldWidgetWanted()
        {
            return SwitchOrSetting("-shield", DaggerfallUnity.Settings.ShieldWidget);
        }
    }
}
