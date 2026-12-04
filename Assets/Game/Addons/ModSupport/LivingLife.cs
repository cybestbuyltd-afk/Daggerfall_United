// Living World - journeys. The pack places no travellers, bandits, werewolves or rumors: the people on the road
// are the town's own (NpcMinds.NpcTrips). Its idea that the danger of a road follows how settled or savage the
// country is lives in NpcMinds.NpcRoad, which reads the same land the pack reads (LivingLegends.Land).
using System;
using System.Reflection;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static class LivingLife
    {
        static readonly string[] gates =
        {
            "allowSettlementScenes", "enableHunterQuarry", "enableArmedTravellers", "showNotices",
            "createSceneProps", "enableTravellerChatter", "enableRoleGoals", "enableRoleDialogue",
            "enableJourneyContinuity", "livingPersistentRoadGroups", "livingBanditEncounters",
            "livingWerewolfEncounters", "livingOffscreenEncounterOutcomes", "livingEncounterRumors"
        };

        static readonly string[] staticGates =
        {
            "enableFollowableWildernessGroups", "publishWildernessRumors", "returnWildernessGroupsAtNight"
        };

        static readonly string[] caps =
        {
            "maximumPeople", "maximumConcurrentScenes", "maximumConcurrentRoadTrafficScenes",
            "wildernessSceneChance", "adventuringCompanyChance", "wildernessConflictChance"
        };

        static bool logged;

        /// <summary>Called after every mod has started.</summary>
        public static void TakeOver()
        {
            Type type = Find("WaysideLifeMod.WaysideLife");
            object mod = Instance(type);
            if (mod == null)
            {
                if (!logged)
                {
                    logged = true;
                    Debug.Log("Living Life: the journey records are not loaded.");
                }
                return;
            }
            // Reason: settlement scenes, road groups, quarry, and the abstract bodies all read these before they place anyone.
            for (int i = 0; i < gates.Length; i++)
                Set(type, gates[i], mod, false);
            for (int i = 0; i < staticGates.Length; i++)
                Set(type, staticGates[i], null, false);
            for (int i = 0; i < caps.Length; i++)
                SetInt(type, caps[i], mod, 0);
            if (logged)
                return;
            logged = true;
            Debug.Log("Living Life: the town's own people travel; the road's danger follows the land. No travellers are placed. " + Status());
        }

        /// <summary>Whether a scene is live, and whether the gates that place people are shut.</summary>
        public static string Status()
        {
            Type type = Find("WaysideLifeMod.WaysideLife");
            object mod = Instance(type);
            if (mod == null)
                return "missing";
            object scene = Field(type, "activeScene", mod);
            bool live = scene != null && scene.ToString() != "null";
            return "settlements=" + Bool(type, "allowSettlementScenes", mod)
                + " roads=" + Bool(type, "livingPersistentRoadGroups", mod)
                + " bandits=" + Bool(type, "livingBanditEncounters", mod)
                + " werewolves=" + Bool(type, "livingWerewolfEncounters", mod)
                + " rumors=" + Bool(type, "livingEncounterRumors", mod)
                + " people=" + Int(type, "maximumPeople", mod)
                + " scene=" + (live ? "live" : "none");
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
            FieldInfo field = type.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static);
            if (field != null && field.FieldType == typeof(bool))
                field.SetValue(field.IsStatic ? null : target, value);
        }

        static void SetInt(Type type, string name, object target, int value)
        {
            FieldInfo field = type.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static);
            if (field != null && field.FieldType == typeof(int))
                field.SetValue(field.IsStatic ? null : target, value);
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
            FieldInfo field = type.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static);
            if (field == null)
                return null;
            return field.GetValue(field.IsStatic ? null : target);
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
