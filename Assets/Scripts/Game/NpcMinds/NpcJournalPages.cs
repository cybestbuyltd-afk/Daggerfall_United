// NPC Minds - the journal's spreads: the open book with its ribbon bookmarks and brass close seal, the Contents
// spread (left: title, search and the chapter tiles; right: what needs attention or the search results) and the
// chapter spread (left: the chapter's entries, NpcJournalChapter; right: the chosen entry, NpcJournalDetail).
// On narrow screens the book shows one page at a time.
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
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
    public partial class NpcJournalWindow
    {
        static readonly string[] TabNames = { "Contents", "Quests", "Plans", "Leads", "People", "City", "Events", "Days", "History", "Townsfolk" };

        Rect bookRect;
        bool single;

        void DrawBook()
        {
            Rect screen = ParentPanel.Rectangle;
            NpcJournalStyle.Begin(screen);
            areas.Clear();
            detailRect = new Rect();
            listRect = new Rect();
            float tabOut = S(150);
            float availW = screen.width * 0.97f - tabOut, availH = screen.height * 0.95f;
            float bw = Mathf.Min(availW, availH * NpcJournalBook.Aspect);
            // Reason: below this a two-page spread leaves each page too narrow for large, readable text.
            single = bw < S(1150);
            if (single)
                bw = Mathf.Min(availW, availH * NpcJournalBook.PageAspect);
            float bh = bw / (single ? NpcJournalBook.PageAspect : NpcJournalBook.Aspect);
            Rect b = new Rect(Mathf.Round(screen.x + (screen.width - bw - tabOut * 0.8f) / 2), Mathf.Round(screen.y + (screen.height - bh) / 2), Mathf.Round(bw), Mathf.Round(bh));
            bookRect = b;
            float pulse = Animate ? 0.78f + 0.22f * Mathf.Sin(Time.realtimeSinceStartup * 1.7f) : 0.85f;
            NpcJournalBook.CoverGlow(b, pulse);
            DrawTabs(b, tabOut, pulse);
            NpcJournalBook.Draw(b, single);
            Rect left = NpcJournalBook.TextArea(b, single, false), right = NpcJournalBook.TextArea(b, single, true);
            JEntry chosen = NpcJournalData.Find(Picked);
            if (chosen != null && chosen.Cat != cat)
                chosen = null;
            if (single)
            {
                if (cat == JCat.Overview)
                {
                    if (detailPage) DrawAttention(left, true);
                    else DrawContents(left);
                }
                else if (detailPage && chosen != null) DrawDetail(left, chosen, true);
                else DrawChapter(left);
            }
            else if (cat == JCat.Overview)
            {
                DrawContents(left);
                DrawAttention(right, false);
            }
            else
            {
                DrawChapter(left);
                if (chosen != null) DrawDetail(right, chosen, false);
                else DrawChooseHint(right);
            }
            float ft = FlipT;
            if (ft < 1f && !single)
                NpcJournalBook.Flip(b, ft, flipForward);
            Rect close = new Rect(b.xMax - S(62), b.y + S(10), S(50), S(50));
            NpcJournalBook.Close(close, IsHot("close"));
            Add("close", close, screen, null, CloseWindow);
            if (sourceTitle != null)
                DrawSource(b);
        }

        /// <summary>Ribbon bookmarks on the right edge: Contents and the eight chapters. They tuck under the cover.</summary>
        void DrawTabs(Rect b, float tabOut, float pulse)
        {
            Rect screen = ParentPanel.Rectangle;
            float top = b.y + b.height * 0.11f, span = b.height * 0.8f, gap = S(6);
            float h = Mathf.Min(S(86), span / TabNames.Length - gap);
            for (int i = 0; i < TabNames.Length; i++)
            {
                JCat c = (JCat)i;
                string id = "tab:" + i;
                bool on = cat == c, hot = IsHot(id);
                float out1 = tabOut - S(20) + (on ? S(14) : hot ? S(6) : 0f);
                Rect r = new Rect(b.xMax - S(44), top + i * (h + gap), S(44) + out1, h);
                if (on)
                    NpcJournalBook.Aura(new Rect(r.x, r.y - h * 0.5f, r.width + S(30), h * 2f), NpcJournalBook.Glow, pulse);
                NpcJournalBook.RibbonTab(r, on, hot);
                float x = b.xMax + S(4), w = r.xMax - x - S(22);
                Color ink = on ? NpcJournalStyle.Gold : NpcJournalStyle.Ink;
                NpcJournalStyle.Icon(new Rect(x, r.center.y - S(15), S(30), S(30)), c, ink);
                string count = c == JCat.Overview ? "" : NpcJournalData.Count(c).ToString();
                float lx = x + S(36), lw = Mathf.Max(S(20), w - S(36));
                float lh = NpcJournalStyle.Size(JFont.Small) + S(6);
                float ty = count.Length > 0 ? r.center.y - lh : r.center.y - lh / 2;
                // Reason: one size for every label - a larger bold label for the open chapter was cut off ("Content").
                NpcJournalStyle.Text(new Rect(lx, ty, lw + S(20), lh), TabNames[i], JFont.Small, ink);
                if (count.Length > 0)
                    NpcJournalStyle.Text(new Rect(lx, ty + lh, lw, lh), count, JFont.Small, on ? NpcJournalStyle.NavText : NpcJournalStyle.InkSoft);
                Add(id, new Rect(b.xMax, r.y, r.xMax - b.xMax, r.height), screen, null, () => GoTo(c));
            }
        }

        /// <summary>The left page of the Contents spread: title, date, search and one tile per chapter.</summary>
        void DrawContents(Rect r)
        {
            areas["contents"] = r;
            float top = r.y - ScrollOf("contents"), y = top, w = r.width - S(14), x = r.x;
            NpcJournalStyle.Clip(r);
            NpcJournalStyle.Icon(new Rect(x, y, S(56), S(56)), JCat.Overview, NpcJournalStyle.Ink);
            float tx = x + S(70), tw = w - S(70) - S(50);
            float th = NpcJournalStyle.Height("Adventurer's Journal", JFont.Title, tw);
            NpcJournalStyle.Text(new Rect(tx, y, tw, th + S(4)), "Adventurer's Journal", JFont.Title, NpcJournalStyle.Ink);
            int today = NpcProfileStore.CurrentDay();
            string date = "Day " + NpcDays.Today + " of your journey  \u00B7  " + NpcTownJournal.Date(today, true);
            // Reason: the date line may use the whole page width - it broke before its last word.
            float dw = w - S(70);
            float dh = NpcJournalStyle.Height(date, JFont.Small, dw);
            NpcJournalStyle.Text(new Rect(tx, y + th + S(5), dw, dh + S(4)), date, JFont.Small, NpcJournalStyle.InkSoft);
            y += Mathf.Max(S(60), th + dh + S(9)) + S(14);
            NpcJournalBook.Flourish(x, y, w);
            y += S(18);
            y = SearchBox(new Rect(x, y, w, S(44)), r) + S(16);
            NpcJournalStyle.Text(new Rect(x, y, w, S(36)), "Contents", JFont.Heading, NpcJournalStyle.Ink);
            y += NpcJournalStyle.Size(JFont.Heading) + S(12);
            float gap = S(10), tileW = (w - gap) / 2, tileH = S(86);
            int chapters = NpcJournalText.CatNames.Length - 1;
            for (int i = 1; i <= chapters; i++)
            {
                int col = (i - 1) % 2, row = (i - 1) / 2;
                DrawTile((JCat)i, new Rect(x + col * (tileW + gap), y + row * (tileH + gap), tileW, tileH), r, false);
            }
            y += (chapters + 1) / 2 * (tileH + gap) + S(4);
            // Reason: "what happened today" is the most asked question - one click from the first page.
            JEntry day = NpcJournalData.Find(NpcJournalData.IdOf("day", today.ToString()));
            if (day != null)
            {
                Rect btn = new Rect(x, y, w, S(46));
                NpcJournalBook.Button(btn, NpcJournalStyle.Fit("Today's page  \u203A  " + day.Summary, JFont.BodyBold, w - S(30), 1), IsHot("today"), true);
                Add("today", btn, r, "contents", () => Pick(day, true));
                y += S(56);
            }
            if (single)
            {
                int n = NpcJournalData.Attention().Count;
                string label = search.Trim().Length > 0 ? "Search results  \u203A" : "Needs your attention (" + n + ")  \u203A";
                Rect btn = new Rect(x, y, w, S(48));
                NpcJournalBook.Button(btn, label, IsHot("attention"), true);
                Add("attention", btn, r, "contents", () => { detailPage = true; StartFlip(true); });
                y += S(60);
            }
            y = DrawLinks(x, y, w, r) + S(10);
            NpcJournalStyle.EndClip();
            contentHeight["contents"] = y - top;
            NpcJournalStyle.Bar(r, ScrollOf("contents"), contentHeight["contents"]);
        }

        void DrawTile(JCat c, Rect r, Rect view, bool banner)
        {
            string id = "tile:" + (int)c;
            NpcJournalStyle.Fill(r, new Color(0.55f, 0.4f, 0.22f, IsHot(id) ? 0.2f : 0.09f));
            NpcJournalStyle.Outline(r, NpcJournalStyle.Line, Mathf.Max(1f, S(1)));
            NpcJournalStyle.Outline(new Rect(r.x + S(4), r.y + S(4), r.width - S(8), r.height - S(8)), new Color(0.45f, 0.33f, 0.18f, 0.2f), Mathf.Max(1f, S(1)));
            float icon = Mathf.Min(S(54), r.height - S(24));
            NpcJournalStyle.Icon(new Rect(r.x + S(14), r.center.y - icon / 2, icon, icon), c, NpcJournalStyle.Ink);
            float tx = r.x + S(24) + icon, tw = r.xMax - tx - S(10);
            string name = NpcJournalText.CatNames[(int)c];
            int n = NpcJournalData.Count(c);
            // Reason: R9 - Events Open means recent days, not "active work"; label matches the filter.
            string count = n + (c == JCat.History ? (n == 1 ? " entry" : " entries") : c == JCat.Days ? (n == 1 ? " day" : " days") : c == JCat.Events ? " recent" :
                                c == JCat.People ? " known" : c == JCat.City ? " open" : " active");
            float nh = NpcJournalStyle.Height(name, JFont.BodyBold, tw) + S(4), ch = NpcJournalStyle.Size(JFont.Small) + S(6);
            string blurb = banner ? NpcJournalText.CatBlurbs[(int)c] : "";
            float bh = blurb.Length > 0 ? NpcJournalStyle.Height(blurb, JFont.Small, tw) : 0f;
            float y = r.center.y - (nh + ch + bh) / 2;
            NpcJournalStyle.Text(new Rect(tx, y, tw, nh + S(4)), name, JFont.BodyBold, NpcJournalStyle.Ink);
            NpcJournalStyle.Text(new Rect(tx, y + nh, tw, ch), count, JFont.Small, n > 0 ? NpcJournalStyle.InkSoft : NpcJournalStyle.InkFaint);
            if (bh > 0f)
                NpcJournalStyle.Text(new Rect(tx, y + nh + ch, tw, bh + S(4)), blurb, JFont.Small, NpcJournalStyle.InkSoft);
            JCat pick = c;
            Add(id, r, view, "contents", () => GoTo(pick));
        }

        float DrawLinks(float x, float y, float w, Rect view)
        {
            string[] links = { "Help", "Story book", "Notebook" };
            float gap = S(10), bw = (w - gap * 2) / 3, bh = S(46);
            for (int i = 0; i < links.Length; i++)
            {
                Rect btn = new Rect(x + i * (bw + gap), y, bw, bh);
                string id = "link:" + i;
                NpcJournalBook.Button(btn, links[i], IsHot(id), true);
                int which = i;
                Add(id, btn, view, "contents", () => OpenLink(which));
            }
            return y + bh;
        }

        void OpenLink(int i)
        {
            if (i == 0)
                uiManager.PushWindow(new NpcHelpWindow(uiManager, this));
            else if (i == 1)
                uiManager.PushWindow(new NpcStoryBookWindow(uiManager, this));
            else
            {
                var notes = new DaggerfallQuestJournalWindow(uiManager);
                notes.DisplayMode = JournalDisplay.Notebook;
                uiManager.PushWindow(notes);
            }
        }

        /// <summary>A search field; typing filters every chapter. Returns the y under it.</summary>
        float SearchBox(Rect box, Rect view)
        {
            NpcJournalStyle.Fill(box, new Color(1f, 0.97f, 0.88f, 0.55f));
            NpcJournalStyle.Outline(box, editing ? NpcJournalStyle.Gold : NpcJournalStyle.Line, Mathf.Max(1f, S(editing ? 3 : 1)));
            bool caret = editing && (int)(Time.realtimeSinceStartup * 2) % 2 == 0;
            bool empty = search.Length == 0 && !editing;
            string shown = empty ? "\u2315  Search titles, people, places..." : search + (caret ? "|" : "");
            NpcJournalStyle.Text(new Rect(box.x + S(14), box.y, box.width - S(54), box.height), shown, JFont.Body, empty ? NpcJournalStyle.InkFaint : NpcJournalStyle.Ink, TextAnchor.MiddleLeft);
            Add("search", box, view, null, () => editing = true);
            if (search.Length > 0)
            {
                Rect clear = new Rect(box.xMax - S(44), box.y, S(44), box.height);
                NpcJournalStyle.Text(clear, "\u2715", JFont.Body, IsHot("clear") ? NpcJournalStyle.Ink : NpcJournalStyle.InkSoft, TextAnchor.MiddleCenter);
                Add("clear", clear, view, null, () => { SetSearch(""); editing = false; });
            }
            return box.yMax;
        }

        /// <summary>The right page of the Contents spread: urgent and tracked entries, or the search results.</summary>
        void DrawAttention(Rect r, bool back)
        {
            float y = r.y, w = r.width;
            if (back)
                y = BackLink(r, "\u2039  Contents", () => { detailPage = false; StartFlip(false); }) + S(12);
            bool searching = search.Trim().Length > 0;
            string head = searching ? "Search results" : "Needs your attention";
            float hh = NpcJournalStyle.Height(head, JFont.Title, w);
            NpcJournalStyle.Text(new Rect(r.x, y, w, hh + S(4)), head, JFont.Title, NpcJournalStyle.Ink);
            y += hh + S(4);
            string sub = searching ? "Entries in every chapter that match \"" + search.Trim() + "\"."
                                   : "Urgent requests, close deadlines and the tasks you track.";
            float sh = NpcJournalStyle.Height(sub, JFont.Small, w);
            NpcJournalStyle.Text(new Rect(r.x, y, w, sh + S(4)), sub, JFont.Small, NpcJournalStyle.InkSoft);
            y += sh + S(14);
            NpcJournalBook.Flourish(r.x, y, w);
            y += S(16);
            string hint = NpcJournalVR.Present
                ? "Trigger chooses \u00B7 B or grip goes back \u00B7 stick up / down turns pages \u00B7 stick left / right changes chapter"
                : "Esc or " + NpcMindsConfig.Settings.JournalKey + " closes \u00B7 arrows, Tab and Enter move \u00B7 PgUp / PgDn or the wheel turn pages \u00B7 right click goes back";
            float hintH = NpcJournalStyle.Height(hint, JFont.Small, w);
            Rect list = new Rect(r.x, y, w, r.yMax - y - hintH - S(14));
            NpcJournalStyle.Text(new Rect(r.x, r.yMax - hintH, w, hintH + S(4)), hint, JFont.Small, NpcJournalStyle.InkFaint);
            areas["overview"] = list;
            float top = list.y - ScrollOf("overview");
            y = top;
            float rw = w - S(14);
            NpcJournalStyle.Clip(list);
            List<JEntry> rows = searching ? Found() : NpcJournalData.Attention();
            if (searching && rows.Count > 0)
            {
                // Reason: a common word matches thousands of events; the newest are shown and the count says so.
                string n = foundAll > rows.Count ? "The newest " + rows.Count + " of " + foundAll + " matches - add a word to narrow it down."
                                                 : foundAll + (foundAll == 1 ? " match." : " matches, newest first.");
                float fh = NpcJournalStyle.Height(n, JFont.Small, rw);
                NpcJournalStyle.Text(new Rect(r.x, y, rw, fh + S(4)), n, JFont.Small, NpcJournalStyle.InkSoft);
                y += fh + S(8);
            }
            if (rows.Count == 0)
            {
                string none = searching ? "Nothing matches. Try fewer words." :
                    "Nothing needs you right now. Close deadlines, urgent requests and entries you track show up here.";
                float nh = NpcJournalStyle.Height(none, JFont.Body, rw);
                NpcJournalStyle.Text(new Rect(r.x, y, rw, nh + S(4)), none, JFont.Body, NpcJournalStyle.InkSoft);
                y += nh + S(10);
            }
            foreach (JEntry e in rows)
            {
                float rh = RowHeight(e, rw, true);
                DrawRow(e, new Rect(r.x, y, rw, rh), list, "overview", true);
                y += rh;
            }
            NpcJournalStyle.EndClip();
            contentHeight["overview"] = y - top + S(10);
            NpcJournalStyle.Bar(list, ScrollOf("overview"), contentHeight["overview"]);
        }

        const int FoundShown = 150;
        string foundKey = "";
        List<JEntry> found = new List<JEntry>();
        int foundAll;

        /// <summary>The search results over every chapter, looked up once for each change of the words or the data.</summary>
        List<JEntry> Found()
        {
            string key = search.Trim() + "|" + NpcJournalData.Stamp;
            if (key == foundKey)
                return found;
            foundKey = key;
            found = NpcJournalData.List(JCat.Overview, 0, search);
            foundAll = found.Count;
            if (found.Count > FoundShown)
                found = found.GetRange(0, FoundShown);
            return found;
        }

        void DrawChooseHint(Rect r)
        {
            float top = r.y;
            if (trail.Count > 0)
                top = BackLink(r, "\u2039  Back to " + NpcJournalStyle.Fit(trail[trail.Count - 1].Title, JFont.BodyBold, r.width * 0.6f, 1), () => Back(false), "back:trail") + S(6);
            NpcJournalBook.PlaqueAt(r.x, top, "\u203A  " + NpcJournalText.CatNames[(int)cat]);
            float y = top + S(70);
            NpcJournalStyle.Icon(new Rect(r.center.x - S(48), y, S(96), S(96)), cat, NpcJournalStyle.InkFaint);
            string hint = NpcJournalData.Count(cat) > 0 ? "Choose an entry on the left page to read it here. Long entries run over several pages; lines marked \u203A open the person, town, day or event they name."
                                                        : NpcJournalText.CatBlurbs[(int)cat];
            float h = NpcJournalStyle.Height(hint, JFont.Body, r.width - S(40));
            NpcJournalStyle.Text(new Rect(r.x + S(20), y + S(120), r.width - S(40), h + S(4)), hint, JFont.Body, NpcJournalStyle.InkSoft, TextAnchor.UpperCenter);
        }

        /// <summary>A small "back" text link at the top of a page. Returns the y under it.</summary>
        float BackLink(Rect r, string label, System.Action act, string id = "back")
        {
            Rect b = new Rect(r.x, r.y, Mathf.Min(r.width, NpcJournalStyle.Width(label, JFont.BodyBold) + S(28)), S(44));
            if (IsHot(id))
                NpcJournalStyle.Fill(b, NpcJournalStyle.Hover);
            NpcJournalStyle.Text(b, label, JFont.BodyBold, NpcJournalStyle.InkSoft, TextAnchor.MiddleLeft);
            NpcJournalStyle.Fill(new Rect(b.x, b.yMax - S(6), b.width - S(28), Mathf.Max(1f, S(1))), NpcJournalStyle.GoldDim);
            Add(id, b, r, null, act);
            return b.yMax;
        }
    }
}
