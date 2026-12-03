// NPC Minds - a chapter's left page: the Contents link, the chapter title, search, the status filters and the town
// and topic choosers, then the chapter's entries split into pages (Previous / Next, PgUp / PgDn, the mouse wheel).
// Events are grouped under a heading per day and the city's matters under a heading per town, so a long chapter
// can be read down instead of row by row. Also the entry rows shared with the Contents spread.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public partial class NpcJournalWindow
    {
        // Reason: kept across openings, so each chapter comes back on the page the player left it.
        static readonly Dictionary<JCat, int> listPage = new Dictionary<JCat, int>();
        static bool revealPick;                         // show the page that holds the chosen entry (picked elsewhere)
        static string townFilter = "";                  // "" = every town (People, City and Events)
        static int topicFilter = -1;                    // -1 = any topic (Events)
        static int dayFilter = -1;                      // -1 = any day (Events; set by a day's page, cleared by its chip)
        int listPages = 1;

        // Reason: a chapter can hold thousands of entries; filtering, sorting and measuring them on every frame made
        // the book slow. They are gathered once and kept until the chapter, a filter, the size or the data changes.
        string listKey = "";
        List<JEntry> listRows = new List<JEntry>();
        List<int> listStarts = new List<int> { 0 };

        static bool HasTowns(JCat c) { return c == JCat.People || c == JCat.City || c == JCat.Events; }

        /// <summary>The town the open chapter is narrowed to ("" = all, also when the chosen town has nothing here).</summary>
        string Town
        {
            get { return HasTowns(cat) && townFilter.Length > 0 && NpcJournalData.Towns(cat).Contains(townFilter) ? townFilter : ""; }
        }

        int Topic { get { return cat == JCat.Events ? topicFilter : -1; } }

        int DayOnly { get { return cat == JCat.Events ? dayFilter : -1; } }

        void DrawChapter(Rect r)
        {
            int ci = (int)cat;
            float x = r.x, w = r.width;
            float y = BackLink(r, "\u2039  Contents", () => GoTo(JCat.Overview)) + S(6);
            NpcJournalStyle.Icon(new Rect(x, y, S(44), S(44)), cat, NpcJournalStyle.Ink);
            float tx = x + S(56), tw = w - S(56);
            string title = NpcJournalText.CatNames[ci];
            float th = NpcJournalStyle.Height(title, JFont.Title, tw);
            NpcJournalStyle.Text(new Rect(tx, y, tw, th + S(4)), title, JFont.Title, NpcJournalStyle.Ink);
            float bh = NpcJournalStyle.Height(NpcJournalText.CatBlurbs[ci], JFont.Small, tw);
            // Reason: the title face hangs its tails ("y", "p") below the measured height - the blurb sat on them.
            NpcJournalStyle.Text(new Rect(tx, y + th + S(5), tw, bh + S(4)), NpcJournalText.CatBlurbs[ci], JFont.Small, NpcJournalStyle.InkSoft);
            y += Mathf.Max(S(48), th + bh + S(5)) + S(10);
            y = SearchBox(new Rect(x, y, w, S(42)), r) + S(8);
            y = Filters(x, y, w, r) + S(6);
            NpcJournalBook.Flourish(x, y, w);
            y += S(10);
            float pagerH = S(52);
            DrawList(new Rect(x, y, w, r.yMax - y - pagerH - S(6)));
            DrawPager(new Rect(x, r.yMax - pagerH, w, pagerH));
        }

        /// <summary>The status chips, then (where the chapter has them) the town and topic choosers; they wrap.</summary>
        float Filters(float x, float y, float w, Rect view)
        {
            int ci = (int)cat;
            string[] names = NpcJournalText.Filters(cat);
            float fx = x, h = S(38);
            for (int i = 0; i < names.Length; i++)
            {
                float fw = NpcJournalStyle.Width(names[i], JFont.Small) + S(26);
                Flow(ref fx, ref y, x, w, fw, h);
                Rect chip = new Rect(fx, y, fw, h);
                bool on = filters[ci] == i;
                string id = "filter:" + i;
                if (on)
                    NpcJournalStyle.Fill(chip, NpcJournalBook.Ribbon);
                else
                {
                    if (IsHot(id)) NpcJournalStyle.Fill(chip, NpcJournalStyle.Hover);
                    NpcJournalStyle.Outline(chip, NpcJournalStyle.Line, Mathf.Max(1f, S(1)));
                }
                NpcJournalStyle.Text(chip, names[i], JFont.Small, on ? NpcJournalStyle.NavText : NpcJournalStyle.Ink, TextAnchor.MiddleCenter);
                int pick = i;
                Add(id, chip, view, null, () => { filters[ci] = pick; listPage[cat] = 0; });
                fx += fw + S(8);
            }
            if (HasTowns(cat))
            {
                List<string> towns = NpcJournalData.Towns(cat);
                if (towns.Count > 1)
                {
                    int at = towns.IndexOf(Town);
                    Chooser("town", ref fx, ref y, x, w, h, view, at < 0 ? "All towns" : towns[at], at >= 0, step =>
                    {
                        // -1 is "all towns"; stepping past either end comes back round to it
                        int next = at + step;
                        townFilter = next < -1 ? towns[towns.Count - 1] : next >= towns.Count || next < 0 ? "" : towns[next];
                        listPage[cat] = 0;
                    });
                }
            }
            if (cat == JCat.Events)
                Chooser("topic", ref fx, ref y, x, w, h, view, topicFilter < 0 ? "Any topic" : NpcJournalTopics.Names[topicFilter], topicFilter >= 0, step =>
                {
                    int n = NpcJournalTopics.Names.Length;
                    topicFilter = (topicFilter + 1 + step + n + 1) % (n + 1) - 1;
                    listPage[cat] = 0;
                });
            if (DayOnly >= 0)
            {
                // Reason: a day's page sends the reader here for one town on one day - the chip says so and lifts it.
                string only = "Only " + NpcDays.Label(dayFilter) + "  \u2715";
                float dw = NpcJournalStyle.Width(only, JFont.Small) + S(26);
                Flow(ref fx, ref y, x, w, dw, h);
                Rect chip = new Rect(fx, y, dw, h);
                NpcJournalStyle.Fill(chip, IsHot("filter:day") ? NpcJournalStyle.Hover : new Color(0.47f, 0.11f, 0.09f, 0.16f));
                NpcJournalStyle.Outline(chip, NpcJournalBook.Ribbon, Mathf.Max(1f, S(1)));
                NpcJournalStyle.Text(chip, only, JFont.Small, NpcJournalStyle.Ink, TextAnchor.MiddleCenter);
                Add("filter:day", chip, view, null, () => { dayFilter = -1; listPage[cat] = 0; });
            }
            return y + h;
        }

        /// <summary>Moves to the next line when the next control does not fit beside the last one.</summary>
        void Flow(ref float fx, ref float y, float x, float w, float need, float h)
        {
            if (fx > x && fx + need > x + w)
            {
                fx = x;
                y += h + S(6);
            }
        }

        /// <summary>A "< value >" control: the arrows step through the choices, the name steps forward.</summary>
        void Chooser(string name, ref float fx, ref float y, float x, float w, float h, Rect view, string value, bool on, System.Action<int> step)
        {
            float arrow = S(30), fw = Mathf.Min(NpcJournalStyle.Width(value, JFont.Small) + S(20) + 2 * arrow, w);
            Flow(ref fx, ref y, x, w, fw, h);
            Rect box = new Rect(fx, y, fw, h), prev = new Rect(fx, y, arrow, h), next = new Rect(box.xMax - arrow, y, arrow, h);
            Rect mid = new Rect(prev.xMax, y, fw - 2 * arrow, h);
            string id = "choose:" + name;
            if (on)
                NpcJournalStyle.Fill(box, new Color(0.47f, 0.11f, 0.09f, 0.16f));
            if (IsHot(id + ":prev")) NpcJournalStyle.Fill(prev, NpcJournalStyle.Hover);
            if (IsHot(id + ":next") || IsHot(id)) NpcJournalStyle.Fill(next, NpcJournalStyle.Hover);
            NpcJournalStyle.Outline(box, on ? NpcJournalBook.Ribbon : NpcJournalStyle.Line, Mathf.Max(1f, S(1)));
            NpcJournalStyle.Text(prev, "\u2039", JFont.BodyBold, NpcJournalStyle.InkSoft, TextAnchor.MiddleCenter);
            NpcJournalStyle.Text(next, "\u203A", JFont.BodyBold, NpcJournalStyle.InkSoft, TextAnchor.MiddleCenter);
            NpcJournalStyle.Text(mid, NpcJournalStyle.Fit(value, JFont.Small, mid.width, 1), JFont.Small, NpcJournalStyle.Ink, TextAnchor.MiddleCenter);
            Add(id + ":prev", prev, view, null, () => step(-1));
            Add(id, mid, view, null, () => step(1));
            Add(id + ":next", next, view, null, () => step(1));
            fx += fw + S(8);
        }

        /// <summary>The heading a row stands under ("" = this chapter has none).</summary>
        string GroupOf(JEntry e)
        {
            if (cat == JCat.Events)
            {
                if (NpcJournalData.Pinned(e))
                    return "Needs you, or tracked";
                int day = e.EventDay >= 0 ? e.EventDay : e.Received;
                if (day < 0)
                    return "Not dated";
                int ago = NpcProfileStore.CurrentDay() - day;
                return NpcJournalText.DayName(day) + (ago == 0 ? "  \u00B7  Today" : ago == 1 ? "  \u00B7  Yesterday" : "");
            }
            if (cat == JCat.City && Town.Length == 0)
                return e.Town.Length > 0 ? e.Town : "Elsewhere";
            if (cat == JCat.Townsfolk)
                return e.Group ?? "";
            return "";
        }

        float GroupHeight { get { return NpcJournalStyle.Size(JFont.Small) + S(20); } }

        /// <summary>Gathers the chapter's rows and measures where its pages break, once for each change.</summary>
        void EnsureList(Rect r)
        {
            string key = (int)cat + "|" + filters[(int)cat] + "|" + search + "|" + Town + "|" + Topic + "|" + DayOnly + "|" + (int)r.width + "|" + (int)r.height + "|" + NpcJournalData.Stamp;
            if (key == listKey)
                return;
            listKey = key;
            listRows = NpcJournalData.List(cat, filters[(int)cat], search, Town, Topic, DayOnly);
            listStarts = new List<int> { 0 };
            float used = 0f;
            string last = null;
            for (int i = 0; i < listRows.Count; i++)
            {
                string g = GroupOf(listRows[i]);
                float rh = RowHeight(listRows[i], r.width, false);
                float need = rh + (g.Length > 0 && (used == 0f || g != last) ? GroupHeight : 0f);
                if (used > 0f && used + need > r.height)
                {
                    listStarts.Add(i);
                    used = 0f;
                    need = rh + (g.Length > 0 ? GroupHeight : 0f);
                }
                used += need;
                last = g;
            }
        }

        /// <summary>The entries that fit on the current page. The page breaks are measured on the real row heights.</summary>
        void DrawList(Rect r)
        {
            listRect = r;
            EnsureList(r);
            List<JEntry> rows = listRows;
            List<int> starts = listStarts;
            listPages = starts.Count;
            int page = ListPage;
            if (revealPick)
            {
                revealPick = false;
                int at = rows.FindIndex(e => e.Id == Picked);
                if (at >= 0)
                    page = starts.FindLastIndex(s => s <= at);
            }
            page = Mathf.Clamp(page, 0, listPages - 1);
            listPage[cat] = page;
            NpcJournalStyle.Clip(r);
            if (rows.Count == 0)
                DrawEmpty(new Rect(r.x, r.y + S(10), r.width, r.height));
            int end = page + 1 < starts.Count ? starts[page + 1] : rows.Count;
            float y = r.y;
            string last = null;
            for (int i = rows.Count == 0 ? 0 : starts[page]; i < end; i++)
            {
                string g = GroupOf(rows[i]);
                if (g.Length > 0 && g != last)
                {
                    DrawGroup(new Rect(r.x, y, r.width, GroupHeight), g);
                    y += GroupHeight;
                }
                last = g;
                float rh = RowHeight(rows[i], r.width, false);
                DrawRow(rows[i], new Rect(r.x, y, r.width, rh), r, null, false);
                y += rh;
            }
            NpcJournalStyle.EndClip();
        }

        void DrawGroup(Rect r, string name)
        {
            NpcJournalStyle.Fill(new Rect(r.x, r.y + S(4), r.width, r.height - S(6)), new Color(0.47f, 0.11f, 0.09f, 0.1f));
            NpcJournalStyle.Fill(new Rect(r.x, r.y + S(4), S(5), r.height - S(6)), NpcJournalBook.Ribbon);
            NpcJournalStyle.Text(new Rect(r.x + S(14), r.y + S(4), r.width - S(20), r.height - S(6)),
                NpcJournalStyle.Fit(name, JFont.Small, r.width - S(20), 1), JFont.Small, NpcJournalStyle.Ink, TextAnchor.MiddleLeft);
        }

        int ListPage
        {
            get { int p; return listPage.TryGetValue(cat, out p) ? p : 0; }
        }

        void TurnListPage(int dir)
        {
            int p = Mathf.Clamp(ListPage + dir, 0, listPages - 1);
            if (p == ListPage)
                return;
            listPage[cat] = p;
            StartFlip(dir > 0);
        }

        void DrawPager(Rect r)
        {
            int page = ListPage, n = listRows.Count;
            string count = n + (n == 1 ? " entry" : " entries");
            if (listPages <= 1)
            {
                if (n > 0)
                    NpcJournalStyle.Text(new Rect(r.x, r.yMax - S(46), r.width, S(46)), count, JFont.Small, NpcJournalStyle.InkFaint, TextAnchor.MiddleCenter);
                return;
            }
            float bw = Mathf.Min(S(150), r.width * 0.3f), bh = S(46), y = r.yMax - bh;
            Rect prev = new Rect(r.x, y, bw, bh), next = new Rect(r.xMax - bw, y, bw, bh);
            NpcJournalBook.Button(prev, "\u2039  Previous", IsHot("page:prev"), page > 0);
            NpcJournalBook.Button(next, "Next  \u203A", IsHot("page:next"), page < listPages - 1);
            Add("page:prev", prev, r, null, () => TurnListPage(-1), page > 0, "This is the first page.");
            Add("page:next", next, r, null, () => TurnListPage(1), page < listPages - 1, "This is the last page.");
            NpcJournalStyle.Text(new Rect(prev.xMax, y, next.x - prev.xMax, bh), "Page " + (page + 1) + " of " + listPages + "\n" + count, JFont.Small, NpcJournalStyle.InkSoft, TextAnchor.MiddleCenter);
        }

        void DrawEmpty(Rect r)
        {
            int f = filters[(int)cat];
            string text = search.Trim().Length > 0 ? "No entry here matches \"" + search.Trim() + "\". Clear the search or choose another filter."
                : Town.Length > 0 || Topic >= 0 || DayOnly >= 0 ? "Nothing here for " + (Town.Length > 0 ? Town : DayOnly >= 0 ? "this day" : "this topic") + " with these filters. Step the chooser back to all."
                : NpcJournalEmpty.Text(cat, f);
            NpcJournalStyle.Icon(new Rect(r.x + (r.width - S(80)) / 2, r.y + S(20), S(80), S(80)), cat, NpcJournalStyle.InkFaint);
            float h = NpcJournalStyle.Height(text, JFont.Body, r.width - S(40));
            NpcJournalStyle.Text(new Rect(r.x + S(20), r.y + S(116), r.width - S(40), h + S(4)), text, JFont.Body, NpcJournalStyle.InkSoft, TextAnchor.UpperCenter);
        }

        /// <summary>Where and when, short: the day heading or the entry's own page gives the full date.</summary>
        string Meta(JEntry e, bool showCat)
        {
            int day = e.EventDay >= 0 ? e.EventDay : e.Received;
            string where = e.Town.Length > 0 ? e.Town : e.Location;
            if (e.Cat == JCat.Events && !showCat)
            {
                // Under a day heading: the hour, the town and what it is about
                string hour = NpcJournalText.Hour(e.Minute);
                string topic = e.Topic >= 0 ? NpcJournalTopics.Names[e.Topic] : "";
                return Join(Join(Join(hour, where), topic), e.Times > 1 ? "\u00D7" + e.Times : "");
            }
            if (e.Cat == JCat.Days || e.Cat == JCat.Townsfolk)
                return e.Summary;
            // Reason: the city's matters stand under their town's heading - the row need not name the town again.
            if (e.Cat == JCat.City && !showCat && Town.Length == 0)
                return NpcJournalText.WhenShort(day);
            return Join(where, NpcJournalText.WhenShort(day));
        }

        static string Join(string a, string b)
        {
            return a.Length > 0 && b.Length > 0 ? a + "  \u00B7  " + b : a + b;
        }

        /// <summary>An event that simply happened needs no status pill on every row; anything else says what it is.</summary>
        static bool ShowPill(JEntry e, bool showCat)
        {
            return showCat || e.Cat != JCat.Events || e.Status != JStatus.Confirmed;
        }

        float RowHeight(JEntry e, float w, bool showCat)
        {
            // Reason: the very width DrawRow writes in - two pixels less here and a title was measured on two lines
            // but drawn on one, leaving a gap under it.
            float tw = w - S(16) - (showCat ? S(48) : 0f) - S(12);
            float h = S(8) + NpcJournalStyle.Height(NpcJournalStyle.Fit(e.Title, JFont.BodyBold, tw, 2), JFont.BodyBold, tw) + S(4);
            float pw = ShowPill(e, showCat) ? NpcJournalStyle.Width(NpcJournalText.Label(e), JFont.Small) + S(40) : 0f;
            string meta = NpcJournalStyle.Fit(Meta(e, showCat), JFont.Small, tw - pw, 1);
            if (pw > 0f || meta.Length > 0)
                h += Mathf.Max(pw > 0f ? NpcJournalStyle.PillHeight : 0f, NpcJournalStyle.Height(meta, JFont.Small, tw - pw)) + S(2);
            string sub = SubLine(e, showCat);
            if (sub.Length > 0)
                h += S(2) + NpcJournalStyle.Height(NpcJournalStyle.Fit(sub, JFont.Small, tw, 1), JFont.Small, tw);
            return h + S(8);
        }

        string SubLine(JEntry e, bool showCat)
        {
            // Reason: the row already shows the title, status pill and date - repeating them buried the useful line.
            string att = e.Attention == e.Title ? "Needs you" : e.Attention;
            string s = att.Length > 0 ? "\u2691 " + att : NpcJournalData.IsTracked(e) ? "\u2691 Tracked" : "";
            if (showCat)
                return Join(s, NpcJournalText.CatNames[(int)e.Cat]);
            string sum = e.Cat == JCat.Events || e.Cat == JCat.Days ? "" : e.Summary;
            // Reason: "Built - 100% - Built for X" under a "Built" pill said the status twice.
            string label = NpcJournalText.Label(e) + " - ";
            if (sum.StartsWith(label, System.StringComparison.Ordinal))
                sum = NpcJournalText.Cap(sum.Substring(label.Length));
            if (sum == e.Title || sum == e.StatusText || sum == NpcJournalText.Label(e) || (sum.Length > 0 && Meta(e, false).Contains(sum)))
                sum = "";
            return Join(s, sum);
        }

        void DrawRow(JEntry e, Rect r, Rect view, string area, bool showCat)
        {
            string id = "row:" + e.Id;
            JEntry pick = e;
            Add(id, r, view, area, () => Pick(pick, showCat));
            // Reason: a long list holds hundreds of rows; rows out of sight are only registered, not drawn.
            if (r.yMax < view.y || r.y > view.yMax)
                return;
            bool on = !showCat && Picked == e.Id;
            if (on)
            {
                NpcJournalStyle.Fill(r, NpcJournalStyle.Pick);
                NpcJournalStyle.Fill(new Rect(r.x, r.y + S(4), S(6), r.height - S(8)), NpcJournalBook.Ribbon);
            }
            else if (IsHot(id))
                NpcJournalStyle.Fill(r, NpcJournalStyle.Hover);
            float x = r.x + S(16);
            if (showCat)
            {
                NpcJournalStyle.Icon(new Rect(x, r.y + S(10), S(36), S(36)), e.Cat, NpcJournalStyle.InkSoft);
                x += S(48);
            }
            float tw = r.xMax - x - S(12), y = r.y + S(8);
            string title = NpcJournalStyle.Fit(e.Title, JFont.BodyBold, tw, 2);
            float th = NpcJournalStyle.Height(title, JFont.BodyBold, tw);
            NpcJournalStyle.Text(new Rect(x, y, tw, th + S(4)), title, JFont.BodyBold, NpcJournalStyle.Ink);
            y += th + S(4);
            float pw = ShowPill(e, showCat) ? NpcJournalStyle.Pill(x, y, e) + S(12) : 0f;
            string meta = NpcJournalStyle.Fit(Meta(e, showCat), JFont.Small, tw - pw, 1);
            if (pw > 0f || meta.Length > 0)
            {
                float mh = NpcJournalStyle.Height(meta, JFont.Small, tw - pw);
                NpcJournalStyle.Text(new Rect(x + pw, y + (pw > 0f ? S(3) : 0f), tw - pw, mh + S(4)), meta, JFont.Small, NpcJournalStyle.InkSoft);
                y += Mathf.Max(pw > 0f ? NpcJournalStyle.PillHeight : 0f, mh) + S(2);
            }
            string sub = SubLine(e, showCat);
            if (sub.Length > 0)
            {
                sub = NpcJournalStyle.Fit(sub, JFont.Small, tw, 1);
                float sh = NpcJournalStyle.Height(sub, JFont.Small, tw);
                NpcJournalStyle.Text(new Rect(x, y + S(2), tw, sh + S(4)), sub, JFont.Small, e.Attention.Length > 0 ? NpcJournalStyle.StatusColor(JStatus.Urgent) : NpcJournalStyle.InkSoft);
            }
            NpcJournalStyle.Fill(new Rect(r.x + S(8), r.yMax - 1, r.width - S(16), 1), NpcJournalStyle.Line);
        }
    }
}
