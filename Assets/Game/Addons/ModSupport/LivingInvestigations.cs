// Living World - evidence records. A case opens only when another pack hands over something that happened. Nothing here invents one.
using System;
using System.Reflection;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static class LivingInvestigations
    {
        static bool logged;

        /// <summary>Called after every mod has started.</summary>
        public static void TakeOver()
        {
            Type type = Find("WaysideInvestigationsMod.WaysideInvestigations");
            object mod = Instance(type);
            if (mod == null)
            {
                if (!logged)
                {
                    logged = true;
                    Debug.Log("Living Investigations: the evidence records are not loaded.");
                }
                return;
            }
            // Reason: RecordEvidence and ExposeSubject both return at once when this is false, so no case and no legend are written.
            Set(type, "enabled", mod, false);
            if (logged)
                return;
            logged = true;
            Debug.Log("Living Investigations: evidence records only. No case is opened. " + Status());
        }

        /// <summary>Whether the book will accept a case, and how many it already holds.</summary>
        public static string Status()
        {
            Type type = Find("WaysideInvestigationsMod.WaysideInvestigations");
            object mod = Instance(type);
            if (mod == null)
                return "missing";
            object state = Property(type, "State", mod);
            return "open=" + Bool(type, "enabled", mod)
                + " cases=" + Count(state, "Cases")
                + " evidence=" + Count(state, "Evidence");
        }

        static int Count(object state, string name)
        {
            if (state == null)
                return -1;
            object list = Property(state.GetType(), name, state);
            if (list == null)
                list = Field(state.GetType(), name, state);
            if (list == null)
                return -1;
            PropertyInfo count = list.GetType().GetProperty("Count");
            if (count == null)
                return -1;
            object n = count.GetValue(list, null);
            return n is int ? (int)n : -1;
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

        static bool Bool(Type type, string name, object target)
        {
            object value = Field(type, name, target);
            return value is bool && (bool)value;
        }

        static object Property(Type type, string name, object target)
        {
            PropertyInfo property = type.GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (property == null)
                return null;
            try
            {
                return property.GetValue(target, null);
            }
            catch (Exception)
            {
                return null;
            }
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
