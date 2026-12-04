// Living World - realm moods. The pack paints fog and particles only after a realm is entered.
// Our code checks that the Iliac Bay is left alone, and that every catalogued realm has a mood.
using System;
using System.Collections;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static class LivingFoundryAtmospheres
    {
        static bool logged;

        /// <summary>Called after the realm catalog has been read. Their mood table is the source; this only checks it.</summary>
        public static void TakeOver()
        {
            if (logged)
                return;
            Type atmospheres = Find("WaysideFoundryAtmospheresMod.WaysideFoundryAtmospheres");
            Type profiles = Find("WaysideFoundryAtmospheresMod.FoundryAtmosphereProfiles");
            Type engine = Find("WaysideArchitectureFoundryMod.WaysideArchitectureFoundry");
            if (atmospheres == null || profiles == null || engine == null)
            {
                Debug.Log("Living Foundry Atmospheres: the realm mood is not loaded.");
                return;
            }
            MethodInfo status = atmospheres.GetMethod("Command", BindingFlags.NonPublic | BindingFlags.Static);
            object engineObject = Field(engine, "instance", null);
            object catalog = engineObject != null ? Field(engine, "catalog", engineObject) : null;
            if (status == null || !(catalog is IEnumerable))
            {
                Debug.Log("Living Foundry Atmospheres: the mood table could not be read.");
                return;
            }
            string state = status.Invoke(null, new object[] { new string[0] }) as string;
            bool idle = state != null && state.IndexOf("inactive", StringComparison.Ordinal) >= 0;
            object table = profiles.GetField("moods", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
            IDictionary moods = table as IDictionary;
            int worlds = 0;
            int matched = 0;
            StringBuilder missing = new StringBuilder();
            foreach (object row in (IEnumerable)catalog)
            {
                object entry = row != null ? Field(row.GetType(), "entry", row) : null;
                string worldId = entry != null ? entry.GetType().GetField("worldId", BindingFlags.Public | BindingFlags.Instance).GetValue(entry) as string : null;
                worlds++;
                string mood = MoodFor(moods, worldId);
                if (mood != null)
                    matched++;
                else
                    missing.Append(missing.Length == 0 ? "" : ", ").Append(string.IsNullOrEmpty(worldId) ? "(unnamed)" : worldId);
            }
            logged = true;
            if (idle && worlds > 0 && matched == worlds)
                Debug.Log("Living Foundry Atmospheres: idle outside a realm. " + matched + " realm moods match the catalog.");
            else
                Debug.Log("Living Foundry Atmospheres: idle=" + idle + " moods=" + matched + "/" + worlds + (missing.Length > 0 ? " missing " + missing : "") + ".");
        }

        // Reason: the catalog row does not store the realm type. The world id does, as in wf-abyssalocean-...
        static string MoodFor(IDictionary moods, string worldId)
        {
            if (moods == null || string.IsNullOrEmpty(worldId))
                return null;
            foreach (object key in moods.Keys)
            {
                string name = key as string;
                if (!string.IsNullOrEmpty(name) && worldId.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0)
                    return name;
            }
            return null;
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
