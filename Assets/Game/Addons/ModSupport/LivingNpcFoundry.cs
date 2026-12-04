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
            Debug.Log("Living NPC Foundry: it places nobody. Its character sheet gives the town's own people a habit, tastes, a god and a saying. " + status);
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

        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;

        /// <summary>One of the pack's word lists for a character sheet: "Quirks", "Likes" or "Dislikes".</summary>
        public static string[] Pool(string name)
        {
            Type type = Find("WaysideLifeNPCFoundryMod.FoundryPersonality");
            FieldInfo field = type != null ? type.GetField(name, Any) : null;
            return field != null ? field.GetValue(null) as string[] : null;
        }

        /// <summary>The pack's sayings for one kind of person ("bold", "kindly", "steady" ...).</summary>
        public static string[] Sayings(string kind)
        {
            Type type = Find("WaysideLifeNPCFoundryMod.FoundryPersonality");
            FieldInfo field = type != null ? type.GetField("Catchphrases", Any) : null;
            System.Collections.IDictionary all = field != null ? field.GetValue(null) as System.Collections.IDictionary : null;
            if (all == null)
                return null;
            return (all.Contains(kind) ? all[kind] : all.Contains("steady") ? all["steady"] : null) as string[];
        }

        /// <summary>The gods the pack gives to people of this race ("Nord", "DarkElf"; anyone else keeps the Divines).</summary>
        public static string[] Gods(string race)
        {
            Type type = Find("WaysideLifeNPCFoundryMod.FoundryPersonality");
            MethodInfo method = type != null ? type.GetMethod("DeitiesFor", Any) : null;
            try
            {
                return method != null ? method.Invoke(null, new object[] { race ?? "" }) as string[] : null;
            }
            catch (Exception)
            {
                return null;
            }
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
