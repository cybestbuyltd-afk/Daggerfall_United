// Living World - the mesh library. The pack stays loaded because the meshes live in it. Our code is the
// only door that places one, and it will not drop a building, castle, site or interior into a town.
using System;
using System.Collections;
using System.Reflection;
using DaggerfallWorkshop.Game;
using UnityEngine;
using Wenzil.Console;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static class LivingForge
    {
        const string Title = "Wayside Asset Forge";
        // Reason: these are whole buildings. Placing one in a town would stand a second town beside NPC Minds.
        static readonly string[] TownPieces = { "buildings", "castles", "castle_kit", "interiors", "sites", "realm_wilderness" };

        static ConsoleCommandCallback theirs;
        static Type catalog;
        static bool probed;

        /// <summary>Called after every mod has started, so this replaces the pack's own forge_spawn.</summary>
        public static void TakeOver()
        {
            ConsoleCommand command;
            if (!ConsoleCommandsDatabase.TryGetCommand("forge_spawn", out command))
            {
                if (!probed)
                    Debug.Log("Living Forge: mesh library is not loaded.");
                return;
            }
            // Reason: the pack registers again when the game state changes. Do not save our own command as theirs.
            if (command.callback == (ConsoleCommandCallback)Spawn)
                return;
            theirs = command.callback;
            ConsoleCommandsDatabase.RegisterCommand("forge_spawn",
                "Place a forge prop. A building, castle, site or interior is refused in a town.",
                "forge_spawn <assetName>", Spawn);
            if (probed)
                return;
            probed = true;
            Probe();
        }

        static string Spawn(params string[] args)
        {
            if (theirs == null)
                return "Living Forge: the mesh library is not ready.";
            if (args == null || args.Length == 0 || string.IsNullOrEmpty(args[0]))
                return theirs(args);
            if (InTown() && IsTownPiece(args[0]))
                return "Living Forge: '" + args[0] + "' is a building. Towns and houses stay NPC Minds. The forge supplies props, not a second town.";
            return theirs(args);
        }

        /// <summary>A copy of a named mesh for our own code. Null when the name is unknown or the pack is off. Never a town building.</summary>
        public static GameObject Prop(string assetName, Vector3 position, Quaternion rotation)
        {
            if (string.IsNullOrEmpty(assetName) || IsTownPiece(assetName))
                return null;
            Mod mod = ModManager.Instance != null ? ModManager.Instance.GetMod(Title) : null;
            if (mod == null)
                return null;
            GameObject copy = mod.GetAsset<GameObject>(assetName, true);
            if (copy == null)
                return null;
            copy.transform.SetPositionAndRotation(position, rotation);
            return copy;
        }

        static void Probe()
        {
            Mod mod = ModManager.Instance != null ? ModManager.Instance.GetMod(Title) : null;
            if (mod == null)
            {
                Debug.Log("Living Forge: mesh library mod was not found.");
                return;
            }
            GameObject copy = null;
            try
            {
                copy = mod.GetAsset<GameObject>("prop_well", true);
            }
            catch (Exception ex)
            {
                Debug.Log("Living Forge: could not read prop_well. " + ex.Message);
                return;
            }
            if (copy != null)
                UnityEngine.Object.Destroy(copy);
            bool building = IsTownPiece("df_building_44016");
            bool well = IsTownPiece("prop_well");
            Debug.Log(copy != null
                ? "Living Forge: the mesh library answers through our code (prop_well). A town building is refused (" + building + "); a prop is allowed (" + !well + ")."
                : "Living Forge: the pack is loaded, but prop_well was not in it.");
        }

        static bool InTown()
        {
            GameManager game = GameManager.Instance;
            return game != null && game.PlayerGPS != null && game.PlayerGPS.IsPlayerInLocationRect;
        }

        static bool IsTownPiece(string assetName)
        {
            for (int i = 0; i < TownPieces.Length; i++)
            {
                if (Listed(TownPieces[i], assetName))
                    return true;
            }
            return false;
        }

        static bool Listed(string category, string assetName)
        {
            Type type = Catalog();
            if (type == null)
                return false;
            MethodInfo method = type.GetMethod("GetNamesInCategory", BindingFlags.Public | BindingFlags.Static);
            if (method == null)
                return false;
            IEnumerable names = method.Invoke(null, new object[] { category }) as IEnumerable;
            if (names == null)
                return false;
            foreach (object name in names)
            {
                if (string.Equals(name as string, assetName, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        static Type Catalog()
        {
            if (catalog != null)
                return catalog;
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                Type type = assemblies[i].GetType("WaysideAssetForge.WaysideAssetForgeCatalog", false);
                if (type != null)
                    return catalog = type;
            }
            return null;
        }
    }
}
