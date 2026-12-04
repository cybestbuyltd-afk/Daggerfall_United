// Living World - wilderness props. Rocks and deadwood go up outside a town. A town is left clear.
using System;
using System.Reflection;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static class LivingScenery
    {
        static bool logged;

        /// <summary>Called after every mod has started.</summary>
        public static void TakeOver()
        {
            if (Find("WaysideSceneryMod.WaysideScenery") == null)
            {
                if (!logged)
                {
                    logged = true;
                    Debug.Log("Living Scenery: the wilderness props are not loaded.");
                }
                return;
            }
            if (logged)
                return;
            logged = true;
            Debug.Log("Living Scenery: rocks and deadwood dress the wilderness. A town is left clear.");
        }

        /// <summary>Their own status line, or why it could not be read.</summary>
        public static string Status()
        {
            Type type = Find("WaysideSceneryMod.WaysideScenery");
            object mod = type != null ? Field(type, "instance", null) : null;
            if (mod == null)
                return "missing";
            MethodInfo method = type.GetMethod("RuntimeStatus", BindingFlags.Public | BindingFlags.Instance);
            if (method == null)
                return "no status";
            object text = method.Invoke(mod, null);
            return text != null ? text.ToString() : "empty";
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
