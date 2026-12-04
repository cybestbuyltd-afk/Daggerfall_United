// Living World - the war records. The book of factions and old campaigns can load. No army is raised,
// no rumor is invented, and no building is pulled down.
using System;
using System.Reflection;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static class LivingPolitics
    {
        static readonly string[] closed =
        {
            "enableLivingWars", "livingChronologicalCampaigns", "buildingDestruction", "razedSettlementRuins",
            "enablePhysicalSieges", "sackBuildings", "takeCaptives", "enableMilitaryCamps",
            "travellingArmyEncounters", "townsfolkWarTalk", "warAnnouncements", "soldierChatter",
            "publishOptionalWarfareContext", "respondToRoadThreats", "townCellars", "siegeEngines",
            "incendiaryShots", "siegeLadders", "stormStrongholds", "abstractDistantWars",
            "survivorStories", "followableArmyColumns"
        };

        static bool logged;

        /// <summary>Called after every mod has started.</summary>
        public static void TakeOver()
        {
            Type type = Find("WaysidePoliticsMod.WaysidePolitics");
            object mod = Instance(type);
            if (mod == null)
            {
                if (!logged)
                {
                    logged = true;
                    Debug.Log("Living Politics: the war records are not loaded.");
                }
                return;
            }
            // Reason: living wars, the hourly campaign, and every siege path read these before they place a soldier.
            for (int i = 0; i < closed.Length; i++)
                Set(type, closed[i], mod, false);
            SetInt(type, "armyDensity", mod, 0);
            SetInt(type, "dynamicWarFrequency", mod, 0);
            SetInt(type, "politicalRumorFrequency", mod, 0);
            HoldOthers(mod);
            if (logged)
                return;
            logged = true;
            Debug.Log("Living Politics: war records only. No army is raised. " + Status());
        }

        /// <summary>Whether a war can start, and how many armies are currently on the map.</summary>
        public static string Status()
        {
            Type type = Find("WaysidePoliticsMod.WaysidePolitics");
            object mod = Instance(type);
            if (mod == null)
                return "missing";
            return "wars=" + Bool(type, "enableLivingWars", mod)
                + " destruction=" + Bool(type, "buildingDestruction", mod)
                + " density=" + Int(type, "armyDensity", mod)
                + " rumors=" + Int(type, "politicalRumorFrequency", mod)
                + " armies=" + Armies(type, mod);
        }

        static int Armies(Type type, object mod)
        {
            object state = Field(type, "state", mod);
            if (state == null)
                return -1;
            object armies = Member(state, "Armies");
            if (armies == null)
                return -1;
            PropertyInfo count = armies.GetType().GetProperty("Count");
            if (count == null)
                return -1;
            object n = count.GetValue(armies, null);
            return n is int ? (int)n : -1;
        }

        static void HoldOthers(object mod)
        {
            PropertyInfo gameObject = mod.GetType().GetProperty("gameObject");
            if (gameObject == null)
                return;
            object go = gameObject.GetValue(mod, null);
            if (go == null)
                return;
            MethodInfo get = go.GetType().GetMethod("GetComponents", new Type[] { typeof(Type) });
            if (get == null)
                return;
            MonoBehaviour[] parts = get.Invoke(go, new object[] { typeof(MonoBehaviour) }) as MonoBehaviour[];
            if (parts == null)
                return;
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i] == null || parts[i].GetType().Name == "WaysidePolitics")
                    continue;
                parts[i].enabled = false;
            }
        }

        static object Instance(Type type)
        {
            if (type == null)
                return null;
            PropertyInfo property = type.GetProperty("Instance", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            if (property != null)
                return property.GetValue(null, null);
            FieldInfo field = type.GetField("instance", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            return field != null ? field.GetValue(null) : null;
        }

        static object Member(object target, string name)
        {
            Type type = target.GetType();
            PropertyInfo property = type.GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (property != null)
                return property.GetValue(target, null);
            FieldInfo field = type.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            return field != null ? field.GetValue(target) : null;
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
