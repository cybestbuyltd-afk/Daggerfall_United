// Living World - settlements. Classic town layouts stay: a randomized world is not written over them, and no
// home, shop, tavern, guild hall, temple, farm or manor is rebuilt, because the town's people live and work in
// them. Outside the towns the pack does its work: dungeon and ruin exteriors that look like their names, and graveyards.
using System;
using System.Reflection;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static class LivingSettlements
    {
        static bool logged;

        /// <summary>Called after every mod has started. Their settings load first, so this has the last word.</summary>
        public static void TakeOver()
        {
            Type type = Find("WaysideSettlementsMod.WaysideSettlements");
            object mod = type != null ? Field(type, "instance", null) : null;
            if (mod == null)
            {
                if (!logged)
                {
                    logged = true;
                    Debug.Log("Living Settlements: the settlement catalog is not loaded.");
                }
                return;
            }
            // Reason: randomizing a town moves its buildings. The Iliac Bay towns stay the ones NPC Minds already runs.
            bool held = Set(type, "randomSettlementsEnabled", mod, false);
            held = Set(type, "randomizeExistingSaves", mod, false) && held;
            held = HoldVariants() && held;
            if (logged)
                return;
            logged = true;
            Debug.Log(held
                ? "Living Settlements: classic town layouts and every town building stay; lairs, ruins and graveyards outside get the pack's exteriors."
                : "Living Settlements: the catalog is loaded, but the town layouts could not be held.");
        }

        /// <summary>Their own status, so a test can see that no randomized world is active.</summary>
        public static string Status()
        {
            Type type = Find("WaysideSettlementsMod.WaysideSettlements");
            object mod = type != null ? Field(type, "instance", null) : null;
            if (mod == null)
                return "missing";
            MethodInfo method = type.GetMethod("StatusSummary", BindingFlags.Public | BindingFlags.Instance);
            if (method == null)
                return "no status";
            object text = method.Invoke(mod, null);
            return text != null ? text.ToString().Replace("\r", " ").Replace("\n", " | ") : "empty";
        }

        static bool HoldVariants()
        {
            Type pass = Find("WaysideSettlementsMod.StructureVariantPass");
            if (pass == null)
                return false;
            object current = Member(pass, "Current", null);
            if (current == null)
                return false;
            Type s = current.GetType();
            // Reason: every place a townsperson lives or works in keeps its building; 0 percent means never swapped.
            bool held = true;
            foreach (string town in new[] { "TownHomes", "Shops", "Taverns", "Hovels", "Farms", "Manors", "Castles" })
                held = SetInt(s, town, current, 0) && held;
            foreach (string rebuild in new[] { "RebuildHomes", "RebuildShops", "RebuildTaverns", "RebuildGuildHalls", "RebuildTemples", "AddOns" })
                held = Set(s, rebuild, current, false) && held;
            // Reason: the street pass removes loose dressing even when layouts are left alone. 100 keeps every piece.
            held = SetInt(s, "StreetClutterPercent", current, 100) && held;
            held = SetInt(pass, "TavernClutterPercent", null, 100) && held;
            // The wilds: lairs, ruins and graveyards, and exteriors that look like the dungeon's name.
            // Reason: left on, the pack reads every place of the Iliac Bay at each load (about 100 seconds more).
            // It stays off, and LivingSettlementsWilds turns it on for one nearby dungeon or graveyard at a time.
            held = Set(s, "Enabled", current, false) && held;
            held = Set(s, "Namesake", current, true) && held;
            LivingSettlementsWilds.Hook();
            if (Number(s, "Lairs", current) <= 0) SetInt(s, "Lairs", current, 60);
            if (Number(s, "Graveyards", current) <= 0) SetInt(s, "Graveyards", current, 60);
            if (Number(s, "NamesakePercent", current) <= 0) SetInt(s, "NamesakePercent", current, 100);
            return held;
        }

        static int Number(Type type, string name, object target)
        {
            FieldInfo field = type != null ? type.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static) : null;
            object value = field != null ? field.GetValue(target) : null;
            return value is int ? (int)value : 0;
        }

        /// <summary>What the exterior pass did at the last load: places and blocks swapped, exteriors matched to a name, and what is held at 0.</summary>
        public static string Wilds()
        {
            Type pass = Find("WaysideSettlementsMod.StructureVariantPass");
            object current = pass != null ? Member(pass, "Current", null) : null;
            if (current == null)
                return "missing";
            Type s = current.GetType();
            return LivingSettlementsWilds.Status() + " | whole-world pass=" + Member(s, "Enabled", current) + " lairs=" + Number(s, "Lairs", current) + "% graveyards=" + Number(s, "Graveyards", current) + "% namesake=" + Number(s, "NamesakePercent", current) +
                   "% | town homes=" + Number(s, "TownHomes", current) + " shops=" + Number(s, "Shops", current) + " taverns=" + Number(s, "Taverns", current) + " farms=" + Number(s, "Farms", current) + " castles=" + Number(s, "Castles", current) +
                   " | by name=" + Number(pass, "NamesakeSwaps", null) +
                   " | error=" + Member(pass, "lastError", null);
        }

        static bool SetInt(Type type, string name, object target, int value)
        {
            if (type == null)
                return false;
            FieldInfo field = type.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static);
            if (field == null)
                return false;
            field.SetValue(target, value);
            return true;
        }

        static bool Set(Type type, string name, object target, bool value)
        {
            if (type == null)
                return false;
            FieldInfo field = type.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static);
            if (field != null)
            {
                field.SetValue(target, value);
                return true;
            }
            PropertyInfo property = type.GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static);
            if (property == null || !property.CanWrite)
                return false;
            property.SetValue(target, value, null);
            return true;
        }

        static object Member(Type type, string name, object target)
        {
            FieldInfo field = type.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static);
            if (field != null)
                return field.GetValue(target);
            PropertyInfo property = type.GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static);
            return property != null ? property.GetValue(target, null) : null;
        }

        static object Field(Type type, string name, object target)
        {
            FieldInfo info = type.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static);
            return info != null ? info.GetValue(target) : null;
        }

        static Type Find(string name)
        {
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                Type type = assemblies[i].GetType(name, false);
                if (type != null)
                    return type;
            }
            return null;
        }
    }
}
