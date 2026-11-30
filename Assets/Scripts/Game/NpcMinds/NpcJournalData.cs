// NPC Minds - the journal's book of entries: gathers every source once per opening, counts what is active per category,
// and answers the list for a category, filter and search, plus what needs the player's attention.
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcJournalData
    {
        public static List<JEntry> All = new List<JEntry>();

        public static void Refresh()
        {
            var all = new List<JEntry>();
            Try(all, NpcJournalQuests.AddStory, "story");
            Try(all, NpcJournalQuests.AddQuests, "quests");
            Try(all, NpcJournalQuests.AddCase, "mystery");
            Try(all, NpcJournalQuests.AddPlans, "plans");
            Try(all, NpcJournalQuests.AddPromises, "promises");
            Try(all, NpcJournalQuests.AddLeads, "leads");
            Try(all, NpcJournalWorld.AddPeople, "people");
            Try(all, NpcJournalWorld.AddCity, "city");
            Try(all, NpcJournalEvents.AddEvents, "events");
            Try(all, NpcJournalEvents.AddHistory, "history");
            // Reason: T7.08 - tag reported claims that clash with confirmed town records.
            try { NpcLegible.MarkDisputes(all); }
            catch (Exception ex) { Debug.LogWarning("NPC Minds journal (disputes): " + ex.Message); }
            foreach (JEntry e in all)
            {
                if (e.Cat == JCat.History)
                    e.Open = false;
                e.Search = SearchText(e);
            }
            All = all;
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
            return sb.ToString().ToLowerInvariant();
        }

        /// <summary>Entries of one category for filter 0 (active), 1 (closed) or 2 (all), matching the search.</summary>
        public static List<JEntry> List(JCat cat, int filter, string search)
        {
            string q = (search ?? "").Trim().ToLowerInvariant();
            var rows = All.FindAll(e => (cat == JCat.Overview || e.Cat == cat) && Passes(e, cat, filter) && (q.Length == 0 || Matches(e, q)));
            rows.Sort((a, b) => Order(b).CompareTo(Order(a)));
            return rows;
        }

        static bool Passes(JEntry e, JCat cat, int filter)
        {
            if (cat == JCat.History)
                return filter == 0 || (filter == 1 ? e.Status == JStatus.Done : e.Status == JStatus.Failed || e.Status == JStatus.Cancelled);
            return filter == 2 || (filter == 0 ? e.Open : !e.Open);
        }

        static bool Matches(JEntry e, string q)
        {
            foreach (string word in q.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                if (!e.Search.Contains(word))
                    return false;
            return true;
        }

        /// <summary>Urgent first, then the newest.</summary>
        static int Order(JEntry e)
        {
            int day = Math.Max(Math.Max(e.EventDay, e.Received), 0);
            return (e.Attention.Length > 0 || IsTracked(e) ? 1 << 24 : 0) + (e.Status == JStatus.Urgent ? 1 << 23 : 0) + day;
        }

        public static int Count(JCat cat)
        {
            int n = 0;
            foreach (JEntry e in All)
                if (e.Cat == cat && (cat == JCat.History || e.Open))
                    n++;
            return n;
        }

        /// <summary>Urgent requests, close deadlines and what the player tracks - only open ones.</summary>
        public static List<JEntry> Attention()
        {
            var rows = All.FindAll(e => e.Open && (e.Attention.Length > 0 || IsTracked(e)));
            rows.Sort((a, b) => Order(b).CompareTo(Order(a)));
            return rows;
        }

        public static JEntry Find(string id)
        {
            return string.IsNullOrEmpty(id) ? null : All.Find(e => e.Id == id);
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
            NpcWorldStore.Save();
        }
    }
}
