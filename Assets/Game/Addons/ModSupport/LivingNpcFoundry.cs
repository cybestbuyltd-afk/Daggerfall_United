// Living World - the appearance library. Other packs may ask it for a look. It does not place people,
// and the town's own residents stay ours.
using System;
using System.Reflection;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static class LivingNpcFoundry
    {
        static bool logged;

        /// <summary>Called after every mod has started.</summary>
        public static void TakeOver()
        {
            string status = Status();
            if (status == "missing")
            {
                if (!logged)
                {
                    logged = true;
                    Debug.Log("Living NPC Foundry: the appearance library is not loaded.");
                }
                return;
            }
            if (logged)
                return;
            logged = true;
            Debug.Log("Living NPC Foundry: appearance library only. It does not place people. " + status);
        }

        /// <summary>Whether the library is up, and that no foundry person is standing in the town.</summary>
        public static string Status()
        {
            Type type = Find("WaysideLifeNPCFoundryMod.WaysideLifeNPCFoundry");
            if (type == null)
                return "missing";
            PropertyInfo instance = type.GetProperty("Instance", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            object foundry = instance != null ? instance.GetValue(null, null) : null;
            if (foundry == null)
                return "missing";
            MethodInfo status = type.GetMethod("Status", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
            object text = status != null ? status.Invoke(foundry, null) : null;
            return text != null ? Flatten(text.ToString()) : "missing";
        }

        static string Flatten(string text)
        {
            if (string.IsNullOrEmpty(text))
                return "";
            return text.Replace("\r", " ").Replace("\n", " ");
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
