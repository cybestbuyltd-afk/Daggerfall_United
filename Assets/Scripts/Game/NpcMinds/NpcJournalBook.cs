// NPC Minds - the journal's magic book: the painted open book (NpcJournalArt) with live text laid on its pages, ribbon
// bookmarks, a soft magical glow, wax seals, parchment buttons, ink flourishes and the page-turn overlay.
// Only the empty book is a picture; every word is drawn as live text on top.
using UnityEngine;

namespace NpcMinds
{
    public static class NpcJournalBook
    {
        // Text areas as fractions of the painted spread (measured on the 1280x720 art): inside the corner flourishes
        // and well clear of the binding in the middle.
        static readonly Rect LeftText = Rect.MinMaxRect(0.135f, 0.10f, 0.462f, 0.89f);
        static readonly Rect RightText = Rect.MinMaxRect(0.538f, 0.10f, 0.865f, 0.89f);
        public const float Aspect = 16f / 9f, PageAspect = 8f / 9f;

        public static readonly Color Ribbon = new Color(0.47f, 0.11f, 0.09f), RibbonOff = new Color(0.78f, 0.66f, 0.46f),
            Glow = new Color(0.55f, 0.78f, 1f), Plaque = new Color(0.24f, 0.13f, 0.08f), Brass = new Color(0.8f, 0.62f, 0.3f);

        static Texture2D book, ribbon, glow, disc;

        static void Build()
        {
            book = new Texture2D(2, 2, TextureFormat.RGB24, true);
            ImageConversion.LoadImage(book, System.Convert.FromBase64String(string.Concat(NpcJournalArt.Book)));
            book.filterMode = FilterMode.Trilinear;
            book.wrapMode = TextureWrapMode.Clamp;
            ribbon = Shape(96, 32, (u, v) => u < 0.86f ? 1f : Mathf.Clamp01((Mathf.Abs(v - 0.5f) * 2f - (u - 0.86f) / 0.14f) * 12f + 0.5f));
            glow = Shape(64, 64, (u, v) => { float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f; return Mathf.Pow(Mathf.Clamp01(1f - d), 2f); });
            disc = Shape(64, 64, (u, v) => Mathf.Clamp01((1f - Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f) * 20f));
        }

        /// <summary>A white texture whose alpha follows the given shape (u, v in 0..1).</summary>
        static Texture2D Shape(int w, int h, System.Func<float, float, float> alpha)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = new Color(1f, 1f, 1f, alpha((x + 0.5f) / w, (y + 0.5f) / h));
            t.SetPixels(px);
            t.Apply();
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            return t;
        }

        static void Ready() { if (book == null) Build(); }

        static float S(float v) { return NpcJournalStyle.S(v); }

        static Rect L(Rect r) { return NpcJournalStyle.Local(r); }

        /// <summary>The book picture. single = one page only (narrow screens): the right page of the spread.</summary>
        public static void Draw(Rect r, bool single)
        {
            Ready();
            GUI.DrawTextureWithTexCoords(L(r), book, single ? new Rect(0.5f, 0f, 0.5f, 1f) : new Rect(0f, 0f, 1f, 1f));
        }

        /// <summary>Where text may go on a page of the drawn book.</summary>
        public static Rect TextArea(Rect r, bool single, bool right)
        {
            // Reason: the single page is the right half of the picture, so its paper starts just past the spine;
            // the text area used to start left of the picture itself and the first letters fell off the page.
            Rect f = single ? Rect.MinMaxRect(0.062f, RightText.y, (RightText.xMax - 0.5f) * 2f + 0.005f, RightText.yMax)
                            : right ? RightText : LeftText;
            return new Rect(Mathf.Round(r.x + f.x * r.width), Mathf.Round(r.y + f.y * r.height), Mathf.Round(f.width * r.width), Mathf.Round(f.height * r.height));
        }

        /// <summary>A soft blue-gold aura. pulse = 0..1 brightness (constant when animations are off).</summary>
        public static void Aura(Rect r, Color c, float strength)
        {
            Ready();
            Color old = GUI.color;
            GUI.color = new Color(c.r, c.g, c.b, c.a * strength);
            GUI.DrawTexture(L(r), glow, ScaleMode.StretchToFill, true);
            GUI.color = old;
        }

        /// <summary>The faint glow around the cover: four soft strips just outside its edge.</summary>
        public static void CoverGlow(Rect b, float strength)
        {
            float g = S(46);
            Aura(new Rect(b.x - g, b.y - g, b.width + 2 * g, g * 2.2f), Glow, strength * 0.55f);
            Aura(new Rect(b.x - g, b.yMax - g * 1.2f, b.width + 2 * g, g * 2.2f), Glow, strength * 0.55f);
            Aura(new Rect(b.x - g, b.y - g, g * 2.2f, b.height + 2 * g), Glow, strength * 0.55f);
            Aura(new Rect(b.xMax - g * 1.2f, b.y - g, g * 2.2f, b.height + 2 * g), Glow, strength * 0.55f);
        }

        /// <summary>A ribbon bookmark with a swallow-tail end, a darker hem and a gold edge line.</summary>
        public static void RibbonTab(Rect r, bool on, bool hot)
        {
            Ready();
            Color old = GUI.color;
            Color body = on ? Ribbon : hot ? Color.Lerp(RibbonOff, Color.white, 0.18f) : RibbonOff;
            GUI.color = new Color(0f, 0f, 0f, 0.35f);
            GUI.DrawTexture(L(new Rect(r.x + S(3), r.y + S(4), r.width, r.height)), ribbon, ScaleMode.StretchToFill, true);
            GUI.color = body;
            GUI.DrawTexture(L(r), ribbon, ScaleMode.StretchToFill, true);
            GUI.color = new Color(0f, 0f, 0f, 0.18f);
            GUI.DrawTexture(L(new Rect(r.x, r.yMax - S(5), r.width * 0.86f, S(5))), Texture2D.whiteTexture);
            GUI.color = on ? NpcJournalStyle.Gold : NpcJournalStyle.GoldDim;
            GUI.DrawTexture(L(new Rect(r.x, r.y + S(3), r.width * 0.86f, Mathf.Max(1f, S(1)))), Texture2D.whiteTexture);
            GUI.DrawTexture(L(new Rect(r.x, r.yMax - S(4), r.width * 0.86f, Mathf.Max(1f, S(1)))), Texture2D.whiteTexture);
            GUI.color = old;
        }

        /// <summary>A round wax seal with a mark pressed into it.</summary>
        public static void Seal(Rect r, Color wax, string mark)
        {
            Ready();
            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.3f);
            GUI.DrawTexture(L(new Rect(r.x + S(2), r.y + S(3), r.width, r.height)), disc, ScaleMode.StretchToFill, true);
            GUI.color = Color.Lerp(wax, Color.black, 0.25f);
            GUI.DrawTexture(L(r), disc, ScaleMode.StretchToFill, true);
            GUI.color = wax;
            float i = r.width * 0.14f;
            GUI.DrawTexture(L(new Rect(r.x + i, r.y + i, r.width - 2 * i, r.height - 2 * i)), disc, ScaleMode.StretchToFill, true);
            GUI.color = old;
            NpcJournalStyle.Text(r, mark, JFont.BodyBold, new Color(1f, 0.92f, 0.8f), TextAnchor.MiddleCenter);
        }

        /// <summary>A parchment button with a brass edge. Disabled ones are faded and never look pressable.</summary>
        public static void Button(Rect r, string label, bool hot, bool enabled)
        {
            NpcJournalStyle.Fill(new Rect(r.x + S(2), r.y + S(3), r.width, r.height), new Color(0f, 0f, 0f, enabled ? 0.25f : 0.1f));
            NpcJournalStyle.Parchment(r);
            if (hot && enabled)
                NpcJournalStyle.Fill(r, new Color(1f, 0.95f, 0.75f, 0.35f));
            NpcJournalStyle.Outline(r, enabled ? (hot ? NpcJournalStyle.Gold : Brass) : NpcJournalStyle.Disabled, Mathf.Max(2f, S(2)));
            NpcJournalStyle.Outline(new Rect(r.x + S(4), r.y + S(4), r.width - S(8), r.height - S(8)), new Color(0.45f, 0.33f, 0.18f, enabled ? 0.35f : 0.15f), Mathf.Max(1f, S(1)));
            NpcJournalStyle.Text(r, label, JFont.BodyBold, enabled ? NpcJournalStyle.Ink : NpcJournalStyle.Disabled, TextAnchor.MiddleCenter);
        }

        /// <summary>An ink flourish: two fine lines with a diamond between them.</summary>
        public static void Flourish(float x, float y, float w)
        {
            float mid = x + w / 2, gap = S(16), t = Mathf.Max(1f, S(1));
            NpcJournalStyle.Fill(new Rect(x + S(10), y, mid - gap - x - S(10), t), NpcJournalStyle.InkSoft);
            NpcJournalStyle.Fill(new Rect(mid + gap, y, x + w - S(10) - mid - gap, t), NpcJournalStyle.InkSoft);
            NpcJournalStyle.Text(new Rect(mid - gap, y - S(12), gap * 2, S(24)), "\u2756", JFont.Small, NpcJournalStyle.InkSoft, TextAnchor.MiddleCenter);
        }

        /// <summary>A small dark leather plaque with gold text (the chapter name over the details).</summary>
        public static float PlaqueAt(float x, float y, string text)
        {
            float w = NpcJournalStyle.Width(text, JFont.Small) + S(30), h = NpcJournalStyle.Size(JFont.Small) + S(14);
            Rect r = new Rect(x, y, w, h);
            NpcJournalStyle.Leather(r);
            NpcJournalStyle.Outline(r, NpcJournalStyle.GoldDim, Mathf.Max(1f, S(1)));
            NpcJournalStyle.Text(r, text, JFont.Small, NpcJournalStyle.Gold, TextAnchor.MiddleCenter);
            return h;
        }

        /// <summary>The brass close button on the cover corner.</summary>
        public static void Close(Rect r, bool hot)
        {
            Ready();
            if (hot)
                Aura(new Rect(r.x - r.width * 0.5f, r.y - r.height * 0.5f, r.width * 2f, r.height * 2f), Glow, 0.9f);
            Seal(r, hot ? Color.Lerp(Brass, Color.white, 0.2f) : Brass, "");
            NpcJournalStyle.Text(r, "\u2715", JFont.Heading, Plaque, TextAnchor.MiddleCenter);
        }

        /// <summary>
        /// The turning page over the new spread, t = 0..1. forward: the right page lifts and falls onto the left one.
        /// Reason: drawn from the book picture itself, so the turning leaf matches the paper under it.
        /// </summary>
        public static void Flip(Rect b, float t, bool forward)
        {
            Ready();
            float half = b.width * 0.5f, gutter = b.x + half;
            t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
            bool firstHalf = t < 0.5f;
            float k = firstHalf ? 1f - t * 2f : (t - 0.5f) * 2f;   // width of the leaf, 1 = flat, 0 = edge on
            bool onRight = forward ? firstHalf : !firstHalf;
            float w = Mathf.Max(1f, half * 0.92f * k);
            Rect leaf = onRight ? new Rect(gutter, b.y + b.height * 0.03f, w, b.height * 0.94f)
                                : new Rect(gutter - w, b.y + b.height * 0.03f, w, b.height * 0.94f);
            Rect uv = onRight ? new Rect(0.52f, 0.03f, 0.43f, 0.94f) : new Rect(0.05f, 0.03f, 0.43f, 0.94f);
            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.25f * (1f - k));
            GUI.DrawTexture(L(onRight ? new Rect(gutter, leaf.y, w + S(24), leaf.height) : new Rect(gutter - w - S(24), leaf.y, w + S(24), leaf.height)), Texture2D.whiteTexture);
            GUI.color = Color.Lerp(new Color(0.75f, 0.68f, 0.58f), Color.white, k);
            GUI.DrawTextureWithTexCoords(L(leaf), book, uv);
            GUI.color = old;
        }
    }
}
