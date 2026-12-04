// Living World - the festival calendar. The book names the day, its kind and what is done on it; the lights,
// the props and the notice stay. The pack's own celebrants are not placed: the people of the town keep the
// day themselves (NpcMinds.NpcHoliday reads the book through Profile).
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
            // Reason: the people who keep the day are the town's own (NpcHoliday). With no crowd asked for, the
            // pack still names the day on screen and hangs its lights and tables where the player stands.
            SetInt(type, "crowdSize", mod, 0);
            SetInt(type, "festivalEncounters", mod, 0);
            SetInt(type, "musicians", mod, 0);
            Set(type, "celebrantWandering", mod, false);
            FillBook();
            if (logged)
                return;
            logged = true;
            Debug.Log("Living Festivals: the town's own people keep the day. No extra crowd is added. " + Status());
        }

        /// <summary>What the pack's book says of a holiday: its name, its kind, what is done on it, and its note.</summary>
        public static bool Profile(int id, out string name, out string kind, out string[] parts, out string note)
        {
            name = "";
            kind = "";
            parts = new string[0];
            note = "";
            Type type = Find("WaysideFestivalsMod.FestivalCalendar");
            if (type == null || id <= 0)
                return false;
            MethodInfo method = type.GetMethod("GetProfile", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            if (method == null)
                return false;
            object profile;
            try
            {
                profile = method.Invoke(null, new object[] { id });
            }
            catch (Exception)
            {
                return false;
            }
            if (profile == null)
                return false;
            name = Text(profile, "DisplayName");
            kind = Text(profile, "Archetype");
            note = Text(profile, "LoreNote");
            FieldInfo field = profile.GetType().GetField("Activities");
            string[] list = field != null ? field.GetValue(profile) as string[] : null;
            if (list != null)
                parts = list;
            return name.Length > 0;
        }

        /// <summary>True when the book has this holiday.</summary>
        public static bool Known(int id)
        {
            string name, kind, note; string[] parts;
            return Profile(id, out name, out kind, out parts, out note);
        }

        static string Text(object target, string name)
        {
            FieldInfo field = target.GetType().GetField(name);
            object value = field != null ? field.GetValue(target) : null;
            return value != null ? value.ToString() : "";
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

        [Serializable]
        class Day
        {
            public int HolidayId = 0;
            public string EnumName = "", DisplayName = "", Archetype = "", LoreNote = "";
            public bool Regional = false;
            public string[] Activities = new string[0], Sources = new string[0];
        }

        [Serializable]
        class Book
        {
            public Day[] Festivals = new Day[0];
        }

        // Reason: the pack reads its book into types Unity will not fill from text, so its book comes up empty.
        // The same book, kept with the game, is read here and written into the pack day by day. Its notice and
        // the town's people then name the same day.
        static void FillBook()
        {
            if (ProfileCount() != 0)
                return;
            Type calendar = Find("WaysideFestivalsMod.FestivalCalendar");
            Type profile = Find("WaysideFestivalsMod.FestivalProfile");
            TextAsset text = Resources.Load<TextAsset>("LivingWorld/FestivalProfiles");
            if (calendar == null || profile == null || text == null)
            {
                Debug.LogWarning("Living Festivals: the festival book is missing (calendar=" + (calendar != null) + " profile=" + (profile != null) + " text=" + (text != null) + ").");
                return;
            }
            try
            {
                FieldInfo field = calendar.GetField("profiles", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                System.Collections.IDictionary known = field != null ? field.GetValue(null) as System.Collections.IDictionary : null;
                Book book = JsonUtility.FromJson<Book>(text.text);
                if (known == null || book == null || book.Festivals == null)
                    return;
                foreach (Day day in book.Festivals)
                {
                    object copy = Activator.CreateInstance(profile);
                    foreach (FieldInfo from in typeof(Day).GetFields())
                    {
                        FieldInfo to = profile.GetField(from.Name);
                        if (to != null && to.FieldType == from.FieldType)
                            to.SetValue(copy, from.GetValue(day));
                    }
                    known[day.HolidayId] = copy;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("Living Festivals: the festival book could not be read: " + e.Message);
            }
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
