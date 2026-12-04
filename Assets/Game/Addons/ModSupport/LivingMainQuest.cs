// Living World - main-quest records. The classic main quest stays the one that starts. This book does not post another.
using System;
using System.Reflection;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static class LivingMainQuest
    {
        static readonly string[] closed = { "Enabled", "AutoGenerateGeneratedWorld", "AutoGenerateClassicWorld", "UseLandscape", "PublishRouteHints", "ChoicePopups", "HudNotices", "DetailedJournal" };

        static bool logged;

        /// <summary>Called after every mod has started.</summary>
        public static void TakeOver()
        {
            Type type = Find("WaysideLifeMainQuestMod.WaysideLifeMainQuest");
            object mod = Instance(type);
            if (mod == null)
            {
                if (!logged)
                {
                    logged = true;
                    Debug.Log("Living Main Quest: the main-quest records are not loaded.");
                }
                return;
            }
            object cfg = Field(type, "cfg", mod);
            // Reason: Update and the classic-quest check both stop when Enabled is false, so no second main quest is parsed.
            if (cfg != null)
            {
                for (int i = 0; i < closed.Length; i++)
                    Set(cfg.GetType(), closed[i], cfg, false);
                SetInt(cfg.GetType(), "CampaignCount", cfg, 0);
            }
            if (logged)
                return;
            logged = true;
            Debug.Log("Living Main Quest: main-quest records only. The classic main quest is left alone. " + Status());
        }

        /// <summary>Whether a generated campaign can start, and how many the book holds.</summary>
        public static string Status()
        {
            Type type = Find("WaysideLifeMainQuestMod.WaysideLifeMainQuest");
            object mod = Instance(type);
            if (mod == null)
                return "missing";
            object cfg = Field(type, "cfg", mod);
            object state = Field(type, "state", mod);
            return "posting=" + Bool(cfg, "Enabled")
                + " classic=" + Bool(cfg, "AutoGenerateClassicWorld")
                + " campaigns=" + Count(state, "Campaigns");
        }

        static int Count(object owner, string name)
        {
            if (owner == null)
                return -1;
            object list = Field(owner.GetType(), name, owner);
            if (list == null)
                list = Property(owner.GetType(), name, owner);
            if (list == null)
                return -1;
            PropertyInfo count = list.GetType().GetProperty("Count");
            if (count == null)
                return -1;
            object n = count.GetValue(list, null);
            return n is int ? (int)n : -1;
        }

        static bool Bool(object owner, string name)
        {
            if (owner == null)
                return false;
            object value = Field(owner.GetType(), name, owner);
            if (value == null)
                value = Property(owner.GetType(), name, owner);
            return value is bool && (bool)value;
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
            {
                field.SetValue(target, value);
                return;
            }
            PropertyInfo property = type.GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (property != null && property.CanWrite && property.PropertyType == typeof(bool))
                property.SetValue(target, value, null);
        }

        static void SetInt(Type type, string name, object target, int value)
        {
            FieldInfo field = type.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (field != null && field.FieldType == typeof(int))
                field.SetValue(target, value);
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
