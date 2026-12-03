// NPC Minds - gathers the journal's entries from the live game and simulation, and answers the window's questions:
// the entries of a chapter (status filter, town, topic, search words), what needs attention, which entry an id, a
// person's name, a town or a town-journal line belongs to (so entries can link to each other), and the tracked ones.
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using DaggerfallWorkshop.Game;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using FullSerializer;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static class NpcJournalData
    {
        public static List<JEntry> All = new List<JEntry>();

        /// <summary>Changes whenever the entries do, so lists and pages laid out for the old ones are made again.</summary>
        public static int Stamp;

        static Dictionary<string, JEntry> byId = new Dictionary<string, JEntry>();
        static Dictionary<string, string> links = new Dictionary<string, string>();
        static readonly Dictionary<JCat, int> counts = new Dictionary<JCat, int>();
        static readonly Dictionary<JCat, List<string>> towns = new Dictionary<JCat, List<string>>();
        static List<JEntry> attention;
        static string hereTown = "";

        public static void Refresh()
        {
            var all = new List<JEntry>();
            float began = Time.realtimeSinceStartup;
            links = new Dictionary<string, string>();
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            hereTown = gps != null && gps.CurrentLocation.Loaded ? gps.CurrentLocation.Name : "";
            Try(all, NpcJournalDays.Index, "story log");
            Try(all, NpcJournalQuests.AddStory, "story");
            Try(all, NpcJournalQuests.AddQuests, "quests");
            Try(all, NpcJournalQuests.AddCase, "mystery");
            Try(all, NpcJournalQuests.AddPlans, "plans");
            Try(all, NpcJournalQuests.AddPromises, "promises");
            Try(all, NpcJournalQuests.AddLeads, "leads");
            Try(all, NpcJournalPeople.AddPeople, "people");
            Try(all, NpcJournalWorld.AddCity, "city");
            Try(all, NpcJournalEvents.AddEvents, "events");
            Try(all, NpcJournalDays.AddDays, "days");
            Try(all, NpcJournalEvents.AddHistory, "history");
            Try(all, NpcJournalTownsfolk.Add, "townsfolk");
            // Reason: T7.08 - tag reported claims that clash with confirmed town records.
            try { NpcLegible.MarkDisputes(all); }
            catch (Exception ex) { Debug.LogWarning("NPC Minds journal (disputes): " + ex.Message); }
            var ids = new Dictionary<string, JEntry>();
            counts.Clear();
            int seq = 0;
            foreach (JEntry e in all)
            {
                e.Seq = seq++;
                if (e.Cat == JCat.History)
                    e.Open = false;
                e.Search = SearchText(e);
                ids[e.Id] = e;
                // Reason: a day or a finished entry is never "open", yet its chapter's count is what it holds.
                if (e.Open || e.Cat == JCat.History || e.Cat == JCat.Days)
                {
                    int n;
                    counts.TryGetValue(e.Cat, out n);
                    counts[e.Cat] = n + 1;
                }
            }
            byId = ids;
            All = all;
            attention = null;
            towns.Clear();
            Stamp++;
            float took = (Time.realtimeSinceStartup - began) * 1000f;
            // Reason: the journal is gathered each time it opens; a slow one must show in the log, not be guessed at.
            if (took > 150f)
                Debug.Log("NPC Minds journal: " + all.Count + " entries gathered in " + took.ToString("0") + " ms.");
        }

        static void Try(List<JEntry> all, Action<List<JEntry>> add, string what)
        {
            try { add(all); }
            catch (Exception ex) { Debug.LogWarning("NPC Minds journal (" + what + "): " + ex.Message); }
        }

        static string SearchText(JEntry e)
        {
            var sb = new StringBuilder();
            sb.Append(e.Title).Append(' ').Append(e.Summary).Append(' ').Append(e.Description).Append(' ').Append(e.Location).Append(' ').Append(e.Source);
            foreach (string p in e.People)
                sb.Append(' ').Append(p);
            foreach (KeyValuePair<string, string> f in e.Facts)
                sb.Append(' ').Append(f.Value);
            foreach (JUpdate u in e.Updates)
                sb.Append(' ').Append(u.Text);
            if (e.Topic >= 0)
                sb.Append(' ').Append(NpcJournalTopics.Names[e.Topic]);
            if (e.EventDay >= 0)
                sb.Append(' ').Append(NpcJournalText.DayName(e.EventDay));
            return sb.ToString().ToLowerInvariant();
        }

        // ---- Links between entries: a builder names what it made, another asks for it by that name ----

        public static void Link(string kind, string key, string id)
        {
            if (!string.IsNullOrEmpty(key))
                links[kind + ":" + key] = id;
        }

        /// <summary>The id of the entry for a person ("person"), a town ("town", "Region|Town"), a day ("day") or a
        /// town-journal line ("line", see LineKey) - "" when the journal has no such entry.</summary>
        public static string IdOf(string kind, string key)
        {
            string id;
            return !string.IsNullOrEmpty(key) && links.TryGetValue(kind + ":" + key, out id) ? id : "";
        }

        /// <summary>The name a town-journal line is known by: its town, day and first words.</summary>
        public static string LineKey(string town, int day, string text)
        {
            text = (text ?? "").Replace('|', '/').Replace("\r", "").Replace('\n', ' ').Trim();
            return town + "|" + day + "|" + (text.Length > 140 ? text.Substring(0, 140) : text);
        }

        /// <summary>
        /// Entries of one chapter for filter 0 (active), 1 (closed) or 2 (all) - History and Days name their own
        /// three - in one town ("" = every town), of one topic (-1 = any), of one day (-1 = any), matching the search words.
        /// </summary>
        public static List<JEntry> List(JCat cat, int filter, string search, string town = "", int topic = -1, int day = -1)
        {
            string q = (search ?? "").Trim().ToLowerInvariant();
            string[] words = q.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var rows = All.FindAll(e => (cat == JCat.Overview || e.Cat == cat) && Passes(e, cat, filter) &&
                                        (town.Length == 0 || e.Town == town) && (topic < 0 || e.Topic == topic) &&
                                        (day < 0 || (e.EventDay >= 0 ? e.EventDay : e.Received) == day) &&
                                        (words.Length == 0 || Matches(e, words)));
            if (cat == JCat.City)
                // Reason: a town's council is the way into its matters - it stands first under the town's heading.
                rows.Sort((a, b) => a.Town != b.Town && town.Length == 0 ? string.CompareOrdinal(TownRank(a.Town), TownRank(b.Town))
                                  : IsCouncil(a) != IsCouncil(b) ? (IsCouncil(a) ? -1 : 1) : Newest(a, b));
            else if (cat == JCat.Townsfolk)
                // Reason: families are written in household order; newest-first would split them.
                rows.Sort((a, b) => a.Seq.CompareTo(b.Seq));
            else
                rows.Sort(Newest);
            return rows;
        }

        static bool IsCouncil(JEntry e) { return e.Id.StartsWith("town:", StringComparison.Ordinal); }

        /// <summary>Newest first; entries of the same time keep the order they were recorded in, last one first.</summary>
        static int Newest(JEntry a, JEntry b)
        {
            long x = Order(a), y = Order(b);
            return x != y ? y.CompareTo(x) : b.Seq.CompareTo(a.Seq);
        }

        static bool Passes(JEntry e, JCat cat, int filter)
        {
            if (cat == JCat.History)
                return filter == 0 || (filter == 1 ? e.Status == JStatus.Done : e.Status == JStatus.Failed || e.Status == JStatus.Cancelled);
            if (cat == JCat.Days)
                return filter == 0 || (filter == 1 ? e.Open : e.Status == JStatus.Done);
            if (cat == JCat.Townsfolk)
                return filter == 0 || (filter == 1 ? e.Status == JStatus.Info : e.Status != JStatus.Info);
            // Reason: the search box on the Contents looks through everything, also what is over.
            return cat == JCat.Overview || filter == 2 || (filter == 0 ? e.Open : !e.Open);
        }

        static bool Matches(JEntry e, string[] words)
        {
            foreach (string word in words)
                if (!e.Search.Contains(word))
                    return false;
            return true;
        }

        /// <summary>The town the player is in first, then by name.</summary>
        static string TownRank(string town)
        {
            return (town == hereTown ? "0" : "1") + town;
        }

        /// <summary>Urgent and tracked first, then the newest (to the minute, where the hour is known).</summary>
        static long Order(JEntry e)
        {
            long day = Math.Max(Math.Max(e.EventDay, e.Received), 0);
            return (Pinned(e) ? 1L << 42 : 0) + (e.Status == JStatus.Urgent ? 1L << 41 : 0) + day * 1440L + Math.Max(e.Minute, 0);
        }

        /// <summary>Shown above the dated entries of its chapter: it needs the player, or the player tracks it.</summary>
        public static bool Pinned(JEntry e)
        {
            return e.Attention.Length > 0 || IsTracked(e);
        }

        /// <summary>The towns that have entries in a chapter: the one the player is in first, then by name.</summary>
        public static List<string> Towns(JCat cat)
        {
            List<string> list;
            if (towns.TryGetValue(cat, out list))
                return list;
            list = new List<string>();
            foreach (JEntry e in All)
                if (e.Cat == cat && e.Town.Length > 0 && !list.Contains(e.Town))
                    list.Add(e.Town);
            list.Sort((a, b) => string.CompareOrdinal(TownRank(a), TownRank(b)));
            towns[cat] = list;
            return list;
        }

        public static int Count(JCat cat)
        {
            int n;
            return counts.TryGetValue(cat, out n) ? n : 0;
        }

        /// <summary>Urgent requests, close deadlines and what the player tracks - only open ones.</summary>
        public static List<JEntry> Attention()
        {
            if (attention == null)
            {
                attention = All.FindAll(e => e.Open && Pinned(e));
                attention.Sort(Newest);
            }
            return attention;
        }

        public static JEntry Find(string id)
        {
            JEntry e;
            return !string.IsNullOrEmpty(id) && byId.TryGetValue(id, out e) ? e : null;
        }

        public static bool IsTracked(JEntry e)
        {
            return NpcWorldStore.World.JournalTracked.Contains(e.Id);
        }

        public static void ToggleTrack(JEntry e)
        {
            List<string> t = NpcWorldStore.World.JournalTracked;
            if (!t.Remove(e.Id))
                t.Add(e.Id);
            // Reason: ids of entries that no longer exist would pile up in the save forever.
            t.RemoveAll(id => Find(id) == null);
            attention = null;
            Stamp++;
            NpcWorldStore.Save();
        }
    }
}
