// Living World - bloodline records. The family book stays. No prowler, lair, or extra resident is placed in town.
using System;
using System.Reflection;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static class LivingNightstalkers
    {
        static readonly string[] closed = { "enableCityStalkers", "nightProwlers", "dawnRetreat", "useOptionalScenery", "vampireSprites" };

        static readonly string[] zeros =
        {
            "encounterFrequency", "maximumPersistentStalkers", "maximumVisibleStalkers", "ambushChance",
            "rumorFrequency", "prowlerFrequency", "turnChance", "nightlyFeedingPressure", "ancientChance"
        };

        static bool logged;

        /// <summary>Called after every mod has started.</summary>
        public static void TakeOver()
        {
            Type type = Find("WaysideNightstalkersMod.WaysideNightstalkers");
            object mod = Instance(type);
            if (mod == null)
            {
                if (!logged)
                {
                    logged = true;
                    Debug.Log("Living Nightstalkers: the bloodline records are not loaded.");
                }
                return;
            }
            // Reason: the town roll, the prowler, and the rumour all read these. The family book does not.
            for (int i = 0; i < closed.Length; i++)
                Set(type, closed[i], mod, false);
            for (int i = 0; i < zeros.Length; i++)
                SetInt(type, zeros[i], mod, 0);
            SetFloat(type, "nextLairPresenceAttempt", mod, 1000000000f);
            HoldOthers(mod);
            if (logged)
                return;
            logged = true;
            Debug.Log("Living Nightstalkers: bloodlines only. No prowler is sent out. " + Status());
        }

        /// <summary>Whether a prowler can appear, and how many bloodlines are written.</summary>
        public static string Status()
        {
            Type type = Find("WaysideNightstalkersMod.WaysideNightstalkers");
            object mod = Instance(type);
            if (mod == null)
                return "missing";
            return "city=" + Bool(type, "enableCityStalkers", mod)
                + " prowlers=" + Bool(type, "nightProwlers", mod)
                + " rumors=" + Int(type, "rumorFrequency", mod)
                + " families=" + Families(mod);
        }

        static int Families(object mod)
        {
            PropertyInfo state = mod.GetType().GetProperty("State", BindingFlags.Public | BindingFlags.Instance);
            object data = state != null ? state.GetValue(mod, null) : null;
            if (data == null)
                return -1;
            object families = null;
            PropertyInfo property = data.GetType().GetProperty("Families", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (property != null)
                families = property.GetValue(data, null);
            if (families == null)
            {
                FieldInfo field = data.GetType().GetField("Families", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (field != null)
                    families = field.GetValue(data);
            }
            if (families == null)
                return -1;
            PropertyInfo count = families.GetType().GetProperty("Count");
            if (count == null)
                return -1;
            object n = count.GetValue(families, null);
            return n is int ? (int)n : -1;
        }

        static void HoldOthers(object mod)
        {
            PropertyInfo gameObject = mod.GetType().GetProperty("gameObject");
            if (gameObject == null)
                return;
            object go = gameObject.GetValue(mod, null);
            if (go == null)
                return;
            MethodInfo get = go.GetType().GetMethod("GetComponents", new Type[] { typeof(Type) });
            if (get == null)
                return;
            MonoBehaviour[] parts = get.Invoke(go, new object[] { typeof(MonoBehaviour) }) as MonoBehaviour[];
            if (parts == null)
                return;
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i] == null || parts[i].GetType().Name == "WaysideNightstalkers")
                    continue;
                parts[i].enabled = false;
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

        static void SetFloat(Type type, string name, object target, float value)
        {
            FieldInfo field = type.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (field != null && field.FieldType == typeof(float))
                field.SetValue(target, value);
        }

        static bool Bool(Type type, string name, object target)
        {
            object value = Field(type, name, target);
            return value is bool && (bool)value;
        }

        static int Int(Type type, string name, object target)
        {
            object value = Field(type, name, target);
            return value is int ? (int)value : -1;
        }

        static object Field(Type type, string name, object target)
        {
            FieldInfo field = type.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            return field != null ? field.GetValue(target) : null;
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
