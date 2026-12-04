// Living World - the faction catalog. Native faction names stay available. The pack does not invent a rumor,
// write a deed, or place an agent in town.
using System;
using System.Reflection;
using UnityEngine;
using DaggerfallWorkshop.Game;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static class LivingFactions
    {
        static readonly string[] zeros =
        {
            "activityFrequency", "visibleActivity", "secretActivity", "maximumRegionalActivities",
            "maximumVisibleScenes", "templeActivity", "knightActivity", "guildActivity",
            "underworldActivity", "supernaturalActivity", "rumorFrequency"
        };

        static bool logged;

        /// <summary>Called after every mod has started.</summary>
        public static void TakeOver()
        {
            Type type = Find("WaysideFactionsMod.WaysideFactions");
            object mod = Instance(type);
            if (mod == null)
            {
                if (!logged)
                {
                    logged = true;
                    Debug.Log("Living Factions: the faction catalog is not loaded.");
                }
                return;
            }
            // Reason: new activity, a visible scene, and a rumor all stop when these are zero.
            for (int i = 0; i < zeros.Length; i++)
                SetInt(type, zeros[i], mod, 0);
            Set(type, "useOptionalScenery", mod, false);
            if (logged)
                return;
            logged = true;
            Debug.Log("Living Factions: the catalog stays. No agents and no invented rumors. " + Status());
        }

        /// <summary>Whether the gates are shut, and how many native factions this region can name.</summary>
        public static string Status()
        {
            Type type = Find("WaysideFactionsMod.WaysideFactions");
            object mod = Instance(type);
            if (mod == null)
                return "missing";
            return "frequency=" + Int(type, "activityFrequency", mod)
                + " visible=" + Int(type, "visibleActivity", mod)
                + " rumors=" + Int(type, "rumorFrequency", mod)
                + " scenes=" + Int(type, "maximumVisibleScenes", mod)
                + " catalog=" + CatalogCount();
        }

        static int CatalogCount()
        {
            GameManager game = GameManager.Instance;
            if (game == null || game.PlayerGPS == null || !game.PlayerGPS.HasCurrentLocation)
                return -1;
            Type type = Find("WaysideFactionsMod.FactionCatalog");
            if (type == null)
                return -1;
            MethodInfo method = type.GetMethod("GetActivatableFactions", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            if (method == null)
                return -1;
            try
            {
                object value = method.Invoke(null, new object[] { game.PlayerGPS.CurrentRegionIndex });
                if (value == null)
                    return -1;
                PropertyInfo count = value.GetType().GetProperty("Count");
                if (count == null)
                    return -1;
                object n = count.GetValue(value, null);
                return n is int ? (int)n : -1;
            }
            catch (Exception)
            {
                return -1;
            }
        }

        static object Instance(Type type)
        {
            if (type == null)
                return null;
            PropertyInfo property = type.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
            return property != null ? property.GetValue(null, null) : null;
        }

        static void Set(Type type, string name, object target, bool value)
        {
            FieldInfo field = type.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (field != null && field.FieldType == typeof(bool))
                field.SetValue(target, value);
        }

        static void SetInt(Type type, string name, object target, int value)
        {
            FieldInfo field = type.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (field != null && field.FieldType == typeof(int))
                field.SetValue(target, value);
        }

        static int Int(Type type, string name, object target)
        {
            FieldInfo field = type.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (field == null)
                return -1;
            object value = field.GetValue(target);
            return value is int ? (int)value : -1;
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
