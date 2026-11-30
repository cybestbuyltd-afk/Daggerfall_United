// NPC Minds - the journal's entry details (the right page of a chapter): chapter plaque, full title, status and a wax
// seal saying how sure it is, source, place, people and dates, the description (in a compact scroll box when long),
// the category's own facts, objectives ticked only by the game, updates in date order, and parchment buttons for
// the actions the game can really carry out (the others are named with the reason). Also the "View source" sheet.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NpcMinds
{
    public partial class NpcJournalWindow
    {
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
                case JCat.Events: return "What happened";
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

        void DrawDetail(Rect r, JEntry e, bool back)
        {
            float top = r.y;
            if (back)
                top = BackLink(r, "\u2039  Back to the list", () => { detailPage = false; StartFlip(false); }) + S(8);
            string plaque = "\u203A  " + NpcJournalText.CatNames[(int)e.Cat];
            float plaqueH = NpcJournalBook.PlaqueAt(r.x, top, plaque);
            if (NpcJournalData.IsTracked(e))
                TagAt(r.x + NpcJournalStyle.Width(plaque, JFont.Small) + S(42), top + (plaqueH - NpcJournalStyle.PillHeight) / 2, "\u2691 Tracked");
            top += plaqueH + S(14);
            List<JAction> acts = NpcJournalActions.For(e, this);
            float foot = FooterHeight(acts, r.width);
            string key = "detail:" + e.Id;
            Rect area = new Rect(r.x, top, r.width, r.yMax - foot - top - S(6));
            areas[key] = area;
            float start = area.y - ScrollOf(key), y = start, w = area.width - S(18), x = area.x;
            NpcJournalStyle.Clip(area);
            float th = NpcJournalStyle.Height(e.Title, JFont.Title, w);
            NpcJournalStyle.Text(new Rect(x, y, w, th + S(4)), e.Title, JFont.Title, NpcJournalStyle.Ink);
            y += th + S(10);
            NpcJournalStyle.Pill(x, y, e);
            y += NpcJournalStyle.PillHeight + S(14);
            if (e.Confirm.Length > 0)
            {
                float seal = S(42);
                NpcJournalBook.Seal(new Rect(x, y, seal, seal), NpcJournalStyle.StatusColor(e.Status), SealMark(e.Status));
                float sh = NpcJournalStyle.Height(e.Confirm, JFont.Small, w - seal - S(14));
                NpcJournalStyle.Text(new Rect(x + seal + S(14), y + Mathf.Max(0f, (seal - sh) / 2), w - seal - S(14), sh + S(4)), e.Confirm, JFont.Small,
                    e.Status == JStatus.Reported ? NpcJournalStyle.StatusColor(JStatus.Reported) : NpcJournalStyle.InkSoft);
                y += Mathf.Max(seal, sh) + S(16);
            }
            if (e.Attention.Length > 0)
                y = Para(x, y, w, "\u2691 " + e.Attention, JFont.BodyBold, NpcJournalStyle.StatusColor(JStatus.Urgent)) + S(10);
            if (e.Description.Length > 0)
                y = Description(x, y, w, e) + S(16);
            y = Row(x, y, w, "Source", e.Source.Length > 0 ? e.Source : "Not recorded");
            y = Row(x, y, w, "Location", e.Location.Length > 0 ? e.Location : "Not known");
            if (e.People.Count > 0)
                y = Row(x, y, w, "People", string.Join(", ", e.People.ToArray()));
            if (e.Received >= 0 || e.EventDay < 0)
                y = Row(x, y, w, "Received", NpcJournalText.When(e.Received));
            if (e.EventDay >= 0 && e.EventDay != e.Received)
                y = Row(x, y, w, e.Cat == JCat.People ? "Last met" : "Happened", NpcJournalText.When(e.EventDay));
            y += S(10);
            if (e.Facts.Count > 0)
            {
                y = Heading(x, y, w, FactsHeading(e.Cat));
                foreach (KeyValuePair<string, string> f in e.Facts)
                    y = Row(x, y, w, f.Key, f.Value);
                y += S(12);
            }
            y = Objectives(x, y, w, e);
            y = Updates(x, y, w, e);
            NpcJournalStyle.EndClip();
            contentHeight[key] = y - start + S(10);
            NpcJournalStyle.Bar(area, ScrollOf(key), contentHeight[key]);
            DrawFooter(new Rect(r.x, r.yMax - foot, r.width, foot), acts, r);
        }

        /// <summary>The description; a long one gets its own small scroll box so the facts below stay in reach.</summary>
        float Description(float x, float y, float w, JEntry e)
        {
            float h = NpcJournalStyle.Height(e.Description, JFont.Body, w - S(34));
            float max = S(240);
            if (h <= max)
                return Para(x, y, w, e.Description, JFont.Body, NpcJournalStyle.Ink);
            Rect box = new Rect(x, y, w, max);
            NpcJournalStyle.Fill(box, new Color(0.55f, 0.4f, 0.22f, 0.07f));
            NpcJournalStyle.Outline(box, NpcJournalStyle.Line, Mathf.Max(1f, S(1)));
            Rect inner = new Rect(x + S(12), y + S(8), w - S(20), max - S(16));
            string key = "desc:" + e.Id;
            areas[key] = inner;
            contentHeight[key] = h + S(8);
            NpcJournalStyle.Clip(inner);
            NpcJournalStyle.Text(new Rect(inner.x, inner.y - ScrollOf(key), inner.width - S(14), h + S(4)), e.Description, JFont.Body, NpcJournalStyle.Ink);
            NpcJournalStyle.EndClip();
            NpcJournalStyle.Bar(inner, ScrollOf(key), contentHeight[key]);
            return box.yMax;
        }

        float TagAt(float x, float y, string text)
        {
            float w = NpcJournalStyle.Width(text, JFont.Small) + S(14);
            NpcJournalStyle.Outline(new Rect(x, y, w, NpcJournalStyle.PillHeight), NpcJournalStyle.GoldDim, Mathf.Max(1f, S(1)));
            NpcJournalStyle.Text(new Rect(x, y + S(3), w, NpcJournalStyle.PillHeight), text, JFont.Small, NpcJournalStyle.Ink, TextAnchor.UpperCenter);
            return w;
        }

        float Heading(float x, float y, float w, string text)
        {
            NpcJournalStyle.Text(new Rect(x, y, w, S(36)), text, JFont.Heading, NpcJournalStyle.Ink);
            y += NpcJournalStyle.Size(JFont.Heading) + S(8);
            NpcJournalStyle.Fill(new Rect(x, y, w, Mathf.Max(1f, S(1))), NpcJournalStyle.GoldDim);
            return y + S(10);
        }

        float Para(float x, float y, float w, string text, JFont f, Color c)
        {
            float h = NpcJournalStyle.Height(text, f, w);
            NpcJournalStyle.Text(new Rect(x, y, w, h + S(4)), text, f, c);
            return y + h;
        }

        /// <summary>A label / value line; the value wraps beside its label.</summary>
        float Row(float x, float y, float w, string label, string value)
        {
            float lw = Mathf.Min(S(150), w * 0.3f);
            NpcJournalStyle.Text(new Rect(x, y + S(2), lw - S(10), S(60)), label, JFont.Small, NpcJournalStyle.InkSoft);
            float vh = NpcJournalStyle.Height(value, JFont.Body, w - lw);
            NpcJournalStyle.Text(new Rect(x + lw, y, w - lw, vh + S(4)), value, JFont.Body, NpcJournalStyle.Ink);
            return y + Mathf.Max(vh, NpcJournalStyle.Height(label, JFont.Small, lw - S(10))) + S(8);
        }

        float Objectives(float x, float y, float w, JEntry e)
        {
            if (e.Objectives.Count == 0 && e.ObjectivesNote.Length == 0)
                return y;
            y = Heading(x, y, w, "Objectives");
            if (e.Objectives.Count == 0)
                return Para(x, y, w, e.ObjectivesNote, JFont.Body, NpcJournalStyle.InkSoft) + S(18);
            int done = e.Objectives.FindAll(o => o.State == JStep.Done).Count;
            y = Para(x, y, w, done + " of " + e.Objectives.Count + " done. The game ticks them when they really happen - they cannot be ticked by hand.", JFont.Small, NpcJournalStyle.InkSoft) + S(10);
            float box = S(24);
            foreach (JObjective o in e.Objectives)
            {
                NpcJournalStyle.Check(new Rect(x, y + S(1), box, box), o.State);
                Color c = o.State == JStep.Done ? NpcJournalStyle.InkSoft : o.State == JStep.Failed ? NpcJournalStyle.StatusColor(JStatus.Failed) : NpcJournalStyle.Ink;
                string text = o.Text + (o.State == JStep.Now ? "  (next)" : "");
                float h = NpcJournalStyle.Height(text, o.State == JStep.Now ? JFont.BodyBold : JFont.Body, w - box - S(14));
                NpcJournalStyle.Text(new Rect(x + box + S(14), y, w - box - S(14), h + S(4)), text, o.State == JStep.Now ? JFont.BodyBold : JFont.Body, c);
                y += Mathf.Max(box, h) + S(10);
            }
            return y + S(10);
        }

        /// <summary>Updates oldest first (undated ones last); the newest dated one is marked "latest".</summary>
        float Updates(float x, float y, float w, JEntry e)
        {
            y = Heading(x, y, w, "Updates");
            if (e.Updates.Count == 0)
                return Para(x, y, w, "No updates recorded yet.", JFont.Body, NpcJournalStyle.InkSoft) + S(10);
            List<JUpdate> ups = e.Updates.OrderBy(u => u.Day < 0 ? int.MaxValue : u.Day).ToList();
            int latest = ups.FindLastIndex(u => u.Day >= 0);
            for (int i = 0; i < ups.Count; i++)
            {
                JUpdate u = ups[i];
                string when = (u.Day >= 0 ? NpcJournalText.When(u.Day) : "Not dated") + (i == latest && ups.Count > 1 ? "  \u00B7  latest" : "");
                NpcJournalStyle.Fill(new Rect(x + S(4), y + S(8), S(8), S(8)), i == latest ? NpcJournalBook.Ribbon : NpcJournalStyle.GoldDim);
                y = Para(x + S(24), y, w - S(24), when, JFont.Small, NpcJournalStyle.InkSoft) + S(2);
                y = Para(x + S(24), y, w - S(24), u.Text, JFont.Body, NpcJournalStyle.Ink) + S(14);
            }
            return y;
        }

        float FooterHeight(List<JAction> acts, float width)
        {
            float h = 0f;
            Layout(acts, new Rect(0, 0, width, 0), out h);
            return h;
        }

        /// <summary>
        /// Lays the usable actions out as buttons in rows; the ones the game cannot carry out for this entry are only
        /// named underneath with the reason. Reason: a button is shown only when real game data supports it.
        /// </summary>
        List<Rect> Layout(List<JAction> acts, Rect r, out float height)
        {
            var rects = new List<Rect>();
            float bh = S(48), x = r.x, y = r.y + S(14);
            bool any = false;
            foreach (JAction a in acts)
            {
                if (!a.Enabled)
                {
                    rects.Add(new Rect());
                    continue;
                }
                any = true;
                float bw = NpcJournalStyle.Width(a.Label, JFont.BodyBold) + S(36);
                if (x > r.x && x + bw > r.xMax)
                {
                    x = r.x;
                    y += bh + S(10);
                }
                rects.Add(new Rect(x, y, bw, bh));
                x += bw + S(10);
            }
            if (any)
                y += bh + S(8);
            string off = Unavailable(acts);
            if (off.Length > 0)
                y += NpcJournalStyle.Height(off, JFont.Small, r.width) + S(4);
            height = y - r.y + S(4);
            return rects;
        }

        static string Unavailable(List<JAction> acts)
        {
            var parts = new List<string>();
            foreach (JAction a in acts)
                if (!a.Enabled)
                    parts.Add(a.Label + ": " + a.Why);
            return parts.Count > 0 ? "Not available - " + string.Join("  ", parts.ToArray()) : "";
        }

        void DrawFooter(Rect r, List<JAction> acts, Rect view)
        {
            float height;
            List<Rect> rects = Layout(acts, r, out height);
            NpcJournalBook.Flourish(r.x, r.y + S(4), r.width);
            float y = r.y + S(14);
            for (int i = 0; i < acts.Count; i++)
            {
                JAction a = acts[i];
                if (!a.Enabled)
                    continue;
                Rect b = rects[i];
                string id = "act:" + i + ":" + a.Label;
                NpcJournalBook.Button(b, a.Label, IsHot(id), true);
                Add(id, b, view, null, a.Do);
                y = b.yMax + S(8);
            }
            string off = Unavailable(acts);
            if (off.Length > 0)
                Para(r.x, y, r.width, off, JFont.Small, NpcJournalStyle.InkSoft);
        }

        /// <summary>The source sheet over the book; while it is open only its own button works.</summary>
        void DrawSource(Rect page)
        {
            drawing.Clear();
            NpcJournalStyle.Fill(page, NpcJournalStyle.Shade);
            float w = Mathf.Min(page.width * 0.8f, S(980)), pad = S(26);
            float textH = NpcJournalStyle.Height(sourceText, JFont.Body, w - 2 * pad - S(14));
            float titleH = NpcJournalStyle.Height(sourceTitle, JFont.Heading, w - 2 * pad);
            float h = Mathf.Min(page.height * 0.85f, titleH + textH + S(150));
            Rect sheet = new Rect(page.center.x - w / 2, page.center.y - h / 2, w, h);
            NpcJournalStyle.Parchment(sheet);
            NpcJournalStyle.Outline(sheet, NpcJournalBook.Brass, Mathf.Max(2f, S(3)));
            NpcJournalStyle.Text(new Rect(sheet.x + pad, sheet.y + pad, w - 2 * pad, titleH + S(4)), sourceTitle, JFont.Heading, NpcJournalStyle.Ink);
            Rect close = new Rect(sheet.xMax - pad - S(140), sheet.yMax - pad - S(48), S(140), S(48));
            Rect text = new Rect(sheet.x + pad, sheet.y + pad + titleH + S(16), w - 2 * pad, close.y - S(14) - (sheet.y + pad + titleH + S(16)));
            areas.Clear();
            areas["source"] = text;
            NpcJournalStyle.Clip(text);
            NpcJournalStyle.Text(new Rect(text.x, text.y - ScrollOf("source"), text.width - S(14), textH + S(10)), sourceText, JFont.Body, NpcJournalStyle.Ink);
            NpcJournalStyle.EndClip();
            contentHeight["source"] = textH + S(10);
            NpcJournalStyle.Bar(text, ScrollOf("source"), contentHeight["source"]);
            NpcJournalBook.Button(close, "Close", IsHot("source:close"), true);
            Add("source:close", close, sheet, null, () => sourceTitle = null);
            if (focus != "source:close")
                focus = "source:close";
        }
    }
}
