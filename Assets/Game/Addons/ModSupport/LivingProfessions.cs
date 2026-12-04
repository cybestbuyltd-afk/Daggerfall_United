// Living World - the profession catalog. The pack can describe a job. It does not send its own workers,
// thieves, or work yards into the town. The people already have their work.
using System;
using System.Reflection;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static class LivingProfessions
    {
        static bool logged;

        /// <summary>Called after every mod has started.</summary>
        public static void TakeOver()
        {
            Type type = Find("WaysideProfessionsMod.WaysideProfessions");
            object mod = Instance(type);
            if (mod == null)
            {
                if (!logged)
                {
                    logged = true;
                    Debug.Log("Living Professions: the profession catalog is not loaded.");
                }
                return;
            }
            // Reason: every spawn path checks these before it places a worker, a thief, or a yard.
            Set(type, "enableProfessions", mod, false);
            Set(type, "enableLawfulProfessions", mod, false);
            Set(type, "enableExteriorProfessions", mod, false);
            Set(type, "enableThieving", mod, false);
            Set(type, "enableBrotherhood", mod, false);
            Set(type, "enableIndoorBurglary", mod, false);
            Set(type, "ensureMinimumTownWorkerPresence", mod, false);
            SetInt(type, "lawfulEncounterFrequencyPercent", mod, 0);
            SetInt(type, "encounterFrequencyPercent", mod, 0);
            SetInt(type, "exteriorEncounterFrequencyPercent", mod, 0);
            MethodInfo clear = type.GetMethod("ClearScene", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (clear != null)
                clear.Invoke(mod, null);
            if (logged)
                return;
            logged = true;
            Debug.Log("Living Professions: the catalog stays. No workers are sent out. " + Status());
        }

        /// <summary>Whether the pack is allowed to place anyone, and how many scenes are live.</summary>
        public static string Status()
        {
            Type type = Find("WaysideProfessionsMod.WaysideProfessions");
            object mod = Instance(type);
            if (mod == null)
                return "missing";
            object scenes = Field(type, "activeProfessionScenes", mod);
            int count = -1;
            if (scenes != null)
            {
                PropertyInfo n = scenes.GetType().GetProperty("Count");
                if (n != null)
                {
                    object value = n.GetValue(scenes, null);
                    if (value is int)
                        count = (int)value;
                }
            }
            bool enabled = Bool(type, "enableProfessions", mod);
            return "enabled=" + enabled + " scenes=" + count;
        }

        static object Instance(Type type)
        {
            if (type == null)
                return null;
            PropertyInfo property = type.GetProperty("Instance", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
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
