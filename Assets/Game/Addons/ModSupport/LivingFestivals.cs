// Living World - the festival calendar. A holiday can be named. The pack does not add its own crowd
// on top of the people already in town.
using System;
using System.Reflection;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static class LivingFestivals
    {
        static bool logged;

        /// <summary>Called after every mod has started.</summary>
        public static void TakeOver()
        {
            Type type = Find("WaysideFestivalsMod.WaysideFestivals");
            object mod = Instance(type);
            if (mod == null)
            {
                if (!logged)
                {
                    logged = true;
                    Debug.Log("Living Festivals: the festival calendar is not loaded.");
                }
                return;
            }
            // Reason: the director places celebrants only while intensity is above zero.
            SetInt(type, "festivalIntensity", mod, 0);
            SetInt(type, "crowdSize", mod, 0);
            SetInt(type, "festivalEncounters", mod, 0);
            SetInt(type, "musicians", mod, 0);
            SetInt(type, "merchants", mod, 0);
            Set(type, "celebrantWandering", mod, false);
            if (logged)
                return;
            logged = true;
            Debug.Log("Living Festivals: the calendar stays. No extra crowd is added. " + Status());
        }

        /// <summary>How many festival days are known, and whether today is one of them.</summary>
        public static string Status()
        {
            Type type = Find("WaysideFestivalsMod.WaysideFestivals");
            object mod = Instance(type);
            if (mod == null)
                return "missing";
            int known = ProfileCount();
            int holiday = Holiday();
            string text = Call(type, "AdaptationText", mod);
            return "known=" + known + " today=" + holiday + " intensity=" + Int(type, "festivalIntensity", mod) + " note=" + text + " clock=" + Clock() + " soon=" + Soon();
        }

        static int ProfileCount()
        {
            Type type = Find("WaysideFestivalsMod.FestivalCalendar");
            if (type == null)
                return -1;
            FieldInfo field = type.GetField("profiles", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            if (field == null)
                return -1;
            object value = field.GetValue(null);
            if (value == null)
                return -1;
            PropertyInfo count = value.GetType().GetProperty("Count");
            if (count == null)
                return -1;
            object n = count.GetValue(value, null);
            return n is int ? (int)n : -1;
        }

        static string Clock()
        {
            Type type = Find("WaysideFestivalsMod.FestivalCalendar");
            if (type == null)
                return "unread";
            MethodInfo method = type.GetMethod("DayKey", BindingFlags.Public | BindingFlags.Static);
            if (method == null)
                return "unread";
            try
            {
                object value = method.Invoke(null, null);
                return value != null ? value.ToString() : "unread";
            }
            catch (Exception)
            {
                return "unread";
            }
        }

        static string Soon()
        {
            Type type = Find("WaysideFestivalsMod.FestivalCalendar");
            if (type == null)
                return "none";
            MethodInfo method = type.GetMethod("Upcoming", BindingFlags.Public | BindingFlags.Static);
            if (method == null)
                return "none";
            object value = method.Invoke(null, new object[] { 14 });
            System.Collections.IList list = value as System.Collections.IList;
            if (list == null || list.Count == 0)
                return "none";
            string text = "";
            for (int i = 0; i < list.Count; i++)
            {
                if (i > 0)
                    text += " | ";
                text += list[i].ToString();
            }
            return text;
        }

        static int Holiday()
        {
            Type type = Find("WaysideFestivalsMod.FestivalCalendar");
            if (type == null)
                return -1;
            MethodInfo method = type.GetMethod("TodayHolidayId", BindingFlags.Public | BindingFlags.Static);
            if (method == null)
                return -1;
            object value = method.Invoke(null, null);
            return value is int ? (int)value : -1;
        }

        static string Call(Type type, string name, object target)
        {
            MethodInfo method = type.GetMethod(name, BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
            if (method == null)
                return "";
            object value = method.Invoke(target, null);
            return value != null ? value.ToString() : "";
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

        static int Int(Type type, string name, object target)
        {
            FieldInfo field = type.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (field == null)
                return -1;
            object value = field.GetValue(target);
            return value is int ? (int)value : -1;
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
