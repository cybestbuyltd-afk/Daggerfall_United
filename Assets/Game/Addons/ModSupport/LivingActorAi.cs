// Living World - shared plans. A brain is attached only when another pack registers an actor. The town's
// own people keep the minds they already have.
using System;
using System.Reflection;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static class LivingActorAi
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
                    Debug.Log("Living Actor AI: the shared plans are not loaded.");
                }
                return;
            }
            if (logged)
                return;
            logged = true;
            Debug.Log("Living Actor AI: no pack places actors, so its brain drives nobody. Its stand-or-run rule decides for the town's own people. " + status);
        }

        /// <summary>Whether any brain has been attached.</summary>
        public static string Status()
        {
            Type type = Find("WaysideLivingActorAI.WaysideLivingActorAI");
            if (type == null)
                return "missing";
            MethodInfo status = type.GetMethod("StatusText", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            if (status == null)
                return "missing";
            object text = status.Invoke(null, null);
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
