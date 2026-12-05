// Notes: Keeps the times of the slow steps of starting the game (finding mods, compiling each mod, starting each
//        mod), so a test can print which step is the long one. A few stopwatch reads; it changes nothing.

using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Utility
{
    public static class PerfLog
    {
        static readonly List<KeyValuePair<string, long>> rows = new List<KeyValuePair<string, long>>();
        static readonly List<string> stamps = new List<string>();

        public static Stopwatch Start()
        {
            return Stopwatch.StartNew();
        }

        /// <summary>Records how long a named step took.</summary>
        public static void Add(string label, Stopwatch watch)
        {
            rows.Add(new KeyValuePair<string, long>(label, watch.ElapsedMilliseconds));
        }

        /// <summary>Records the moment (seconds since the game process started) a named point was reached.</summary>
        public static void Stamp(string label)
        {
            stamps.Add(label + "=" + Time.realtimeSinceStartup.ToString("0.0") + "s");
        }

        /// <summary>Every step whose label starts with the prefix: total, and the longest ones first.</summary>
        public static string Top(string prefix, int show)
        {
            var found = rows.FindAll(r => r.Key.StartsWith(prefix));
            found.Sort((a, b) => b.Value.CompareTo(a.Value));
            long sum = 0;
            foreach (var r in found)
                sum += r.Value;
            string text = prefix + " steps=" + found.Count + " total=" + sum + "ms";
            for (int i = 0; i < found.Count && i < show; i++)
                text += "; " + found[i].Key.Substring(prefix.Length).Trim() + " " + found[i].Value;
            return text;
        }

        public static string Stamps()
        {
            return string.Join(", ", stamps.ToArray());
        }
    }
}
