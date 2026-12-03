// NPC Minds - the journal's look: stone frame, dark leather navigation, light parchment pages and restrained gold,
// drawn with live text in readable system fonts (serif headings, plain serif body) and tinted category icons.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public enum JFont { Body, BodyBold, Small, Heading, Title }

    public static class NpcJournalStyle
    {
        public static readonly Color Ink = new Color(0.16f, 0.11f, 0.07f), InkSoft = new Color(0.34f, 0.26f, 0.18f),
            InkFaint = new Color(0.16f, 0.11f, 0.07f, 0.45f), Gold = new Color(0.86f, 0.69f, 0.36f), GoldDim = new Color(0.62f, 0.48f, 0.25f),
            NavText = new Color(0.93f, 0.87f, 0.74f), NavSoft = new Color(0.76f, 0.68f, 0.55f), Tile = new Color(0.9f, 0.83f, 0.67f),
            Pick = new Color(0.72f, 0.56f, 0.32f, 0.38f), Hover = new Color(0.72f, 0.56f, 0.32f, 0.18f), Line = new Color(0.45f, 0.33f, 0.18f, 0.45f),
            Focus = new Color(0.95f, 0.75f, 0.25f), Shade = new Color(0f, 0f, 0f, 0.55f), Disabled = new Color(0.16f, 0.11f, 0.07f, 0.35f);

        static Texture2D white, parchment, leather, stone;
        static Texture2D[] icons;
        static Font body, heading;
        static readonly Dictionary<JFont, GUIStyle> styles = new Dictionary<JFont, GUIStyle>();
        static readonly Dictionary<string, float> heights = new Dictionary<string, float>();
        static readonly Stack<Vector2> origins = new Stack<Vector2>();
        static Vector2 origin;
        public static float U = 1f;                       // pixels per design pixel (1 at 1080 lines)

        public static float S(float v) { return Mathf.Round(v * U); }

        public static int Size(JFont f)
        {
            switch (f)
            {
                case JFont.Title: return Mathf.Max(22, Mathf.RoundToInt(32 * U));
                case JFont.Heading: return Mathf.Max(17, Mathf.RoundToInt(22 * U));
                case JFont.Small: return Mathf.Max(13, Mathf.RoundToInt(16 * U));
                default: return Mathf.Max(14, Mathf.RoundToInt(19 * U));
            }
        }

        public static void Begin(Rect screen)
        {
            U = Mathf.Clamp(screen.height / 1080f, 0.75f, 3f);
            if (white == null)
                Build();
            origins.Clear();
            origin = Vector2.zero;
        }

        static void Build()
        {
            white = Solid(Color.white);
            parchment = Noise(256, new Color(0.95f, 0.9f, 0.78f), new Color(0.86f, 0.77f, 0.6f), 9f, 0.55f);
            leather = Noise(256, new Color(0.24f, 0.15f, 0.09f), new Color(0.13f, 0.08f, 0.05f), 22f, 0.35f);
            stone = Noise(128, new Color(0.5f, 0.48f, 0.44f), new Color(0.27f, 0.26f, 0.24f), 14f, 0.0f);
            // Reason: a font missing from this PC falls back to the next name; the symbol font supplies the check marks.
            body = Font.CreateDynamicFontFromOSFont(new[] { "Georgia", "Palatino Linotype", "Book Antiqua", "Cambria", "Segoe UI Symbol", "Arial" }, 19);
            heading = Font.CreateDynamicFontFromOSFont(new[] { "Palatino Linotype", "Book Antiqua", "Constantia", "Georgia", "Segoe UI Symbol", "Arial" }, 24);
            // Reason: the icon sheet was drawn for the first eight chapters; "Day by Day" brings its own.
            var png = new List<string>(NpcJournalIcons.Png);
            png.Insert((int)JCat.Days, NpcJournalIconDays.Png);
            icons = new Texture2D[png.Count];
            for (int i = 0; i < icons.Length; i++)
            {
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, true);
                ImageConversion.LoadImage(t, System.Convert.FromBase64String(png[i]));
                t.filterMode = FilterMode.Trilinear;
                t.wrapMode = TextureWrapMode.Clamp;
                icons[i] = t;
            }
        }

        static Texture2D Solid(Color c)
        {
            var t = new Texture2D(1, 1);
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        /// <summary>Soft mottled material: two Perlin octaves between a light and a dark tone, darker towards the edges.</summary>
        static Texture2D Noise(int size, Color light, Color dark, float scale, float vignette)
        {
            var t = new Texture2D(size, size, TextureFormat.RGB24, false);
            var px = new Color[size * size];
            float seed = scale * 3.7f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size, v = y / (float)size;
                    float n = Mathf.PerlinNoise(seed + u * scale, seed + v * scale) * 0.65f + Mathf.PerlinNoise(seed * 2 + u * scale * 4, v * scale * 4) * 0.35f;
                    float edge = Mathf.Min(Mathf.Min(u, 1 - u), Mathf.Min(v, 1 - v));
                    float dim = vignette * Mathf.Clamp01(1f - edge * 6f);
                    px[y * size + x] = Color.Lerp(light, dark, Mathf.Clamp01(n * 0.7f + dim));
                }
            t.SetPixels(px);
            t.Apply();
            t.wrapMode = TextureWrapMode.Repeat;
            return t;
        }

        public static GUIStyle Style(JFont f, Color c)
        {
            return Style(f, c, TextAnchor.UpperLeft);
        }

        // Reason: no optional TextAnchor parameter - DFU's runtime compiler rejects enum defaults from Unity assemblies.
        public static GUIStyle Style(JFont f, Color c, TextAnchor align)
        {
            GUIStyle s;
            if (!styles.TryGetValue(f, out s))
            {
                s = new GUIStyle { wordWrap = true, richText = false, clipping = TextClipping.Clip, padding = new RectOffset(0, 0, 0, 0) };
                s.font = f == JFont.Heading || f == JFont.Title ? heading : body;
                s.fontStyle = f == JFont.BodyBold || f == JFont.Heading || f == JFont.Title ? FontStyle.Bold : FontStyle.Normal;
                styles[f] = s;
            }
            s.fontSize = Size(f);
            s.normal.textColor = c;
            s.alignment = align;
            return s;
        }

        /// <summary>Height the text needs at this width, cached (the same rows are measured every frame).</summary>
        public static float Height(string text, JFont f, float width)
        {
            string key = (int)f + "|" + Size(f) + "|" + (int)width + "|" + text;
            float h;
            if (heights.TryGetValue(key, out h))
                return h;
            // Reason: a chapter of two thousand events measures three texts a row; a smaller cache emptied itself
            // half way and the whole chapter was measured again each time the book opened.
            if (heights.Count > 16000)
                heights.Clear();
            h = Style(f, Ink).CalcHeight(new GUIContent(text), width);
            heights[key] = h;
            return h;
        }

        public static float Width(string text, JFont f)
        {
            return Style(f, Ink).CalcSize(new GUIContent(text)).x;
        }

        static readonly Dictionary<string, string> fits = new Dictionary<string, string>();

        /// <summary>
        /// The text cut to at most this many lines at this width, ending in "..." when it was cut (at a word where
        /// it can). Reason: a list row that grows with its text shows four rows a page; rows of a known height
        /// show many, and the whole text is one click away.
        /// </summary>
        public static string Fit(string text, JFont f, float width, int lines)
        {
            if (string.IsNullOrEmpty(text) || width <= 0f)
                return text ?? "";
            GUIStyle style = Style(f, Ink);
            // Reason: the height of N lines is measured on N real lines - N times one line's height came out
            // too small, and a two-line title was cut to one.
            float max = Height(lines <= 1 ? "Ag" : lines == 2 ? "Ag\nAg" : "Ag\nAg\nAg", f, 10000f) + 1f;
            if (Height(text, f, width) <= max)
                return text;
            string key = (int)f + "|" + Size(f) + "|" + (int)width + "|" + lines + "|" + text;
            string cut;
            if (fits.TryGetValue(key, out cut))
                return cut;
            if (fits.Count > 8000)
                fits.Clear();
            int lo = 1, hi = text.Length - 1;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (style.CalcHeight(new GUIContent(text.Substring(0, mid).TrimEnd() + "..."), width) <= max) lo = mid;
                else hi = mid - 1;
            }
            int space = text.LastIndexOf(' ', lo);
            cut = text.Substring(0, space > lo * 2 / 3 ? space : lo).TrimEnd(' ', ',', ';', ':', '-') + "...";
            fits[key] = cut;
            return cut;
        }

        /// <summary>Starts a clipped area; drawing stays in screen coordinates.</summary>
        public static void Clip(Rect r)
        {
            origins.Push(origin);
            GUI.BeginGroup(Local(r));
            origin = r.position;
        }

        public static void EndClip()
        {
            GUI.EndGroup();
            origin = origins.Count > 0 ? origins.Pop() : Vector2.zero;
        }

        public static Rect Local(Rect r)
        {
            return new Rect(r.x - origin.x, r.y - origin.y, r.width, r.height);
        }

        public static void Fill(Rect r, Color c)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(Local(r), white);
            GUI.color = old;
        }

        public static void Outline(Rect r, Color c, float w)
        {
            Fill(new Rect(r.x, r.y, r.width, w), c);
            Fill(new Rect(r.x, r.yMax - w, r.width, w), c);
            Fill(new Rect(r.x, r.y, w, r.height), c);
            Fill(new Rect(r.xMax - w, r.y, w, r.height), c);
        }

        public static void Parchment(Rect r) { Stretch(r, parchment); }
        public static void Leather(Rect r) { Stretch(r, leather); }

        static void Stretch(Rect r, Texture2D t)
        {
            GUI.DrawTexture(Local(r), t, ScaleMode.StretchToFill);
        }

        /// <summary>The thin stone frame around the whole book, with a gold inner line.</summary>
        public static void Frame(Rect outer, float b)
        {
            Rect l = Local(outer);
            GUI.DrawTextureWithTexCoords(l, stone, new Rect(0, 0, l.width / 128f, l.height / 128f));
            Outline(outer, new Color(0f, 0f, 0f, 0.6f), Mathf.Max(1f, S(2)));
            Outline(new Rect(outer.x + b - S(2), outer.y + b - S(2), outer.width - 2 * b + S(4), outer.height - 2 * b + S(4)), GoldDim, Mathf.Max(1f, S(2)));
        }

        public static void Text(Rect r, string text, JFont f, Color c)
        {
            Text(r, text, f, c, TextAnchor.UpperLeft);
        }

        public static void Text(Rect r, string text, JFont f, Color c, TextAnchor align)
        {
            GUI.Label(Local(r), text, Style(f, c, align));
        }

        public static void Icon(Rect r, JCat cat, Color tint)
        {
            // Reason: Townsfolk has no picture of its own; the People icon is the one of a person.
            int i = cat == JCat.Townsfolk ? (int)JCat.People : (int)cat;
            if (icons == null || i < 0 || i >= icons.Length)
                return;
            Color old = GUI.color;
            GUI.color = tint;
            GUI.DrawTexture(Local(r), icons[i], ScaleMode.ScaleToFit, true);
            GUI.color = old;
        }

        public static Color StatusColor(JStatus s)
        {
            switch (s)
            {
                case JStatus.Urgent: return new Color(0.62f, 0.15f, 0.09f);
                case JStatus.Waiting: return new Color(0.58f, 0.4f, 0.06f);
                case JStatus.Reported: return new Color(0.2f, 0.32f, 0.52f);
                case JStatus.Disputed: return new Color(0.55f, 0.28f, 0.08f);
                case JStatus.Confirmed: return new Color(0.2f, 0.4f, 0.24f);
                case JStatus.Done: return new Color(0.28f, 0.38f, 0.22f);
                case JStatus.Failed: return new Color(0.5f, 0.14f, 0.1f);
                case JStatus.Cancelled: return new Color(0.38f, 0.36f, 0.34f);
                case JStatus.Info: return new Color(0.42f, 0.31f, 0.18f);
                default: return new Color(0.22f, 0.42f, 0.18f);
            }
        }

        static string Glyph(JStatus s)
        {
            switch (s)
            {
                case JStatus.Urgent: return "! ";
                case JStatus.Waiting: return "\u231B ";
                case JStatus.Reported: return "? ";
                case JStatus.Disputed: return "\u26A0 ";
                case JStatus.Done: return "\u2714 ";
                case JStatus.Failed: return "\u2718 ";
                case JStatus.Cancelled: return "\u2013 ";
                default: return "";
            }
        }

        /// <summary>A coloured pill with the status word (colour is never the only sign). Returns its width.</summary>
        public static float Pill(float x, float y, JEntry e)
        {
            string label = Glyph(e.Status) + NpcJournalText.Label(e);
            float w = Width(label, JFont.Small) + S(14), h = Size(JFont.Small) + S(8);
            Rect r = new Rect(x, y, w, h);
            Fill(r, StatusColor(e.Status));
            Text(new Rect(r.x, r.y + S(3), r.width, r.height), label, JFont.Small, new Color(0.98f, 0.95f, 0.88f), TextAnchor.UpperCenter);
            return w;
        }

        public static float PillHeight { get { return Size(JFont.Small) + S(8); } }

        /// <summary>A verified objective: ticked, crossed, the next one (arrow) or still to do. Never clickable.</summary>
        public static void Check(Rect box, JStep st)
        {
            Outline(box, InkSoft, Mathf.Max(1f, S(2)));
            string mark = st == JStep.Done ? "\u2714" : st == JStep.Failed ? "\u2718" : st == JStep.Now ? "\u25B6" : "";
            if (mark.Length > 0)
                Text(new Rect(box.x, box.y - S(1), box.width, box.height), mark, JFont.Small, st == JStep.Failed ? StatusColor(JStatus.Failed) : st == JStep.Now ? StatusColor(JStatus.Waiting) : StatusColor(JStatus.Done), TextAnchor.MiddleCenter);
        }

        /// <summary>A slim scroll bar at the right edge of an area.</summary>
        public static void Bar(Rect area, float scroll, float content)
        {
            if (content <= area.height)
                return;
            float w = Mathf.Max(4f, S(6));
            Rect track = new Rect(area.xMax - w, area.y + S(4), w, area.height - S(8));
            Fill(track, new Color(0.16f, 0.11f, 0.07f, 0.12f));
            float h = Mathf.Max(S(30), track.height * area.height / content);
            float y = track.y + (track.height - h) * Mathf.Clamp01(scroll / (content - area.height));
            Fill(new Rect(track.x, y, w, h), new Color(0.16f, 0.11f, 0.07f, 0.5f));
        }
    }
}
