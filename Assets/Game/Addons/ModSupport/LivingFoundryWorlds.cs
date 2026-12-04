// Living World - the realm lands. The pack is data. Our code asks the realm engine to read its catalog
// so a missing world is seen at startup, not only when someone tries to enter.
using System;
using System.Reflection;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static class LivingFoundryWorlds
    {
        static bool logged;

        /// <summary>Called after every mod has started. The catalog read is theirs; this only asks and records the answer.</summary>
        public static void TakeOver()
        {
            if (logged)
                return;
            Type type = Find("WaysideArchitectureFoundryMod.WaysideArchitectureFoundry");
            if (type == null)
            {
                Debug.Log("Living Foundry Worlds: the realm engine is not loaded.");
                return;
            }
            MethodInfo command = type.GetMethod("Command", BindingFlags.NonPublic | BindingFlags.Static);
            if (command == null)
            {
                Debug.Log("Living Foundry Worlds: the realm engine has no list command.");
                return;
            }
            object answer = command.Invoke(null, new object[] { new string[] { "list" } });
            string text = answer as string;
            logged = true;
            if (string.IsNullOrEmpty(text) || text.IndexOf("No Foundry worlds", StringComparison.Ordinal) >= 0)
                Debug.Log("Living Foundry Worlds: the realm lands did not answer. " + text);
            else
                Debug.Log("Living Foundry Worlds: the realm lands answer.\n" + text);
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
