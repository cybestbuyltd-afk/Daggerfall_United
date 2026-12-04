// Living World - the faction catalog. The pack does not place its own agents or send its own rumors. Its book
// of what each kind of faction does in public (Activity) is used instead: the townspeople who really belong to a
// guild, order or temple carry it out (NpcMinds.NpcFactionDay).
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
            Debug.Log("Living Factions: the town's own guild members do what their faction does. No agents are placed. " + Status());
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

        /// <summary>What a faction of this kind does in public, from the pack's book ("" when it cannot be read).</summary>
        public static string Activity(string category, int seed)
        {
            Type type = Find("WaysideFactionsMod.FactionCatalog");
            MethodInfo pick = type != null ? type.GetMethod("PickActivity", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static) : null;
            if (pick == null)
                return "";
            try
            {
                return pick.Invoke(null, new object[] { category, false, false, seed }) as string ?? "";
            }
            catch (Exception)
            {
                return "";
            }
        }

        /// <summary>True when a faction of this kind keeps what it does to itself.</summary>
        public static bool Secret(string category)
        {
            Type type = Find("WaysideFactionsMod.FactionCatalog");
            MethodInfo secret = type != null ? type.GetMethod("IsSecret", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static) : null;
            try
            {
                return secret != null && (bool)secret.Invoke(null, new object[] { category });
            }
            catch (Exception)
            {
                return false;
            }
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
