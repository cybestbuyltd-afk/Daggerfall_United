// Living World - crime records. The watch can remember a job. It does not send a robber, an assassin,
// or a rumour into town.
using System;
using System.Reflection;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static class LivingNightCrimes
    {
        static readonly string[] closed =
        {
            "enableOperations", "enableRobbers", "enableAssassins", "enableDaytimeOffHoursCriminals",
            "enableActionableCrimeRumors", "enableTipoffGuardJobs", "enableRooftopTraversal"
        };

        static bool logged;

        /// <summary>Called after every mod has started.</summary>
        public static void TakeOver()
        {
            Type type = Find("WaysideNightCrimesMod.WaysideNightCrimes");
            object mod = Instance(type);
            if (mod == null)
            {
                if (!logged)
                {
                    logged = true;
                    Debug.Log("Living Night Crimes: the crime records are not loaded.");
                }
                return;
            }
            // Reason: Update ends any live job and returns before a new one when operations are off.
            for (int i = 0; i < closed.Length; i++)
                Set(type, closed[i], mod, false);
            if (logged)
                return;
            logged = true;
            Debug.Log("Living Night Crimes: records only. No robber is sent out. " + Status());
        }

        /// <summary>Whether a crime can start, and how many are live.</summary>
        public static string Status()
        {
            Type type = Find("WaysideNightCrimesMod.WaysideNightCrimes");
            object mod = Instance(type);
            if (mod == null)
                return "missing";
            return "operations=" + Bool(type, "enableOperations", mod)
                + " rumors=" + Bool(type, "enableActionableCrimeRumors", mod)
                + " live=" + Count(type, "activeOperations", mod);
        }

        static int Count(Type type, string name, object target)
        {
            object value = Field(type, name, target);
            if (value == null)
                return -1;
            PropertyInfo count = value.GetType().GetProperty("Count");
            if (count == null)
                return -1;
            object n = count.GetValue(value, null);
            return n is int ? (int)n : -1;
        }

        static object Instance(Type type)
        {
            if (type == null)
                return null;
            FieldInfo field = type.GetField("instance", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            return field != null ? field.GetValue(null) : null;
        }

        static void Set(Type type, string name, object target, bool value)
        {
            FieldInfo field = type.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (field != null && field.FieldType == typeof(bool))
                field.SetValue(target, value);
        }

        static bool Bool(Type type, string name, object target)
        {
            object value = Field(type, name, target);
            return value is bool && (bool)value;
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
