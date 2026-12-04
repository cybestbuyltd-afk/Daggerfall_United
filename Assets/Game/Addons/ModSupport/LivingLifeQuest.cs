// Living World - quest leads. The pack posts no quest of its own (ours is the one quest and journal system).
// Its idea lives in NPC Minds: what the world did becomes a lead carried by the town's own people (NpcMinds.NpcWorldLeads).
using System;
using System.Reflection;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static class LivingLifeQuest
    {
        static readonly string[] zeros =
        {
            "generationChance", "maxActiveQuests", "politicsWeight", "factionsWeight", "witchWeight",
            "companyWeight", "nightWeight", "hunterWeight", "nightstalkerWeight", "refugeeWeight", "structureSiteTargetChance"
        };

        static bool logged;

        /// <summary>Called after every mod has started.</summary>
        public static void TakeOver()
        {
            Type type = Find("WaysideLifeQuestMod.WaysideLifeQuest");
            object mod = Instance(type);
            if (mod == null)
            {
                if (!logged)
                {
                    logged = true;
                    Debug.Log("Living Life Quest: the quest leads are not loaded.");
                }
                return;
            }
            // Reason: Update returns at once when this is false, so no lead is turned into a DFU quest.
            Set(type, "enabledSystem", mod, false);
            Set(type, "hudNotices", mod, false);
            Set(type, "publishRouteHints", mod, false);
            Set(type, "useDiscoveredStructureSites", mod, false);
            for (int i = 0; i < zeros.Length; i++)
                SetInt(type, zeros[i], mod, 0);
            if (logged)
                return;
            logged = true;
            Debug.Log("Living Life Quest: leads are carried by the town's own people; the pack posts no quest. " + Status());
        }

        /// <summary>Whether a lead can become a quest, and how many leads the book holds.</summary>
        public static string Status()
        {
            Type type = Find("WaysideLifeQuestMod.WaysideLifeQuest");
            object mod = Instance(type);
            if (mod == null)
                return "missing";
            return "posting=" + Bool(type, "enabledSystem", mod)
                + " chance=" + Int(type, "generationChance", mod)
                + " activeCap=" + Int(type, "maxActiveQuests", mod)
                + " leads=" + Threads(type, mod);
        }

        static int Threads(Type type, object mod)
        {
            object state = Property(type, "State", mod);
            if (state == null)
                return -1;
            object list = Field(state.GetType(), "Threads", state);
            if (list == null)
                list = Property(state.GetType(), "Threads", state);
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

        static void SetInt(Type type, string name, object target, int value)
        {
            FieldInfo field = type.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (field != null && field.FieldType == typeof(int))
                field.SetValue(target, value);
        }

        static bool Bool(Type type, string name, object target)
        {
            object value = Field(type, name, target);
            return value is bool && (bool)value;
        }

        static int Int(Type type, string name, object target)
        {
            object value = Field(type, name, target);
            return value is int ? (int)value : -1;
        }

        static object Property(Type type, string name, object target)
        {
            PropertyInfo property = type.GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (property == null)
                return null;
            try { return property.GetValue(target, null); }
            catch (Exception) { return null; }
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
