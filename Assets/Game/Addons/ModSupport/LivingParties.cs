// Living World - company records. A company's name can be kept. The pack does not send a party into town,
// post a second quest, or write a deed into the rumour mill.
using System;
using System.Reflection;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static class LivingParties
    {
        static readonly string[] closed =
        {
            "adventuringPartiesEnabled", "enableLivingCompany", "enablePersistentCompanyMemory",
            "livingPersistentCompanyJourneys", "enableVerifiedCompanyQuests", "enableGuildLife",
            "enableGuildJobBoard", "enablePartyChatter", "enableTownErrands", "enableMemberErrands",
            "enableRegionalHeroes", "enablePhysicalNightCamp", "enableCombatChatter", "enableContextualAdvice"
        };

        static readonly string[] chances =
        {
            "dungeonChance", "dungeonExteriorChance", "tavernChance", "wildernessChance",
            "townErrandChancePercent", "chatterChancePercent"
        };

        static bool logged;

        /// <summary>Called after every mod has started.</summary>
        public static void TakeOver()
        {
            Type type = Find("WaysideLifeAdventuringPartiesMod.AdventuringParties");
            object mod = Instance(type);
            if (mod == null)
            {
                if (!logged)
                {
                    logged = true;
                    Debug.Log("Living Parties: the company records are not loaded.");
                }
                return;
            }
            // Reason: Update clears any party and skips the spawn path while the first flag is off. Memory off stops rumour-mill deeds.
            for (int i = 0; i < closed.Length; i++)
                Set(type, closed[i], mod, false);
            for (int i = 0; i < chances.Length; i++)
                SetInt(type, chances[i], mod, 0);
            if (logged)
                return;
            logged = true;
            Debug.Log("Living Parties: company records only. No party is sent out. " + Status());
        }

        /// <summary>Whether a party is allowed, and how many members are standing in the world.</summary>
        public static string Status()
        {
            Type type = Find("WaysideLifeAdventuringPartiesMod.AdventuringParties");
            object mod = Instance(type);
            if (mod == null)
                return "missing";
            return "enabled=" + Bool(type, "adventuringPartiesEnabled", mod)
                + " quests=" + Bool(type, "enableVerifiedCompanyQuests", mod)
                + " members=" + Count(type, "members", mod);
        }

        static int Count(Type type, string name, object target)
        {
            object value = Field(type, name, target);
            if (value == null)
                return -1;
            PropertyInfo count = value.GetType().GetProperty("Count");
            if (count == null)
                return -1;
            object n = count.GetValue(value, null);
            return n is int ? (int)n : -1;
        }

        static object Instance(Type type)
        {
            if (type == null)
                return null;
            FieldInfo field = type.GetField("instance", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            return field != null ? field.GetValue(null) : null;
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
