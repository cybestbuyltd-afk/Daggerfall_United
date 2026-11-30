// NPC Minds - a chapter's left page: the Contents link, the chapter title, search and status filters, and the
// chapter's entries split into pages (Previous / Next, PgUp / PgDn) instead of one long scroll. Also the entry rows
// shared with the Contents spread.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public partial class NpcJournalWindow
    {
        // Reason: kept across openings, so each chapter comes back on the page the player left it.
        static readonly Dictionary<JCat, int> listPage = new Dictionary<JCat, int>();
        static bool revealPick;                         // show the page that holds the chosen entry (picked elsewhere)
        int listPages = 1;

        void DrawChapter(Rect r)
        {
            int ci = (int)cat;
            float x = r.x, w = r.width;
            float y = BackLink(r, "\u2039  Contents", () => GoTo(JCat.Overview)) + S(10);
            NpcJournalStyle.Icon(new Rect(x, y, S(48), S(48)), cat, NpcJournalStyle.Ink);
            float tx = x + S(62), tw = w - S(62);
            string title = NpcJournalText.CatNames[ci];
            float th = NpcJournalStyle.Height(title, JFont.Title, tw);
            NpcJournalStyle.Text(new Rect(tx, y, tw, th + S(4)), title, JFont.Title, NpcJournalStyle.Ink);
            float bh = NpcJournalStyle.Height(NpcJournalText.CatBlurbs[ci], JFont.Small, tw);
            NpcJournalStyle.Text(new Rect(tx, y + th, tw, bh + S(4)), NpcJournalText.CatBlurbs[ci], JFont.Small, NpcJournalStyle.InkSoft);
            y += Mathf.Max(S(52), th + bh) + S(12);
            y = SearchBox(new Rect(x, y, w, S(44)), r) + S(10);
            y = Filters(x, y, w, r) + S(8);
            NpcJournalBook.Flourish(x, y, w);
            y += S(12);
            float pagerH = S(52);
            DrawList(new Rect(x, y, w, r.yMax - y - pagerH - S(6)));
            DrawPager(new Rect(x, r.yMax - pagerH, w, pagerH));
        }

        float Filters(float x, float y, float w, Rect view)
        {
            int ci = (int)cat;
            string[] names = NpcJournalText.Filters(cat);
            float fx = x, h = S(40);
            for (int i = 0; i < names.Length; i++)
            {
                float fw = NpcJournalStyle.Width(names[i], JFont.Small) + S(28);
                if (fx > x && fx + fw > x + w)
                {
                    fx = x;
                    y += h + S(8);
                }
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
            return y + h;
        }

        /// <summary>The entries that fit on the current page. The page breaks are measured on the real row heights.</summary>
        void DrawList(Rect r)
        {
            List<JEntry> rows = NpcJournalData.List(cat, filters[(int)cat], search);
            var starts = new List<int> { 0 };
            float used = 0f;
            for (int i = 0; i < rows.Count; i++)
            {
                float rh = RowHeight(rows[i], r.width, false);
                if (used > 0f && used + rh > r.height)
                {
                    starts.Add(i);
                    used = 0f;
                }
                used += rh;
            }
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
            for (int i = rows.Count == 0 ? 0 : starts[page]; i < end; i++)
            {
                float rh = RowHeight(rows[i], r.width, false);
                DrawRow(rows[i], new Rect(r.x, y, r.width, rh), r, null, false);
                y += rh;
            }
            NpcJournalStyle.EndClip();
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
            if (listPages <= 1)
                return;
            int page = ListPage;
            float bw = Mathf.Min(S(150), r.width * 0.3f), bh = S(46), y = r.yMax - bh;
            Rect prev = new Rect(r.x, y, bw, bh), next = new Rect(r.xMax - bw, y, bw, bh);
            NpcJournalBook.Button(prev, "\u2039  Previous", IsHot("page:prev"), page > 0);
            NpcJournalBook.Button(next, "Next  \u203A", IsHot("page:next"), page < listPages - 1);
            Add("page:prev", prev, r, null, () => TurnListPage(-1), page > 0, "This is the first page.");
            Add("page:next", next, r, null, () => TurnListPage(1), page < listPages - 1, "This is the last page.");
            NpcJournalStyle.Text(new Rect(prev.xMax, y, next.x - prev.xMax, bh), "Page " + (page + 1) + " of " + listPages, JFont.Small, NpcJournalStyle.InkSoft, TextAnchor.MiddleCenter);
        }

        void DrawEmpty(Rect r)
        {
            int f = filters[(int)cat];
            string text = search.Trim().Length > 0 ? "No entry here matches \"" + search.Trim() + "\". Clear the search or choose All."
                : NpcJournalEmpty.Text(cat, f);
            NpcJournalStyle.Icon(new Rect(r.x + (r.width - S(80)) / 2, r.y + S(20), S(80), S(80)), cat, NpcJournalStyle.InkFaint);
            float h = NpcJournalStyle.Height(text, JFont.Body, r.width - S(40));
            NpcJournalStyle.Text(new Rect(r.x + S(20), r.y + S(116), r.width - S(40), h + S(4)), text, JFont.Body, NpcJournalStyle.InkSoft, TextAnchor.UpperCenter);
        }

        string Meta(JEntry e)
        {
            int day = e.EventDay >= 0 ? e.EventDay : e.Received;
            string when = day >= 0 ? NpcJournalText.When(day) : "";
            string where = e.Location;
            return where.Length > 0 && when.Length > 0 ? where + "  \u00B7  " + when : where + when;
        }

        float RowHeight(JEntry e, float w, bool showCat)
        {
            float tw = w - S(showCat ? 74 : 34);
            float h = S(12) + NpcJournalStyle.Height(e.Title, JFont.BodyBold, tw) + S(8);
            float pw = NpcJournalStyle.Width(NpcJournalText.Label(e), JFont.Small) + S(40);
            h += Mathf.Max(NpcJournalStyle.PillHeight, NpcJournalStyle.Height(Meta(e), JFont.Small, tw - pw));
            string sub = SubLine(e, showCat);
            if (sub.Length > 0)
                h += S(6) + NpcJournalStyle.Height(sub, JFont.Small, tw);
            return h + S(14);
        }

        string SubLine(JEntry e, bool showCat)
        {
            // Reason: the row already shows the title, status pill and date - repeating them buried the useful line.
            string att = e.Attention == e.Title ? "Needs you" : e.Attention;
            string s = att.Length > 0 ? "\u2691 " + att : NpcJournalData.IsTracked(e) ? "\u2691 Tracked" : "";
            string sum = e.Summary;
            if (sum == e.Title || sum == e.StatusText || sum == NpcJournalText.Label(e) || (sum.Length > 0 && Meta(e).Contains(sum)))
                sum = "";
            if (showCat)
                return (s.Length > 0 ? s + "  \u00B7  " : "") + NpcJournalText.CatNames[(int)e.Cat];
            return s.Length > 0 ? s + (sum.Length > 0 ? "  \u00B7  " + sum : "") : sum;
        }

        void DrawRow(JEntry e, Rect r, Rect view, string area, bool showCat)
        {
            string id = "row:" + e.Id;
            JEntry pick = e;
            Add(id, r, view, area, () => Pick(pick, showCat));
            // Reason: a town journal holds hundreds of lines; rows out of sight are only registered, not drawn.
            if (r.yMax < view.y || r.y > view.yMax)
                return;
            bool on = !showCat && Picked == e.Id;
            if (on)
            {
                NpcJournalStyle.Fill(r, NpcJournalStyle.Pick);
                NpcJournalStyle.Fill(new Rect(r.x, r.y + S(6), S(6), r.height - S(12)), NpcJournalBook.Ribbon);
            }
            else if (IsHot(id))
                NpcJournalStyle.Fill(r, NpcJournalStyle.Hover);
            float x = r.x + S(18);
            if (showCat)
            {
                NpcJournalStyle.Icon(new Rect(x, r.y + S(14), S(36), S(36)), e.Cat, NpcJournalStyle.InkSoft);
                x += S(48);
            }
            float tw = r.xMax - x - S(12), y = r.y + S(12);
            float th = NpcJournalStyle.Height(e.Title, JFont.BodyBold, tw);
            NpcJournalStyle.Text(new Rect(x, y, tw, th + S(4)), e.Title, JFont.BodyBold, NpcJournalStyle.Ink);
            y += th + S(8);
            float pw = NpcJournalStyle.Pill(x, y, e) + S(12);
            string meta = Meta(e);
            float mh = NpcJournalStyle.Height(meta, JFont.Small, tw - pw);
            NpcJournalStyle.Text(new Rect(x + pw, y + S(3), tw - pw, mh + S(4)), meta, JFont.Small, NpcJournalStyle.InkSoft);
            y += Mathf.Max(NpcJournalStyle.PillHeight, mh) + S(6);
            string sub = SubLine(e, showCat);
            if (sub.Length > 0)
            {
                float sh = NpcJournalStyle.Height(sub, JFont.Small, tw);
                NpcJournalStyle.Text(new Rect(x, y, tw, sh + S(4)), sub, JFont.Small, e.Attention.Length > 0 ? NpcJournalStyle.StatusColor(JStatus.Urgent) : NpcJournalStyle.InkSoft);
            }
            NpcJournalStyle.Fill(new Rect(r.x + S(8), r.yMax - 1, r.width - S(16), 1), NpcJournalStyle.Line);
        }
    }
}
