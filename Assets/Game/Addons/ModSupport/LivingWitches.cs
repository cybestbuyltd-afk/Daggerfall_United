// Living World - coven records. The known covens stay in the book. No witch is sent into town and no rumor is invented.
using System;
using System.Reflection;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static class LivingWitches
    {
        static readonly string[] zeros = { "activityFrequency", "roamingWitches", "ritualActivity", "visibleWitches", "rumorFrequency" };

        static bool logged;

        /// <summary>Called after every mod has started.</summary>
        public static void TakeOver()
        {
            Type type = Find("WaysideWitchesMod.WaysideWitches");
            object mod = Instance(type);
            if (mod == null)
            {
                if (!logged)
                {
                    logged = true;
                    Debug.Log("Living Witches: the coven records are not loaded.");
                }
                return;
            }
            // Reason: a new episode is refused when the frequency or the roaming chance is zero.
            for (int i = 0; i < zeros.Length; i++)
                SetInt(type, zeros[i], mod, 0);
            Set(type, "revealCovenInRumors", mod, false);
            Set(type, "useOptionalScenery", mod, false);
            if (logged)
                return;
            logged = true;
            Debug.Log("Living Witches: coven records only. No witch is sent out. " + Status());
        }

        /// <summary>Whether an episode can start, and how many covens the region knows.</summary>
        public static string Status()
        {
            Type type = Find("WaysideWitchesMod.WaysideWitches");
            object mod = Instance(type);
            if (mod == null)
                return "missing";
            return "frequency=" + Int(type, "activityFrequency", mod)
                + " roaming=" + Int(type, "roamingWitches", mod)
                + " rumors=" + Int(type, "rumorFrequency", mod)
                + " covens=" + ListCount(type, "CurrentCovens", mod)
                + " live=" + ListCount(type, "CurrentRegionActivities", mod);
        }

        static int ListCount(Type type, string name, object target)
        {
            MethodInfo method = type.GetMethod(name, BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
            if (method == null)
                return -1;
            try
            {
                object value = method.Invoke(target, null);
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
