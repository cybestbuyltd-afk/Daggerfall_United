// Living World - the book of evidence. The ledger is open, and only NPC Minds writes in it: what the town's own
// people reported and witnessed (NpcMinds.NpcEvidence). The other packs that could write here are shut.
using System;
using System.Reflection;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static class LivingInvestigations
    {
        static bool logged;

        /// <summary>Called after every mod has started.</summary>
        public static void TakeOver()
        {
            Type type = Find("WaysideInvestigationsMod.WaysideInvestigations");
            object mod = Instance(type);
            if (mod == null)
            {
                if (!logged)
                {
                    logged = true;
                    Debug.Log("Living Investigations: the evidence records are not loaded.");
                }
                return;
            }
            // Reason: RecordEvidence and ExposeSubject return at once when this is false. Our court is the one that writes.
            Set(type, "enabled", mod, true);
            if (logged)
                return;
            logged = true;
            Debug.Log("Living Investigations: the book is open for what the town's own court hears. " + Status());
        }

        /// <summary>Whether the book will accept a case, and how many it already holds.</summary>
        public static string Status()
        {
            Type type = Find("WaysideInvestigationsMod.WaysideInvestigations");
            object mod = Instance(type);
            if (mod == null)
                return "missing";
            object state = Property(type, "State", mod);
            return "open=" + Bool(type, "enabled", mod)
                + " cases=" + Count(state, "Cases")
                + " evidence=" + Count(state, "Evidence");
        }

        /// <summary>Writes one piece of evidence against a person; returns the book's confidence in the case after it (0 when shut).</summary>
        public static int Record(string subject, string region, string place, string kind, string summary, int reliability, string source, int days)
        {
            try
            {
                Type type = Find("WaysideInvestigationsMod.WaysideInvestigations");
                object mod = Instance(type);
                MethodInfo record = type != null ? type.GetMethod("RecordEvidence", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance) : null;
                if (mod == null || record == null)
                    return 0;
                record.Invoke(mod, new object[] { "npc", subject, region, place, kind, summary, reliability, "npcminds", source, days });
                return Confidence(subject);
            }
            catch (Exception)
            {
                return 0;
            }
        }

        /// <summary>The book's confidence that this person did what they are accused of, 0 to 100.</summary>
        public static int Confidence(string subject)
        {
            object c = CaseOf(subject);
            object n = c != null ? Field(c.GetType(), "Confidence", c) : null;
            return n is int ? (int)n : 0;
        }

        /// <summary>How far the book has the person: Unknown, Rumoured, Suspicious, StronglySuspected, Identified, Proven, PubliclyExposed.</summary>
        public static string Knowledge(string subject)
        {
            object c = CaseOf(subject);
            return c != null ? Convert.ToString(Field(c.GetType(), "KnowledgeState", c)) : "Unknown";
        }

        /// <summary>The court found them guilty: the case is closed as publicly exposed (and told as a legend by the book).</summary>
        public static bool Expose(string subject)
        {
            try
            {
                Type type = Find("WaysideInvestigationsMod.WaysideInvestigations");
                object mod = Instance(type);
                MethodInfo expose = type != null ? type.GetMethod("ExposeSubject", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance) : null;
                object done = mod != null && expose != null ? expose.Invoke(mod, new object[] { "npc", subject }) : null;
                return done is bool && (bool)done;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>How the courts of the region answer a deed (0 required .. 5 reprimand, 6 serious, 7 exile, 8 death, 9 unthinkable); -1 unknown.
        /// ethic: 0 assault, 1 killing, 4 theft, 7 treason, 16 vampirism.</summary>
        public static int Ethic(string region, int ethic, out string word)
        {
            word = "";
            try
            {
                Type psyche = Find("WaysideCommon.WaysidePsyche");
                GameManager game = GameManager.Instance;
                if (psyche == null || game == null || game.PlayerGPS == null || game.PlayerGPS.CurrentRegionName != region)
                    return -1;
                BindingFlags any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
                int index = game.PlayerGPS.CurrentRegionIndex;
                byte[] races = DaggerfallConnect.Arena2.MapsFile.RegionRaces;
                int race = races != null && index >= 0 && index < races.Length ? races[index] : 0;
                object culture = psyche.GetMethod("CultureForRegion", any).Invoke(null, new object[] { region, race });
                byte[] ethics = psyche.GetMethod("Ethics", any).Invoke(null, new object[] { culture, "court" }) as byte[];
                if (ethics == null || ethic < 0 || ethic >= ethics.Length)
                    return -1;
                string[] names = psyche.GetField("ResponseNames", any).GetValue(null) as string[];
                if (names != null && ethics[ethic] < names.Length)
                    word = names[ethics[ethic]];
                return ethics[ethic];
            }
            catch (Exception)
            {
                return -1;
            }
        }

        static object CaseOf(string subject)
        {
            try
            {
                Type type = Find("WaysideInvestigationsMod.WaysideInvestigations");
                object mod = Instance(type);
                object state = mod != null ? Property(type, "State", mod) : null;
                System.Collections.IEnumerable cases = state != null ? Field(state.GetType(), "Cases", state) as System.Collections.IEnumerable : null;
                if (cases == null)
                    return null;
                foreach (object c in cases)
                    if (c != null && Convert.ToString(Field(c.GetType(), "SubjectId", c)) == subject)
                        return c;
            }
            catch (Exception)
            {
            }
            return null;
        }

        static int Count(object state, string name)
        {
            if (state == null)
                return -1;
            object list = Property(state.GetType(), name, state);
            if (list == null)
                list = Field(state.GetType(), name, state);
            if (list == null)
                return -1;
            PropertyInfo count = list.GetType().GetProperty("Count");
            if (count == null)
                return -1;
            object n = count.GetValue(list, null);
            return n is int ? (int)n : -1;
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

        static bool Bool(Type type, string name, object target)
        {
            object value = Field(type, name, target);
            return value is bool && (bool)value;
        }

        static object Property(Type type, string name, object target)
        {
            PropertyInfo property = type.GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (property == null)
                return null;
            try
            {
                return property.GetValue(target, null);
            }
            catch (Exception)
            {
                return null;
            }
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
