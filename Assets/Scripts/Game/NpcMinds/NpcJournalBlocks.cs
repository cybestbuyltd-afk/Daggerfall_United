// NPC Minds - an entry laid out as pages. The entry is turned into blocks (title, status, seal, paragraphs,
// label / value rows, headings, objectives, updates and the lines of its sections), each block is measured, and the
// blocks are dealt onto pages of the height the book has - a heading never ends a page, a long text is split
// between sentences. Nothing is cut off and nothing scrolls: a long entry simply has more pages.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NpcMinds
{
    public partial class NpcJournalWindow
    {
        enum BK { Title, Pill, Seal, Para, Row, Heading, Step, Update, Gap, Line, Jump }

        class Block
        {
            public BK Kind;
            public string A = "", B = "", Link = "";
            public JFont Font = JFont.Body;
            public Color Color = NpcJournalStyle.Ink;
            public JStep Step;
            public bool Mark;                             // an update: the latest one
            public float H, Y, LabelW;
            public int Page;
        }

        class PageSet
        {
            public string Key = "";
            public List<Block> Blocks = new List<Block>();
            public int Pages = 1;
            public List<KeyValuePair<string, int>> Sections = new List<KeyValuePair<string, int>>();   // heading, its page
        }

        static readonly Color LinkInk = new Color(0.4f, 0.1f, 0.07f);
        const string LinkMark = "\u00A0\u00A0\u203A";       // no-break spaces: the mark never stands alone on a new line
        PageSet pages = new PageSet();

        /// <summary>The entry's pages for this page size; laid out once and kept until the entry or the size changes.</summary>
        PageSet EnsurePages(JEntry e, float w, float h)
        {
            string key = e.Id + "|" + (int)w + "|" + (int)h + "|" + NpcJournalData.Stamp;
            if (pages.Key == key)
                return pages;
            if (e.More != null)
            {
                Action<JEntry> more = e.More;
                e.More = null;
                try { more(e); }
                catch (Exception ex) { Debug.LogWarning("NPC Minds journal (entry " + e.Id + "): " + ex.Message); }
            }
            var set = new PageSet { Key = key };
            Compose(e, set.Blocks, w, h);
            Measure(set.Blocks, e, w);
            Paginate(set, h);
            if (set.Pages > 1 && set.Sections.Count > 1)
            {
                // Reason: an entry of many pages opens with the list of its parts, each one click away.
                int at = set.Blocks.FindIndex(b => b.Kind != BK.Title && b.Kind != BK.Pill && b.Kind != BK.Seal);
                var jump = new Block { Kind = BK.Jump };
                set.Blocks.Insert(at < 0 ? set.Blocks.Count : at, jump);
                jump.H = JumpHeight(set, w);
                Paginate(set, h);
            }
            pages = set;
            return set;
        }

        void Compose(JEntry e, List<Block> b, float w, float h)
        {
            // Reason: an event's title is its whole sentence - in the large title face it filled a third of the page.
            b.Add(new Block { Kind = BK.Title, A = e.Title, Font = e.Title.Length > 56 ? JFont.Heading : JFont.Title });
            b.Add(new Block { Kind = BK.Pill });
            if (e.Confirm.Length > 0)
                b.Add(new Block { Kind = BK.Seal, A = e.Confirm, Color = e.Status == JStatus.Reported ? NpcJournalStyle.StatusColor(JStatus.Reported) : NpcJournalStyle.InkSoft });
            if (e.Attention.Length > 0)
                b.Add(new Block { Kind = BK.Para, A = "\u2691 " + e.Attention, Font = JFont.BodyBold, Color = NpcJournalStyle.StatusColor(JStatus.Urgent) });
            // Reason: an event's description is its title - said once.
            if (e.Description != e.Title)
                foreach (string para in Paragraphs(e.Description, JFont.Body, w, h))
                    b.Add(new Block { Kind = BK.Para, A = para });
            b.Add(new Block { Kind = BK.Gap, H = S(6) });
            if (e.Source.Length > 0)
                b.Add(new Block { Kind = BK.Row, A = "Source", B = e.Source });
            if (e.Location.Length > 0)
                b.Add(new Block { Kind = BK.Row, A = "Where", B = e.Location, Link = e.Cat == JCat.City && e.Id.StartsWith("town:") ? "" : NpcJournalData.IdOf("town", e.MapRegion + "|" + e.MapPlace) });
            People(e, b);
            if (e.Received >= 0)
                b.Add(new Block { Kind = BK.Row, A = "Received", B = NpcJournalText.When(e.Received), Link = NpcJournalData.IdOf("day", e.Received.ToString()) });
            if (e.EventDay >= 0 && e.EventDay != e.Received && e.Cat != JCat.Days)
            {
                string hour = NpcJournalText.Hour(e.Minute);
                b.Add(new Block { Kind = BK.Row, A = e.Cat == JCat.People ? "Last met" : "Happened", B = NpcJournalText.When(e.EventDay) + (hour.Length > 0 ? ", at " + hour : ""),
                                  Link = NpcJournalData.IdOf("day", e.EventDay.ToString()) });
            }
            if (e.Facts.Count > 0)
            {
                b.Add(new Block { Kind = BK.Heading, A = FactsHeading(e.Cat) });
                foreach (KeyValuePair<string, string> f in e.Facts)
                    b.Add(new Block { Kind = BK.Row, A = f.Key, B = f.Value });
            }
            if (e.Objectives.Count > 0 || e.ObjectivesNote.Length > 0)
            {
                b.Add(new Block { Kind = BK.Heading, A = "Objectives" });
                if (e.Objectives.Count == 0)
                    b.Add(new Block { Kind = BK.Para, A = e.ObjectivesNote, Color = NpcJournalStyle.InkSoft });
                else
                {
                    int done = e.Objectives.FindAll(o => o.State == JStep.Done).Count;
                    b.Add(new Block { Kind = BK.Para, A = done + " of " + e.Objectives.Count + " done. The game ticks them when they really happen - they cannot be ticked by hand.", Font = JFont.Small, Color = NpcJournalStyle.InkSoft });
                    foreach (JObjective o in e.Objectives)
                        b.Add(new Block { Kind = BK.Step, A = o.Text + (o.State == JStep.Now ? "  (next)" : ""), Step = o.State });
                }
            }
            Updates(e, b);
            foreach (JSection s in e.Sections)
            {
                if (s.Lines.Count == 0 && s.Note.Length == 0)
                    continue;
                b.Add(new Block { Kind = BK.Heading, A = s.Title });
                if (s.Note.Length > 0)
                    b.Add(new Block { Kind = BK.Para, A = s.Note, Font = JFont.Small, Color = NpcJournalStyle.InkSoft });
                float lw = 0f;
                foreach (JLine l in s.Lines)
                    if (l.Label.Length > 0)
                        lw = Mathf.Max(lw, NpcJournalStyle.Width(l.Label, JFont.Small) + S(16));
                lw = Mathf.Min(lw, Mathf.Min(S(200), w * 0.38f));
                foreach (JLine l in s.Lines)
                {
                    List<string> parts = Paragraphs(l.Text, JFont.Body, w - lw, h);
                    for (int i = 0; i < parts.Count; i++)
                        b.Add(new Block { Kind = BK.Line, A = i == 0 ? l.Label : "", B = parts[i], Link = l.Link, LabelW = lw });
                }
            }
        }

        /// <summary>Who the entry names: people the journal has a page for get a line each, which opens that page.</summary>
        void People(JEntry e, List<Block> b)
        {
            var plain = new List<string>();
            bool first = true;
            foreach (string name in e.People)
            {
                string id = e.Cat == JCat.People ? "" : NpcJournalData.IdOf("person", name);
                if (id.Length == 0)
                {
                    plain.Add(name);
                    continue;
                }
                b.Add(new Block { Kind = BK.Row, A = first ? "People" : "", B = name, Link = id });
                first = false;
            }
            if (plain.Count > 0 && e.Cat != JCat.People)
                b.Add(new Block { Kind = BK.Row, A = first ? "People" : "", B = string.Join(", ", plain.ToArray()) });
        }

        /// <summary>Updates oldest first (undated ones last); the newest dated one is marked "latest".</summary>
        void Updates(JEntry e, List<Block> b)
        {
            bool work = e.Cat == JCat.Quests || e.Cat == JCat.Plans || e.Cat == JCat.Leads;
            if (e.Updates.Count == 0 && !work)
                return;
            b.Add(new Block { Kind = BK.Heading, A = "Updates" });
            if (e.Updates.Count == 0)
            {
                b.Add(new Block { Kind = BK.Para, A = "No updates recorded yet.", Color = NpcJournalStyle.InkSoft });
                return;
            }
            List<JUpdate> ups = e.Updates.OrderBy(u => u.Day < 0 ? int.MaxValue : u.Day).ToList();
            int latest = ups.FindLastIndex(u => u.Day >= 0);
            for (int i = 0; i < ups.Count; i++)
                b.Add(new Block { Kind = BK.Update, A = (ups[i].Day >= 0 ? NpcJournalText.When(ups[i].Day) : "Not dated") + (i == latest && ups.Count > 1 ? "  \u00B7  latest" : ""),
                                  B = ups[i].Text, Mark = i == latest });
        }

        /// <summary>A text as paragraphs that each fit well within a page (split at line breaks, then between sentences).</summary>
        List<string> Paragraphs(string text, JFont f, float w, float pageH)
        {
            var list = new List<string>();
            if (string.IsNullOrEmpty(text))
                return list;
            float max = pageH * 0.5f;
            foreach (string raw in text.Split('\n'))
            {
                string part = raw.Trim();
                if (part.Length == 0)
                    continue;
                if (NpcJournalStyle.Height(part, f, w) <= max)
                {
                    list.Add(part);
                    continue;
                }
                var sb = new System.Text.StringBuilder();
                foreach (string sentence in System.Text.RegularExpressions.Regex.Split(part, @"(?<=[\.\!\?][\""\u201D]?)\s+"))
                {
                    if (sb.Length > 0 && NpcJournalStyle.Height(sb + " " + sentence, f, w) > max)
                    {
                        list.Add(sb.ToString());
                        sb.Length = 0;
                    }
                    sb.Append(sb.Length > 0 ? " " : "").Append(sentence);
                }
                if (sb.Length > 0)
                    list.Add(sb.ToString());
            }
            return list;
        }

        float RowLabelW(float w) { return Mathf.Min(S(150), w * 0.3f); }

        void Measure(List<Block> blocks, JEntry e, float w)
        {
            float box = S(24), lw = RowLabelW(w);
            foreach (Block k in blocks)
                switch (k.Kind)
                {
                    case BK.Title: k.H = NpcJournalStyle.Height(k.A, k.Font, w) + S(8); break;
                    case BK.Pill: k.H = NpcJournalStyle.PillHeight + S(12); break;
                    case BK.Seal: k.H = Mathf.Max(S(42), NpcJournalStyle.Height(k.A, JFont.Small, w - S(56))) + S(14); break;
                    case BK.Para: k.H = NpcJournalStyle.Height(k.A, k.Font, w) + S(10); break;
                    case BK.Row:
                        k.H = Mathf.Max(NpcJournalStyle.Height(k.B + (k.Link.Length > 0 ? LinkMark : ""), JFont.Body, w - lw), NpcJournalStyle.Height(k.A, JFont.Small, lw - S(10))) + S(8);
                        break;
                    case BK.Heading: k.H = S(12) + NpcJournalStyle.Size(JFont.Heading) + S(8) + Mathf.Max(1f, S(1)) + S(10); break;
                    case BK.Step: k.H = Mathf.Max(box, NpcJournalStyle.Height(k.A, k.Step == JStep.Now ? JFont.BodyBold : JFont.Body, w - box - S(14))) + S(10); break;
                    case BK.Update: k.H = NpcJournalStyle.Height(k.A, JFont.Small, w - S(24)) + S(2) + NpcJournalStyle.Height(k.B, JFont.Body, w - S(24)) + S(14); break;
                    case BK.Line:
                        k.H = Mathf.Max(NpcJournalStyle.Height(k.B + (k.Link.Length > 0 ? LinkMark : ""), JFont.Body, w - k.LabelW), k.A.Length > 0 ? NpcJournalStyle.Size(JFont.Small) + S(6) : 0f) + S(8);
                        break;
                }
        }

        void Paginate(PageSet set, float h)
        {
            float y = 0f;
            int page = 0;
            set.Sections.Clear();
            for (int i = 0; i < set.Blocks.Count; i++)
            {
                Block k = set.Blocks[i];
                // Reason: a heading alone at the foot of a page reads as if its part were empty.
                float need = k.H;
                if (k.Kind == BK.Heading && i + 1 < set.Blocks.Count)
                {
                    need += set.Blocks[i + 1].H;
                    // Reason: a section's small note is not its content - the first real line stays with them too.
                    if (set.Blocks[i + 1].Kind == BK.Para && set.Blocks[i + 1].Font == JFont.Small && i + 2 < set.Blocks.Count && set.Blocks[i + 2].Kind == BK.Line)
                        need += set.Blocks[i + 2].H;
                }
                if (y > 0f && y + need > h)
                {
                    page++;
                    y = 0f;
                }
                k.Page = page;
                k.Y = y;
                if (k.Kind == BK.Gap && y == 0f)
                    continue;
                y += k.H;
                if (k.Kind == BK.Heading)
                    set.Sections.Add(new KeyValuePair<string, int>(k.A, page));
            }
            set.Pages = page + 1;
        }

        float JumpHeight(PageSet set, float w)
        {
            float x = 0f, rows = 1f, h = S(34);
            foreach (KeyValuePair<string, int> s in set.Sections)
            {
                float cw = NpcJournalStyle.Width(s.Key, JFont.Small) + S(22);
                if (x > 0f && x + cw > w)
                {
                    x = 0f;
                    rows++;
                }
                x += cw + S(6);
            }
            return NpcJournalStyle.Size(JFont.Small) + S(10) + rows * (h + S(6)) + S(8);
        }

        void DrawPage(PageSet set, int page, JEntry e, Rect area)
        {
            float x = area.x, w = area.width - S(6), lw = RowLabelW(w), box = S(24);
            for (int i = 0; i < set.Blocks.Count; i++)
            {
                Block k = set.Blocks[i];
                if (k.Page != page)
                    continue;
                float y = area.y + k.Y;
                bool link = LinkOk(k.Link, e);
                switch (k.Kind)
                {
                    case BK.Title:
                        NpcJournalStyle.Text(new Rect(x, y, w, k.H), k.A, k.Font, NpcJournalStyle.Ink);
                        break;
                    case BK.Pill:
                        NpcJournalStyle.Pill(x, y, e);
                        break;
                    case BK.Seal:
                        float seal = S(42), sh = NpcJournalStyle.Height(k.A, JFont.Small, w - seal - S(14));
                        NpcJournalBook.Seal(new Rect(x, y, seal, seal), NpcJournalStyle.StatusColor(e.Status), SealMark(e.Status));
                        NpcJournalStyle.Text(new Rect(x + seal + S(14), y + Mathf.Max(0f, (seal - sh) / 2), w - seal - S(14), sh + S(4)), k.A, JFont.Small, k.Color);
                        break;
                    case BK.Para:
                        NpcJournalStyle.Text(new Rect(x, y, w, k.H), k.A, k.Font, k.Color);
                        break;
                    case BK.Row:
                        if (link)
                            LinkHit(i, new Rect(x, y - S(2), w, k.H - S(2)), area, k.Link);
                        NpcJournalStyle.Text(new Rect(x, y + S(2), lw - S(10), S(60)), k.A, JFont.Small, NpcJournalStyle.InkSoft);
                        NpcJournalStyle.Text(new Rect(x + lw, y, w - lw, k.H), k.B + (link ? LinkMark : ""), JFont.Body, link ? LinkInk : NpcJournalStyle.Ink);
                        break;
                    case BK.Heading:
                        y += S(12);
                        NpcJournalStyle.Text(new Rect(x, y, w, S(36)), k.A, JFont.Heading, NpcJournalStyle.Ink);
                        NpcJournalStyle.Fill(new Rect(x, y + NpcJournalStyle.Size(JFont.Heading) + S(8), w, Mathf.Max(1f, S(1))), NpcJournalStyle.GoldDim);
                        break;
                    case BK.Step:
                        NpcJournalStyle.Check(new Rect(x, y + S(1), box, box), k.Step);
                        Color c = k.Step == JStep.Done ? NpcJournalStyle.InkSoft : k.Step == JStep.Failed ? NpcJournalStyle.StatusColor(JStatus.Failed) : NpcJournalStyle.Ink;
                        NpcJournalStyle.Text(new Rect(x + box + S(14), y, w - box - S(14), k.H), k.A, k.Step == JStep.Now ? JFont.BodyBold : JFont.Body, c);
                        break;
                    case BK.Update:
                        NpcJournalStyle.Fill(new Rect(x + S(4), y + S(8), S(8), S(8)), k.Mark ? NpcJournalBook.Ribbon : NpcJournalStyle.GoldDim);
                        float wh = NpcJournalStyle.Height(k.A, JFont.Small, w - S(24));
                        NpcJournalStyle.Text(new Rect(x + S(24), y, w - S(24), wh + S(4)), k.A, JFont.Small, NpcJournalStyle.InkSoft);
                        NpcJournalStyle.Text(new Rect(x + S(24), y + wh + S(2), w - S(24), k.H), k.B, JFont.Body, NpcJournalStyle.Ink);
                        break;
                    case BK.Line:
                        if (link)
                            LinkHit(i, new Rect(x, y - S(2), w, k.H - S(2)), area, k.Link);
                        if (k.A.Length > 0)
                            NpcJournalStyle.Text(new Rect(x, y + S(2), k.LabelW - S(8), S(30)), k.A, JFont.Small, NpcJournalStyle.InkSoft);
                        NpcJournalStyle.Text(new Rect(x + k.LabelW, y, w - k.LabelW, k.H), k.B + (link ? LinkMark : ""), JFont.Body, link ? LinkInk : NpcJournalStyle.Ink);
                        break;
                    case BK.Jump:
                        DrawJump(set, e, new Rect(x, y, w, k.H), area);
                        break;
                }
            }
        }

        /// <summary>A line that opens another entry: the whole line is the button.</summary>
        void LinkHit(int i, Rect r, Rect view, string target)
        {
            string id = "lnk:" + i;
            if (IsHot(id))
                NpcJournalStyle.Fill(r, NpcJournalStyle.Hover);
            Add(id, r, view, null, () => Follow(target));
        }

        /// <summary>"In this entry": one chip per part, which turns to the page it starts on.</summary>
        void DrawJump(PageSet set, JEntry e, Rect r, Rect view)
        {
            NpcJournalStyle.Text(new Rect(r.x, r.y, r.width, S(30)), "In this entry (" + set.Pages + " pages):", JFont.Small, NpcJournalStyle.InkSoft);
            float x = r.x, y = r.y + NpcJournalStyle.Size(JFont.Small) + S(10), h = S(34);
            for (int i = 0; i < set.Sections.Count; i++)
            {
                KeyValuePair<string, int> s = set.Sections[i];
                float cw = NpcJournalStyle.Width(s.Key, JFont.Small) + S(22);
                if (x > r.x && x + cw > r.xMax)
                {
                    x = r.x;
                    y += h + S(6);
                }
                Rect chip = new Rect(x, y, cw, h);
                string id = "jump:" + i;
                if (IsHot(id))
                    NpcJournalStyle.Fill(chip, NpcJournalStyle.Hover);
                NpcJournalStyle.Outline(chip, NpcJournalStyle.GoldDim, Mathf.Max(1f, S(1)));
                NpcJournalStyle.Text(chip, s.Key, JFont.Small, LinkInk, TextAnchor.MiddleCenter);
                int to = s.Value;
                string entry = e.Id;
                Add(id, chip, view, null, () =>
                {
                    if (DetailPageOf(entry) == to)
                        return;
                    entryPage[entry] = to;
                    StartFlip(true);
                });
                x += cw + S(6);
            }
        }
    }
}
