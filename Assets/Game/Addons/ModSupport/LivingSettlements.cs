// Living World - the settlement catalog. Classic town layouts stay. A randomized world is not written over them,
// and building variants are not applied on top.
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
                ? "Living Settlements: the catalog is loaded. Classic town layouts stay."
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
            // Reason: the street pass removes loose dressing even when layouts are left alone. 100 keeps every piece.
            bool held = Set(current.GetType(), "Enabled", current, false);
            held = SetInt(current.GetType(), "StreetClutterPercent", current, 100) && held;
            held = SetInt(pass, "TavernClutterPercent", null, 100) && held;
            return held;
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
