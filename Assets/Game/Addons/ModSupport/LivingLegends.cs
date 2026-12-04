// Living World - the history book. The town's own news is written into it (Record), and the word that has
// reached a region is read out of it (News) for the town's people to hear and pass on (NpcMinds.NpcLegends).
// The book tells its news as rumour, and the beasts it names do lair in their dungeons.
using System;
using System.Reflection;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility.ModSupport
{
    public static class LivingLegends
    {
        static bool logged;

        /// <summary>Called after every mod has started. Their settings load first, so this has the last word.</summary>
        public static void TakeOver()
        {
            Type type = Find("WaysideLegendsMod.WaysideLegends");
            if (type == null)
            {
                if (!logged)
                {
                    logged = true;
                    Debug.Log("Living Legends: the history book is not loaded.");
                }
                return;
            }
            object book = Field(type, "instance", null);
            bool held = false;
            if (book != null)
            {
                // Reason: the history is a world that runs day by day. Its news is told as rumour from afar, and a
                // beast it names is really in its lair, so what people repeat can be gone and seen.
                held = Set(type, "nativeNews", book, true) && Set(type, "legendaryLairs", book, true);
            }
            if (logged)
                return;
            logged = true;
            Debug.Log(held
                ? "Living Legends: the history book is loaded. The town's news is written into it and its news reaches the town's people."
                : "Living Legends: the book is loaded, but its news and lairs could not be set.");
        }

        static object Book(out Type type)
        {
            type = Find("WaysideLegendsMod.WaysideLegends");
            return type != null ? Field(type, "instance", null) : null;
        }

        /// <summary>True when the history of this game is built and running.</summary>
        public static bool Ready()
        {
            Type type;
            object book = Book(out type);
            object ready = book != null ? Field(type, "worldReady", book) : null;
            return ready is bool && (bool)ready;
        }

        /// <summary>Writes one thing that happened in a town into the history. Returns the entry's number, or 0.</summary>
        public static int Record(string kind, string region, string town, string sentence, int importance)
        {
            Type type;
            object book = Book(out type);
            if (book == null || !Ready() || string.IsNullOrEmpty(sentence))
                return 0;
            MethodInfo record = type.GetMethod("Record", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (record == null)
                return 0;
            // source, kind, first person (id, name), second person (id, name), region, place, sentence, weight
            object[] entry = { "NPC Minds", kind, null, null, null, null, region, town, sentence, importance };
            try
            {
                object id = record.Invoke(book, new object[] { entry });
                return id is int ? (int)id : 0;
            }
            catch (Exception)
            {
                return 0;
            }
        }

        /// <summary>The land at a map square as the history has it: [4] how settled, [5] how savage, [7] how dangerous (0 to 1). Null when unknown.</summary>
        public static float[] Land(int mapX, int mapY)
        {
            Type type;
            object book = Book(out type);
            if (book == null || !Ready())
                return null;
            try
            {
                MethodInfo at = type.GetMethod("FieldAt", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                return at != null ? at.Invoke(book, new object[] { mapX, mapY }) as float[] : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>The news of the wider world that has reached this region, told as rumour.</summary>
        public static string[] News(string region, int max, int withinDays)
        {
            return Told("News", region, new object[] { max, withinDays });
        }

        /// <summary>The old tales known in this region.</summary>
        public static string[] Lore(string region, int max)
        {
            return Told("Lore", region, new object[] { max });
        }

        static string[] Told(string what, string region, object[] rest)
        {
            Type type;
            object book = Book(out type);
            if (book == null || !Ready())
                return new string[0];
            try
            {
                BindingFlags any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
                object index = type.GetMethod("RegionArg", any).Invoke(book, new object[] { new object[] { region }, 0 });
                object chronicle = Field(type, "chronicle", book);
                object[] args = new object[rest.Length + 1];
                args[0] = index;
                rest.CopyTo(args, 1);
                object events = chronicle.GetType().GetMethod(what, any).Invoke(chronicle, args);
                return type.GetMethod("Lines", any).Invoke(book, new object[] { events, index, true }) as string[] ?? new string[0];
            }
            catch (Exception)
            {
                return new string[0];
            }
        }

        /// <summary>What the history holds now.</summary>
        public static string Status()
        {
            Type type;
            object book = Book(out type);
            if (book == null)
                return "missing";
            try
            {
                MethodInfo status = type.GetMethod("Status", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null, Type.EmptyTypes, null);
                return "ready=" + Ready() + " news=" + Field(type, "nativeNews", book) + " lairs=" + Field(type, "legendaryLairs", book) + " " + (status != null ? status.Invoke(book, null) : "");
            }
            catch (Exception)
            {
                return "unread";
            }
        }

        static bool Set(Type type, string name, object target, bool value)
        {
            FieldInfo info = type.GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
            if (info == null)
                return false;
            info.SetValue(target, value);
            return true;
        }

        static object Field(Type type, string name, object target)
        {
            FieldInfo info = type.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static);
            return info != null ? info.GetValue(target) : null;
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
