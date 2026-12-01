// NPC Minds - the foot of an entry's page: parchment buttons for the actions the game can really carry out (the
// others are named with the reason), and the "View source" sheet that lies over the book.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public partial class NpcJournalWindow
    {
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
