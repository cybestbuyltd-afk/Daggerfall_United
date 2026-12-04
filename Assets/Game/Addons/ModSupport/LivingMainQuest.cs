// Living World - the campaign writer. The classic main quest stays the one that starts, and the pack posts no quest.
// Its writer is asked for one campaign for this character (Campaign); NPC Minds' story director uses it as the
// backdrop of the player's own stories with the townsfolk (NpcMinds.NpcCampaign).
using System;
using DaggerfallWorkshop;
using System.Reflection;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static class LivingMainQuest
    {
        static readonly string[] closed = { "Enabled", "AutoGenerateGeneratedWorld", "AutoGenerateClassicWorld", "UseLandscape", "PublishRouteHints", "ChoicePopups", "HudNotices", "DetailedJournal", "UseRealms" };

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
            Debug.Log("Living Main Quest: the campaign writer serves our story director. The classic main quest is left alone. " + Status());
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

        /// <summary>A campaign as the writer drew it up: nothing of it is posted, saved or started.</summary>
        public class CampaignNow
        {
            public string Title = "", Subtitle = "", Premise = "", Stakes = "", Mystery = "", Threat = "", Faction = "", Rival = "", Culture = "";
            public System.Collections.Generic.List<string> Steps = new System.Collections.Generic.List<string>();
        }

        static CampaignNow cached;
        static int cachedSeed;

        /// <summary>The campaign the writer draws for this seed, on the classic Iliac Bay. Null when the writer is not there.</summary>
        public static CampaignNow Campaign(int seed)
        {
            if (cached != null && cachedSeed == seed)
                return cached;
            try
            {
                Type type = Find("WaysideLifeMainQuestMod.WaysideLifeMainQuest");
                Type writer = Find("WaysideLifeMainQuestMod.MainQuestGenerator");
                object mod = Instance(type);
                if (mod == null || writer == null)
                    return null;
                object cfg = Field(type, "cfg", mod), bridge = Field(type, "bridge", mod);
                BindingFlags any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
                MethodInfo classic = bridge != null ? bridge.GetType().GetMethod("ClassicWorld", any) : null;
                MethodInfo generate = writer.GetMethod("Generate", any);
                if (cfg == null || classic == null || generate == null)
                    return null;
                object world = classic.Invoke(classic.IsStatic ? null : bridge, null);
                ulong now = DaggerfallUnity.Instance.WorldTime.DaggerfallDateTime.ToSeconds();
                object c = generate.Invoke(null, new object[] { mod, world, cfg, 0, seed, now });
                if (c == null)
                    return null;
                var made = new CampaignNow();
                made.Title = Text(c, "Title");
                made.Subtitle = Text(c, "Subtitle");
                made.Premise = Text(c, "Premise");
                made.Stakes = Text(c, "Stakes");
                made.Mystery = Text(c, "CentralMystery");
                made.Threat = Text(c, "FinalThreat");
                made.Faction = Text(c, "PrimaryFaction");
                made.Rival = Text(c, "RivalFaction");
                made.Culture = Text(c, "Culture");
                System.Collections.IEnumerable steps = Field(c.GetType(), "Steps", c) as System.Collections.IEnumerable;
                if (steps != null)
                    foreach (object s in steps)
                    {
                        string place = Text(s, "DestinationName"), region = Text(s, "RegionName");
                        made.Steps.Add("Act " + Field(s.GetType(), "Act", s) + ", " + Field(s.GetType(), "Kind", s) + ": " + Text(s, "Title") +
                                       (place.Length > 0 ? " at " + place + (region.Length > 0 ? " (" + region + ")" : "") : ""));
                    }
                cached = made;
                cachedSeed = seed;
                return made;
            }
            catch (Exception e)
            {
                Debug.LogWarning("Living Main Quest: the writer could not draw a campaign: " + (e.InnerException != null ? e.InnerException.Message : e.Message));
                return null;
            }
        }

        static string Text(object owner, string name)
        {
            object value = owner != null ? Field(owner.GetType(), name, owner) : null;
            return value != null ? Convert.ToString(value) : "";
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
