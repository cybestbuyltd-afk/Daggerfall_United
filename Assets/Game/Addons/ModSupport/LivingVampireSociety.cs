// Living World - vampire family records. The book of bloodlines can be written for the region the player
// is in. It does not place a vampire in the town.
using System;
using System.Reflection;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static class LivingVampireSociety
    {
        static bool logged;

        /// <summary>Called after every mod has started.</summary>
        public static void TakeOver()
        {
            if (Find("WaysideVampireSocietyMod.WaysideVampireSociety") == null)
            {
                if (!logged)
                {
                    logged = true;
                    Debug.Log("Living Vampire Society: the family records are not loaded.");
                }
                return;
            }
            if (logged)
                return;
            logged = true;
            Debug.Log("Living Vampire Society: family records only. No vampire is placed. " + Status());
        }

        /// <summary>How many bloodlines are written down, and that placement stays off.</summary>
        public static string Status()
        {
            Type type = Find("WaysideVampireSocietyMod.WaysideVampireSociety");
            object mod = Instance(type);
            if (mod == null)
                return "missing";
            return "enabled=" + Bool(type, "enabled", mod) + " families=" + Families(type, mod);
        }

        static int Families(Type type, object mod)
        {
            object state = Field(type, "state", mod);
            if (state == null)
                return -1;
            object families = Member(state, "Families");
            if (families == null)
                return -1;
            PropertyInfo count = families.GetType().GetProperty("Count");
            if (count == null)
                return -1;
            object n = count.GetValue(families, null);
            return n is int ? (int)n : -1;
        }

        static object Instance(Type type)
        {
            if (type == null)
                return null;
            PropertyInfo property = type.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
            return property != null ? property.GetValue(null, null) : null;
        }

        static object Member(object target, string name)
        {
            Type type = target.GetType();
            PropertyInfo property = type.GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (property != null)
                return property.GetValue(target, null);
            FieldInfo field = type.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            return field != null ? field.GetValue(target) : null;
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
