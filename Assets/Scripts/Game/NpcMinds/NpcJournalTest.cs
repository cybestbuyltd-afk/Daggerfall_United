// NPC Minds - test help for the journal: an unattended run ("-npcjournal") opens the book and asks for each spread
// in turn - a chapter's list, an entry, each page of that entry, a link followed, a search - so pictures of the
// whole journal can be checked without anyone at the keyboard.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public partial class NpcJournalWindow
    {
        static NpcJournalWindow testWindow;               // the journal that is open (set when it is pushed)
        static int testPages = 1;                         // pages of the entry drawn last

        /// <summary>The filter chip of a chapter that shows everything in it.</summary>
        public static int TestAll(int chapter)
        {
            return chapter == (int)JCat.Days || chapter == (int)JCat.History || chapter == (int)JCat.Townsfolk ? 0 : 2;
        }

        /// <summary>
        /// Shows a chapter the way clicks would: its number, the filter chip (-1 = as it is), the Nth entry of
        /// its list (-1 = none chosen). Returns what is shown, for the log.
        /// </summary>
        public static string TestShow(int chapter, int filter, int row)
        {
            NpcJournalData.Refresh();
            cat = (JCat)Mathf.Clamp(chapter, 0, NpcJournalText.CatNames.Length - 1);
            search = "";
            townFilter = "";
            topicFilter = -1;
            dayFilter = -1;
            trail.Clear();
            int ci = (int)cat;
            if (filter >= 0 && filter < NpcJournalText.Filters(cat).Length)
                filters[ci] = filter;
            listPage[cat] = 0;
            detailPage = false;
            picked.Remove(cat);
            List<JEntry> rows = cat == JCat.Overview ? NpcJournalData.Attention() : NpcJournalData.List(cat, filters[ci], "");
            string shown = "";
            if (cat != JCat.Overview && row >= 0 && row < rows.Count)
            {
                picked[cat] = rows[row].Id;
                entryPage.Remove(rows[row].Id);
                detailPage = true;
                revealPick = true;
                shown = " entry='" + rows[row].Title + "'";
            }
            return NpcJournalText.CatNames[ci] + " filter=" + NpcJournalText.Filters(cat)[filters[ci]] + " rows=" + rows.Count + shown;
        }

        /// <summary>How many pages the entry on the right page has (known once it was drawn).</summary>
        public static int TestPages()
        {
            return testPages;
        }

        /// <summary>Turns the open entry to a page (0 = the first). Returns what is shown, for the log.</summary>
        public static string TestPage(int page)
        {
            string id;
            if (!picked.TryGetValue(cat, out id) || NpcJournalData.Find(id) == null)
                return "no entry is open";
            entryPage[id] = Mathf.Clamp(page, 0, Mathf.Max(0, testPages - 1));
            return "'" + NpcJournalData.Find(id).Title + "' page " + (entryPage[id] + 1) + " of " + testPages;
        }

        /// <summary>Follows the first link of the open entry, as a click on that line would. "" when it has none.</summary>
        public static string TestFollow()
        {
            string id;
            JEntry e = picked.TryGetValue(cat, out id) ? NpcJournalData.Find(id) : null;
            if (e == null || testWindow == null)
                return "";
            // The last link first: on a day's page that is the list of a town's events of that day
            for (int si = e.Sections.Count - 1; si >= 0; si--)
                for (int li = e.Sections[si].Lines.Count - 1; li >= 0; li--)
                {
                    JLine l = e.Sections[si].Lines[li];
                    if (!testWindow.LinkOk(l.Link, e))
                        continue;
                    testWindow.Follow(l.Link);
                    JEntry to = NpcJournalData.Find(l.Link);
                    return "from '" + e.Title + "' (" + e.Sections[si].Title + ") to " + (to != null ? "'" + to.Title + "'" : l.Link) + " in " + NpcJournalText.CatNames[(int)cat] +
                           ", back trail " + trail.Count;
                }
            return "";
        }

        /// <summary>Goes back the way a right click would. Returns what is shown, for the log.</summary>
        public static string TestBack()
        {
            if (testWindow == null)
                return "";
            testWindow.Back(false);
            string id;
            JEntry e = picked.TryGetValue(cat, out id) ? NpcJournalData.Find(id) : null;
            return NpcJournalText.CatNames[(int)cat] + (e != null && detailPage ? " entry='" + e.Title + "'" : "") + ", back trail " + trail.Count;
        }

        /// <summary>Types words into the search box of the Contents. Returns how many entries match.</summary>
        public static string TestSearch(string words)
        {
            cat = JCat.Overview;
            detailPage = false;
            trail.Clear();
            search = words ?? "";
            return "search '" + search + "' matches=" + NpcJournalData.List(JCat.Overview, 0, search).Count;
        }

        /// <summary>Narrows the Events chapter to a town (the Nth of its chooser, -1 = all) and a topic (-1 = any).</summary>
        public static string TestNarrow(int town, int topic)
        {
            cat = JCat.Events;
            search = "";
            detailPage = false;
            filters[(int)cat] = TestAll((int)cat);
            listPage[cat] = 0;
            List<string> towns = NpcJournalData.Towns(cat);
            townFilter = town >= 0 && town < towns.Count ? towns[town] : "";
            topicFilter = topic >= 0 && topic < NpcJournalTopics.Names.Length ? topic : -1;
            return "Events town='" + townFilter + "' topic='" + (topicFilter >= 0 ? NpcJournalTopics.Names[topicFilter] : "") + "' rows=" +
                   NpcJournalData.List(cat, filters[(int)cat], "", townFilter, topicFilter).Count;
        }

        /// <summary>How many entries each chapter holds, open and in all.</summary>
        public static string TestCounts()
        {
            float began = Time.realtimeSinceStartup;
            NpcJournalData.Refresh();
            var sb = new System.Text.StringBuilder("gathered in " + ((Time.realtimeSinceStartup - began) * 1000f).ToString("0") + " ms - ");
            for (int i = 1; i < NpcJournalText.CatNames.Length; i++)
            {
                JCat c = (JCat)i;
                int all = NpcJournalData.All.FindAll(e => e.Cat == c).Count;
                sb.Append(i > 1 ? ", " : "").Append(NpcJournalText.CatNames[i]).Append(' ').Append(NpcJournalData.Count(c)).Append('/').Append(all);
            }
            return sb.ToString();
        }
    }
}
