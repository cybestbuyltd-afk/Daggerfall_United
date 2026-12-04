// Living World - the history book. Its generated tales stay out of talk, and it does not
// place a lair in a dungeon for a fight that did not happen.
using System;
using System.Reflection;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static class LivingLegends
    {
        const int RumourId = -7603;
        static bool logged;

        /// <summary>Called after every mod has started. Their settings load first, so this has the last word.</summary>
        public static void TakeOver()
        {
            Type type = Find("WaysideLegendsMod.WaysideLegends");
            if (type == null)
            {
                if (!logged)
                {
                    logged = true;
                    Debug.Log("Living Legends: the history book is not loaded.");
                }
                return;
            }
            object book = Field(type, "instance", null);
            bool held = false;
            if (book != null)
            {
                // Reason: a tale that was not lived must not be spoken as news, or placed as a lair.
                held = Set(type, "nativeNews", book, false) && Set(type, "legendaryLairs", book, false);
                ClearRumours();
            }
            if (logged)
                return;
            logged = true;
            Debug.Log(held
                ? "Living Legends: the history book is loaded. It does not write into talk, and it does not place lairs."
                : "Living Legends: the book is loaded, but its talk and lairs could not be held.");
        }

        static void ClearRumours()
        {
            Type type = Find("WaysideCommon.WaysideNativeRumors");
            if (type == null)
                return;
            MethodInfo[] methods = type.GetMethods(BindingFlags.Public | BindingFlags.Static);
            for (int i = 0; i < methods.Length; i++)
            {
                if (methods[i].Name != "Replace" || methods[i].GetParameters().Length != 3)
                    continue;
                methods[i].Invoke(null, new object[] { RumourId, null, 7 });
                return;
            }
        }

        static bool Set(Type type, string name, object target, bool value)
        {
            FieldInfo info = type.GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
            if (info == null)
                return false;
            info.SetValue(target, value);
            return true;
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
