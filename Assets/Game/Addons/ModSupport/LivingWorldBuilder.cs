// Living World - builder catalog. The catalog stays in memory. F8 and F9 stay ours, and nothing is placed in town.
using System;
using System.Reflection;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static class LivingWorldBuilder
    {
        static bool logged;

        /// <summary>Called after every mod has started.</summary>
        public static void TakeOver()
        {
            Type type = Find("WaysideWorldBuilderMod.WaysideWorldBuilder");
            object mod = Instance(type);
            if (mod == null)
            {
                if (!logged)
                {
                    logged = true;
                    Debug.Log("Living World Builder: the builder catalog is not loaded.");
                }
                return;
            }
            // Reason: Update reads the toggle key only while Enabled is true. None is not F8 or F9.
            SetBool(type, "Enabled", mod, false);
            object prefs = Property(type, "Preferences", mod);
            if (prefs != null)
            {
                SetKey(prefs, "ToggleBuilderKey");
                SetKey(prefs, "TestModeKey");
            }
            Shut(Property(type, "BuilderUI", mod));
            Shut(Property(type, "Construction", mod));
            if (logged)
                return;
            logged = true;
            Debug.Log("Living World Builder: catalog only. F8 and F9 stay ours. " + Status());
        }

        /// <summary>Whether the builder can open, which keys it watches, and how many objects it has placed.</summary>
        public static string Status()
        {
            Type type = Find("WaysideWorldBuilderMod.WaysideWorldBuilder");
            object mod = Instance(type);
            if (mod == null)
                return "missing";
            object prefs = Property(type, "Preferences", mod);
            object ui = Property(type, "BuilderUI", mod);
            object construction = Property(type, "Construction", mod);
            return "open=" + Bool(type, "Enabled", mod)
                + " toggle=" + Key(prefs, "ToggleBuilderKey")
                + " test=" + Key(prefs, "TestModeKey")
                + " ui=" + Bool(ui != null ? ui.GetType() : null, "IsOpen", ui)
                + " live=" + Live(construction);
        }

        static int Live(object construction)
        {
            if (construction == null)
                return -1;
            MethodInfo method = construction.GetType().GetMethod("GetCurrentLocationObjects", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
            if (method == null)
                return -1;
            try
            {
                object list = method.Invoke(construction, null);
                if (list == null)
                    return -1;
                PropertyInfo count = list.GetType().GetProperty("Count");
                if (count == null)
                    return -1;
                object n = count.GetValue(list, null);
                return n is int ? (int)n : -1;
            }
            catch (Exception)
            {
                return -1;
            }
        }

        static void Shut(object behaviour)
        {
            Behaviour part = behaviour as Behaviour;
            if (part != null)
                part.enabled = false;
        }

        static void SetKey(object prefs, string name)
        {
            FieldInfo field = prefs.GetType().GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (field != null)
                field.SetValue(prefs, KeyCode.None);
        }

        static string Key(object prefs, string name)
        {
            if (prefs == null)
                return "missing";
            FieldInfo field = prefs.GetType().GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            object value = field != null ? field.GetValue(prefs) : null;
            return value != null ? value.ToString() : "missing";
        }

        static object Instance(Type type)
        {
            if (type == null)
                return null;
            PropertyInfo property = type.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
            return property != null ? property.GetValue(null, null) : null;
        }

        static void SetBool(Type type, string name, object target, bool value)
        {
            FieldInfo backing = type.GetField("<" + name + ">k__BackingField", BindingFlags.NonPublic | BindingFlags.Instance);
            if (backing != null && backing.FieldType == typeof(bool))
            {
                backing.SetValue(target, value);
                return;
            }
            PropertyInfo property = type.GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (property != null && property.CanWrite && property.PropertyType == typeof(bool))
                property.SetValue(target, value, null);
        }

        static bool Bool(Type type, string name, object target)
        {
            if (type == null || target == null)
                return false;
            object value = Property(type, name, target);
            return value is bool && (bool)value;
        }

        static object Property(Type type, string name, object target)
        {
            if (type == null)
                return null;
            PropertyInfo property = type.GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (property == null)
                return null;
            try { return property.GetValue(target, null); }
            catch (Exception) { return null; }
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
