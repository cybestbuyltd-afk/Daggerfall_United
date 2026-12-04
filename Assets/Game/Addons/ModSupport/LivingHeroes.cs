// Living World - the hero records. The chronicle can load. It does not place a second agent, invent a rumor,
// or stop a new game to ask who the player is.
using System;
using System.Reflection;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static class LivingHeroes
    {
        static readonly string[] closed =
        {
            "askOnFirstLoad", "witnessCanonDeeds", "creativeInterstitials", "spawnKnownLoreActors",
            "enablePhysicalAgent", "useOptionalScenery", "enableNeedsSchedule", "enableWildernessCamping",
            "enableHeroProgression", "enableSideWork", "livingPersistentHeroTravel", "reactToPoliticsSieges"
        };

        static bool logged;

        /// <summary>Called after every mod has started.</summary>
        public static void TakeOver()
        {
            Type type = Find("WaysideHeroesMod.WaysideHeroes");
            object mod = Instance(type);
            if (mod == null)
            {
                if (!logged)
                {
                    logged = true;
                    Debug.Log("Living Heroes: the hero records are not loaded.");
                }
                return;
            }
            // Reason: the director places an agent only while these are on, and the new-game prompt reads the first flag.
            for (int i = 0; i < closed.Length; i++)
                Set(type, closed[i], mod, false);
            SetInt(type, "heroEncounterFrequency", mod, 0);
            SetInt(type, "heroRumorFrequency", mod, 0);
            SetInt(type, "sideWorkChancePercent", mod, 0);
            if (logged)
                return;
            logged = true;
            Debug.Log("Living Heroes: the chronicle stays. No second agent is placed. " + Status());
        }

        /// <summary>Whether an agent can appear, and whether a new game will be interrupted.</summary>
        public static string Status()
        {
            Type type = Find("WaysideHeroesMod.WaysideHeroes");
            object mod = Instance(type);
            if (mod == null)
                return "missing";
            return "ask=" + Bool(type, "askOnFirstLoad", mod)
                + " agent=" + Bool(type, "enablePhysicalAgent", mod)
                + " lore=" + Bool(type, "spawnKnownLoreActors", mod)
                + " encounters=" + Int(type, "heroEncounterFrequency", mod)
                + " rumors=" + Int(type, "heroRumorFrequency", mod);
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
