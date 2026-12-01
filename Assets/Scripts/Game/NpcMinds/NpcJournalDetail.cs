// NPC Minds - the journal's entry (the right page of a chapter): chapter plaque, then the entry laid out as real
// pages (NpcJournalBlocks) with a page turner, and the action buttons at the foot (NpcJournalFooter). Lines that
// name a person, a town, a day or another event open that entry; "Back to ..." returns along the way taken.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public partial class NpcJournalWindow
    {
        class Crumb
        {
            public JCat Cat;
            public string Id = "", Title = "";
        }

        public const string EventsLink = "events:";       // "events:Town|day" - a link to the Events list of a town on a day

        // Reason: following a link leaves the entry being read; the way back must not depend on finding it again.
        static readonly List<Crumb> trail = new List<Crumb>();
        static readonly Dictionary<string, int> entryPage = new Dictionary<string, int>();   // the page each entry was left on
        Rect detailRect;                                  // where the open entry is drawn (no size = none)

        /// <summary>Gathers the journal again after something changed, keeping the place and selection.</summary>
        public void Reload()
        {
            NpcJournalData.Refresh();
        }

        public void ShowSource(JEntry e)
        {
            sourceTitle = "Source - " + e.Title;
            sourceText = NpcJournalActions.Source(e);
            scroll["source"] = 0f;
        }

        static string FactsHeading(JCat c)
        {
            switch (c)
            {
                case JCat.Quests: return "Quest";
                case JCat.Plans: return "Plan";
                case JCat.Leads: return "Lead";
                case JCat.People: return "Who they are";
                case JCat.City: return "Council and works";
                case JCat.Events: return "The record";
                case JCat.Days: return "The day in numbers";
                default: return "Outcome";
            }
        }

        static string SealMark(JStatus s)
        {
            switch (s)
            {
                case JStatus.Reported: return "?";
                case JStatus.Disputed: return "\u26A0";
                case JStatus.Confirmed: case JStatus.Done: return "\u2714";
                case JStatus.Failed: return "\u2718";
                case JStatus.Urgent: return "!";
                default: return "\u2756";
            }
        }

        int DetailPageOf(string id)
        {
            int p;
            return entryPage.TryGetValue(id, out p) ? p : 0;
        }

        /// <summary>Opens the entry a line points at, remembering the one being read.</summary>
        void Follow(string id)
        {
            JEntry to = NpcJournalData.Find(id);
            bool list = id.StartsWith(EventsLink, StringComparison.Ordinal);
            if (to == null && !list)
                return;
            JEntry from = NpcJournalData.Find(Picked);
            if (from != null && (to == null || from.Id != to.Id))
            {
                trail.Add(new Crumb { Cat = cat, Id = from.Id, Title = from.Title });
                if (trail.Count > 40)
                    trail.RemoveAt(0);
            }
            if (list)
            {
                // "events:Town|day" - the Events chapter narrowed to one town on one day
                string[] f = id.Substring(EventsLink.Length).Split('|');
                int day;
                cat = JCat.Events;
                filters[(int)cat] = 2;
                townFilter = f[0];
                topicFilter = -1;
                dayFilter = f.Length > 1 && int.TryParse(f[1], out day) ? day : -1;
                search = "";
                listPage[cat] = 0;
                picked.Remove(cat);
                detailPage = false;
                sourceTitle = null;
                StartFlip(true);
                return;
            }
            Show(to, true, true);
            // Reason: the list beside the entry must hold it - a filter that hides it is set back to all.
            int ci = (int)cat;
            if (!NpcJournalData.List(cat, filters[ci], search, Town, Topic, DayOnly).Contains(to))
            {
                filters[ci] = cat == JCat.Days || cat == JCat.History ? 0 : 2;
                if (!NpcJournalData.List(cat, filters[ci], search, Town, Topic, DayOnly).Contains(to))
                {
                    townFilter = "";
                    topicFilter = -1;
                    dayFilter = -1;
                    search = "";
                }
            }
        }

        /// <summary>A line's link leads somewhere: to another entry, or to a narrowed list of events.</summary>
        bool LinkOk(string link, JEntry e)
        {
            if (string.IsNullOrEmpty(link))
                return false;
            return link.StartsWith(EventsLink, StringComparison.Ordinal) || (link != e.Id && NpcJournalData.Find(link) != null);
        }

        /// <summary>Back along the links followed. False when there is no way back (the entry was picked from a list).</summary>
        bool BackAlongTrail()
        {
            while (trail.Count > 0)
            {
                Crumb c = trail[trail.Count - 1];
                trail.RemoveAt(trail.Count - 1);
                JEntry e = NpcJournalData.Find(c.Id);
                if (e == null)
                    continue;
                cat = c.Cat;
                picked[cat] = e.Id;
                detailPage = true;
                revealPick = true;
                StartFlip(false);
                return true;
            }
            return false;
        }

        /// <summary>Turns the open entry's page. False at its first or last page.</summary>
        bool TurnDetailPage(int dir)
        {
            JEntry e = NpcJournalData.Find(Picked);
            if (e == null || !pages.Key.StartsWith(e.Id + "|", StringComparison.Ordinal))
                return false;
            int now = Mathf.Clamp(DetailPageOf(e.Id), 0, pages.Pages - 1);
            int p = Mathf.Clamp(now + dir, 0, pages.Pages - 1);
            if (p == now)
                return false;
            entryPage[e.Id] = p;
            StartFlip(dir > 0);
            return true;
        }

        void DrawDetail(Rect r, JEntry e, bool back)
        {
            detailRect = r;
            float top = r.y;
            if (trail.Count > 0)
                top = BackLink(r, "\u2039  Back to " + NpcJournalStyle.Fit(trail[trail.Count - 1].Title, JFont.BodyBold, r.width * 0.6f, 1), () => Back(false), "back:trail") + S(6);
            else if (back)
                top = BackLink(r, "\u2039  Back to the list", () => { detailPage = false; StartFlip(false); }, "back:list") + S(6);
            List<JAction> acts = NpcJournalActions.For(e, this);
            float foot = FooterHeight(acts, r.width), pagerH = S(44);
            float plaqueH = NpcJournalStyle.Size(JFont.Small) + S(14);
            Rect area = new Rect(r.x, top + plaqueH + S(10), r.width, r.yMax - foot - pagerH - (top + plaqueH + S(10)) - S(2));
            PageSet set = EnsurePages(e, area.width - S(6), area.height);
            int page = Mathf.Clamp(DetailPageOf(e.Id), 0, set.Pages - 1);
            entryPage[e.Id] = page;
            testPages = set.Pages;
            // Reason: from the second page on the title is no longer in sight - the plaque carries it.
            string plaque = "\u203A  " + NpcJournalText.CatNames[(int)e.Cat] +
                (page > 0 ? "  \u203A  " + NpcJournalStyle.Fit(e.Title, JFont.Small, r.width * 0.55f, 1) : "");
            NpcJournalBook.PlaqueAt(r.x, top, plaque);
            if (NpcJournalData.IsTracked(e))
                TagAt(r.x + NpcJournalStyle.Width(plaque, JFont.Small) + S(42), top + (plaqueH - NpcJournalStyle.PillHeight) / 2, "\u2691 Tracked");
            NpcJournalStyle.Clip(area);
            DrawPage(set, page, e, area);
            NpcJournalStyle.EndClip();
            DetailPager(new Rect(r.x, area.yMax + S(2), r.width, pagerH - S(4)), set, page, e, r);
            DrawFooter(new Rect(r.x, r.yMax - foot, r.width, foot), acts, r);
        }

        /// <summary>"Page 2 of 5" with the part of the entry it shows, and arrows to turn.</summary>
        void DetailPager(Rect r, PageSet set, int page, JEntry e, Rect view)
        {
            if (set.Pages <= 1)
                return;
            float bw = S(52);
            Rect prev = new Rect(r.x, r.y, bw, r.height), next = new Rect(r.xMax - bw, r.y, bw, r.height);
            NpcJournalBook.Button(prev, "\u2039", IsHot("dp:prev"), page > 0);
            NpcJournalBook.Button(next, "\u203A", IsHot("dp:next"), page < set.Pages - 1);
            Add("dp:prev", prev, view, null, () => TurnDetailPage(-1), page > 0, "This is the first page.");
            Add("dp:next", next, view, null, () => TurnDetailPage(1), page < set.Pages - 1, "This is the last page.");
            string part = "";
            foreach (KeyValuePair<string, int> s in set.Sections)
                if (s.Value <= page)
                    part = s.Key;
            string label = "Page " + (page + 1) + " of " + set.Pages + (part.Length > 0 ? "  \u00B7  " + part : "");
            float lw = next.x - prev.xMax - S(16);
            NpcJournalStyle.Text(new Rect(prev.xMax + S(8), r.y, lw, r.height), NpcJournalStyle.Fit(label, JFont.Small, lw, 1), JFont.Small, NpcJournalStyle.InkSoft, TextAnchor.MiddleCenter);
        }

        float TagAt(float x, float y, string text)
        {
            float w = NpcJournalStyle.Width(text, JFont.Small) + S(14);
            NpcJournalStyle.Outline(new Rect(x, y, w, NpcJournalStyle.PillHeight), NpcJournalStyle.GoldDim, Mathf.Max(1f, S(1)));
            NpcJournalStyle.Text(new Rect(x, y + S(3), w, NpcJournalStyle.PillHeight), text, JFont.Small, NpcJournalStyle.Ink, TextAnchor.UpperCenter);
            return w;
        }

        float Para(float x, float y, float w, string text, JFont f, Color c)
        {
            float h = NpcJournalStyle.Height(text, f, w);
            NpcJournalStyle.Text(new Rect(x, y, w, h + S(4)), text, f, c);
            return y + h;
        }
    }
}
