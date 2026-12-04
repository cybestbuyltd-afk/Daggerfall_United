// Living World - the profession catalog. The pack's own workers, thieves and work yards are not sent into the
// town. Its book of trades is used instead: the steps of each trade (Steps) and the work places of the room the
// player stands in (Stations) are read here, and the town's own people work them (NpcMinds.NpcTradeWork).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static class LivingProfessions
    {
        static bool logged;

        /// <summary>Called after every mod has started.</summary>
        public static void TakeOver()
        {
            Type type = Find("WaysideProfessionsMod.WaysideProfessions");
            object mod = Instance(type);
            if (mod == null)
            {
                if (!logged)
                {
                    logged = true;
                    Debug.Log("Living Professions: the profession catalog is not loaded.");
                }
                return;
            }
            // Reason: every spawn path checks these before it places a worker, a thief, or a yard.
            Set(type, "enableProfessions", mod, false);
            Set(type, "enableLawfulProfessions", mod, false);
            Set(type, "enableExteriorProfessions", mod, false);
            Set(type, "enableThieving", mod, false);
            Set(type, "enableBrotherhood", mod, false);
            Set(type, "enableIndoorBurglary", mod, false);
            Set(type, "ensureMinimumTownWorkerPresence", mod, false);
            SetInt(type, "lawfulEncounterFrequencyPercent", mod, 0);
            SetInt(type, "encounterFrequencyPercent", mod, 0);
            SetInt(type, "exteriorEncounterFrequencyPercent", mod, 0);
            MethodInfo clear = type.GetMethod("ClearScene", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (clear != null)
                clear.Invoke(mod, null);
            if (logged)
                return;
            logged = true;
            Debug.Log("Living Professions: the town's own people work the trades. No extra workers are sent out. " + Status());
        }

        /// <summary>Whether the pack is allowed to place anyone, and how many scenes are live.</summary>
        public static string Status()
        {
            Type type = Find("WaysideProfessionsMod.WaysideProfessions");
            object mod = Instance(type);
            if (mod == null)
                return "missing";
            object scenes = Field(type, "activeProfessionScenes", mod);
            int count = -1;
            if (scenes != null)
            {
                PropertyInfo n = scenes.GetType().GetProperty("Count");
                if (n != null)
                {
                    object value = n.GetValue(scenes, null);
                    if (value is int)
                        count = (int)value;
                }
            }
            bool enabled = Bool(type, "enableProfessions", mod);
            return "enabled=" + enabled + " scenes=" + count;
        }

        /// <summary>One step of a trade: where it is done, what the worker is doing, and the sound of it.</summary>
        public class Step
        {
            public string Station = "", Fallback = "", Verb = "";
            public int Sound;
            public float Volume, Min, Max;
        }

        /// <summary>One work place in a room.</summary>
        public class Spot
        {
            public string Kind = "";
            public Vector3 Centre;
            public float Reach;
        }

        static Type Common(string name)
        {
            // Reason: every pack carries its own copy of the shared types; the trades are read from this pack's copy.
            Type mod = Find("WaysideProfessionsMod.WaysideProfessions");
            return mod != null ? mod.Assembly.GetType(name, false) : null;
        }

        /// <summary>The steps the pack's book gives for a trade, in order. Empty when the book has none.</summary>
        public static List<Step> Steps(string role)
        {
            var steps = new List<Step>();
            Type duties = Common("WaysideCommon.WaysideDuties");
            MethodInfo plan = duties != null ? duties.GetMethod("For", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static) : null;
            if (plan == null || string.IsNullOrEmpty(role))
                return steps;
            try
            {
                object made = plan.Invoke(null, new object[] { role });
                IList list = made != null ? Value(made, "Steps") as IList : null;
                if (list == null)
                    return steps;
                foreach (object s in list)
                {
                    var step = new Step();
                    step.Station = Convert.ToString(Value(s, "Station"));
                    step.Fallback = Convert.ToString(Value(s, "Fallback"));
                    step.Verb = Convert.ToString(Value(s, "Verb")) ?? "";
                    step.Sound = Convert.ToInt32(Value(s, "Sound"));
                    step.Volume = Convert.ToSingle(Value(s, "SoundVolume"));
                    step.Min = Convert.ToSingle(Value(s, "MinSeconds"));
                    step.Max = Convert.ToSingle(Value(s, "MaxSeconds"));
                    if (step.Verb.Length > 0)
                        steps.Add(step);
                }
            }
            catch (Exception)
            {
                steps.Clear();
            }
            return steps;
        }

        /// <summary>The work places the pack finds in the room the player stands in. Null when it could not look.</summary>
        public static List<Spot> Stations()
        {
            Type stations = Common("WaysideCommon.WaysideDutyStations");
            MethodInfo find = stations != null ? stations.GetMethod("InteriorStations", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static) : null;
            if (find == null)
                return null;
            var spots = new List<Spot>();
            try
            {
                IList list = find.Invoke(null, null) as IList;
                if (list == null)
                    return spots;
                foreach (object s in list)
                {
                    var spot = new Spot();
                    spot.Kind = Convert.ToString(Value(s, "Kind"));
                    spot.Centre = (Vector3)Value(s, "Centre");
                    spot.Reach = Convert.ToSingle(Value(s, "Reach"));
                    spots.Add(spot);
                }
            }
            catch (Exception)
            {
                return null;
            }
            return spots;
        }

        static object Value(object target, string name)
        {
            FieldInfo field = target.GetType().GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            return field != null ? field.GetValue(target) : null;
        }

        static object Instance(Type type)
        {
            if (type == null)
                return null;
            PropertyInfo property = type.GetProperty("Instance", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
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
