// NPC Minds - the "Where am I? / Where is the nearest" list of Wayside Directions is a topic you pick.
// Its own key (R) opened the list on top of any talk, so the letter never reached the line being typed.
// The key is switched off here, and the same list is opened from "Where is - Places nearby..." in the topics.
using System;
using System.Reflection;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcTalkKeys
    {
        const BindingFlags AnyStatic = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;

        static bool hooked;
        static bool missing;
        static MethodInfo openList;

        /// <summary>True when the places list exists in this game, so the topic can be offered.</summary>
        public static bool HasPlaces
        {
            get
            {
                Find();
                return openList != null;
            }
        }

        /// <summary>Opens the list of regional places, as the topic "Where is - Places nearby...".</summary>
        public static void AskPlaces()
        {
            Find();
            if (openList == null)
            {
                NpcHud.Say("Nobody here keeps a list of places.");
                return;
            }
            try { openList.Invoke(null, null); }
            catch (Exception ex)
            {
                Exception inner = ex.InnerException != null ? ex.InnerException : ex;
                Debug.LogWarning("NPC Minds talk keys: " + inner.Message);
            }
        }

        static Type Find(string name)
        {
            Assembly[] loaded = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < loaded.Length; i++)
            {
                Type t = loaded[i].GetType(name);
                if (t != null)
                    return t;
            }
            return null;
        }

        static void Find()
        {
            if (openList != null)
                return;
            Type window = Find("WaysideDirections.WaysideDirectionsTalkWindow");
            if (window != null)
                openList = window.GetMethod("OpenRegionalPlacePicker", AnyStatic);
        }

        public static void Hook()
        {
            if (hooked || missing)
                return;
            try
            {
                Type mod = Find("WaysideDirections.WaysideDirections");
                if (mod == null)
                    return;
                Type harmonyTy = Find("HarmonyLib.Harmony");
                Type methodTy = Find("HarmonyLib.HarmonyMethod");
                if (harmonyTy == null || methodTy == null)
                {
                    missing = true;
                    Debug.LogWarning("NPC Minds talk keys: Harmony is not loaded.");
                    return;
                }
                object harmony = Activator.CreateInstance(harmonyTy, new object[] { "npcminds.talkkeys" });
                MethodInfo patch = null;
                MethodInfo[] methods = harmonyTy.GetMethods(BindingFlags.Public | BindingFlags.Instance);
                for (int i = 0; i < methods.Length; i++)
                    if (methods[i].Name == "Patch" && methods[i].GetParameters().Length >= 2)
                    {
                        patch = methods[i];
                        break;
                    }
                if (patch == null)
                    throw new Exception("Harmony.Patch not found");
                MethodInfo prefix = typeof(NpcTalkKeys).GetMethod("NoKey", BindingFlags.Public | BindingFlags.Static);
                // Reason: the key test and "is a key set" both answer no, so R does nothing and no "Press R" hint is shown.
                string[] names = { "RegionalTalkKeyPressed", "get_RegionalTalkHasBinding" };
                int done = 0;
                for (int n = 0; n < names.Length; n++)
                {
                    MethodInfo orig = mod.GetMethod(names[n], AnyStatic);
                    if (orig == null)
                        continue;
                    object harmPre = methodTy.GetConstructor(new Type[] { typeof(MethodInfo) }).Invoke(new object[] { prefix });
                    object[] args = new object[patch.GetParameters().Length];
                    args[0] = orig;
                    args[1] = harmPre;
                    patch.Invoke(harmony, args);
                    done++;
                }
                if (done == 0)
                    throw new Exception("the key test of Wayside Directions was not found");
                hooked = true;
                Debug.Log("NPC Minds talk keys: the R key no longer opens the places list; it is the topic 'Where is - Places nearby'.");
            }
            catch (Exception ex)
            {
                missing = true;
                Exception inner = ex.InnerException != null ? ex.InnerException : ex;
                Debug.LogWarning("NPC Minds talk keys: " + inner.Message);
            }
        }

        // Reason: Harmony prefix. The answer is "no" and the mod's own test is skipped.
        public static bool NoKey(ref bool __result)
        {
            __result = false;
            return false;
        }
    }
}
