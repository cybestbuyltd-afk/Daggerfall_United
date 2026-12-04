// Living World - house designs. The pack's shells and furnishing plans load with the town. People keep the
// homes they already have; this does not give the town a second set of residents.
using System;
using System.Reflection;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static class LivingHouses
    {
        static bool logged;

        /// <summary>Called after every mod has started.</summary>
        public static void TakeOver()
        {
            int designs = Count("WaysideHouses.WaysideHousesApi", "ByKey");
            int plans = Count("WaysideHouses.WaysideHousesFurnishing", "PlanCount");
            if (designs < 0)
            {
                if (!logged)
                {
                    logged = true;
                    Debug.Log("Living Houses: the house designs are not loaded.");
                }
                return;
            }
            if (logged)
                return;
            logged = true;
            Debug.Log("Living Houses: " + designs + " designs and " + plans + " furnishing plans. The people keep the homes they already have.");
        }

        /// <summary>How many designs loaded, and what the last interior used.</summary>
        public static string Status()
        {
            int designs = Count("WaysideHouses.WaysideHousesApi", "ByKey");
            int plans = Count("WaysideHouses.WaysideHousesFurnishing", "PlanCount");
            if (designs < 0)
                return "missing";
            string last = Text("WaysideHouses.WaysideHousesFurnishing", "LastKey");
            string models = Text("WaysideHouses.WaysideHousesFurnishing", "LastModels");
            return "designs=" + designs + " plans=" + plans + " last=" + (string.IsNullOrEmpty(last) ? "none" : last) + " models=" + models;
        }

        static int Count(string typeName, string member)
        {
            object value = Member(typeName, member);
            if (value == null)
                return -1;
            if (value is int)
                return (int)value;
            PropertyInfo count = value.GetType().GetProperty("Count");
            if (count == null)
                return -1;
            object n = count.GetValue(value, null);
            return n is int ? (int)n : -1;
        }

        static string Text(string typeName, string member)
        {
            object value = Member(typeName, member);
            return value != null ? value.ToString() : "";
        }

        static object Member(string typeName, string member)
        {
            Type type = Find(typeName);
            if (type == null)
                return null;
            PropertyInfo property = type.GetProperty(member, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            if (property != null)
                return property.GetValue(null, null);
            FieldInfo field = type.GetField(member, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            return field != null ? field.GetValue(null) : null;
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
