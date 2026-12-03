// NPC Minds - the drawn parts of the new talk screen. It wears the New Classic look of the game's own windows:
// the frames, buttons and serif lettering come from that set (RetroUI); the small pictures on the cards (mood,
// bond, place, arrow, diamond) are made here from a few rows of characters, in the set's brass.
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterface;

namespace NpcMinds
{
    /// <summary>A framed box of the New Classic set (slate ground, brass frame). Place() moves and resizes it.</summary>
    public class TalkFrame
    {
        public readonly Panel Body;

        /// <summary>"Window" is the heavy frame of a card or the talk box, "Inset" the sunken one of the typing line.</summary>
        public TalkFrame(Panel parent, Rect rect, bool heavy)
        {
            Body = new RetroPanel(heavy ? "Window" : "Inset", rect);
            parent.Components.Add(Body);
        }

        public void Place(Rect r)
        {
            Body.Position = new Vector2(r.x, r.y);
            Body.Size = new Vector2(r.width, r.height);
        }
    }

    /// <summary>A line of the set's serif lettering on the talk screen. Sizes are pixels of the 1672x941 design.</summary>
    public class TalkText : RetroLabel
    {
        string measured;
        float measuredAt, width;

        public TalkText(Vector2 at, Color color, float size, bool centred)
            : base("", new Rect(at.x, at.y, 0, 8), size, centred ? TextAnchor.UpperCenter : TextAnchor.UpperLeft)
        {
            Color = color;
            if (centred)
                HorizontalAlignment = HorizontalAlignment.Center;
        }

        public Color TextColor
        {
            get { return Color; }
            set { Color = value; }
        }

        /// <summary>Width of the words in units of the 320x200 screen (measured again only when they change).</summary>
        public float TextWidth
        {
            get
            {
                float scale = LocalScale.y > 0f ? LocalScale.y : 1f;
                if (Text != measured || scale != measuredAt)
                {
                    measured = Text;
                    measuredAt = scale;
                    width = RetroUI.TextWidth(Text, FontSize * RetroUI.Unit * scale, Heavy) / scale;
                }
                return width;
            }
        }
    }

    public static class NpcTalkArt
    {
        // Reason: the colours of the New Classic set, so the talk screen and the game's windows are one look.
        public static readonly Color Gold = RetroUI.Brass;
        public static readonly Color Bronze = new Color32(0x8A, 0x6A, 0x34, 255);
        public static readonly Color Cream = RetroUI.Ivory;
        public static readonly Color Dim = new Color32(0xB9, 0xA9, 0x8A, 255);
        /// <summary>Lettering heights in pixels of the design: a name or heading, a line of talk, a small note.</summary>
        public const float Big = 33f, Body = 30f, Small = 25f;

        // '#' is gold, '+' bronze, anything else see-through.
        public static readonly string[] Arrow = { "...#...", "...##..", "######.", "#######", "######.", "...##..", "...#..." };
        public static readonly string[] Diamond = { "...#...", "..#+#..", ".#+++#.", "#++#++#", ".#+++#.", "..#+#..", "...#..." };
        public static readonly string[] Mood = { ".######.", "########", "#..##..#", "########", "#.####.#", "##....##", ".######." };
        public static readonly string[] Bond = { ".###.###.", "#...#...#", "#..#.#..#", "#...#...#", ".###.###." };
        public static readonly string[] Tower = { "#.#.#.#.#", "#########", ".#######.", ".##+#+##.", ".#######.", ".###+###.", ".###+###.", "#########" };

        static readonly Dictionary<string[], Texture2D> made = new Dictionary<string[], Texture2D>();

        /// <summary>The picture as a texture with hard pixels (made once).</summary>
        public static Texture2D Picture(string[] rows)
        {
            Texture2D tex;
            if (made.TryGetValue(rows, out tex) && tex != null)
                return tex;
            int w = rows[0].Length, h = rows.Length;
            tex = new Texture2D(w, h, TextureFormat.ARGB32, false);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    char ch = x < rows[y].Length ? rows[y][x] : '.';
                    // Reason: texture row 0 is the bottom of the picture.
                    tex.SetPixel(x, h - 1 - y, ch == '#' ? Gold : ch == '+' ? Bronze : Color.clear);
                }
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.Apply(false);
            made[rows] = tex;
            return tex;
        }

        /// <summary>Puts a picture on a panel; one picture dot is "dot" units of the 320x200 screen.</summary>
        public static Panel Icon(Panel parent, string[] rows, float x, float y, float dot)
        {
            Panel p = DaggerfallUI.AddPanel(new Rect(x, y, rows[0].Length * dot, rows.Length * dot), parent);
            p.BackgroundTexture = Picture(rows);
            return p;
        }

        public static TalkText Label(Vector2 at, Color color, Panel parent, float size = Body)
        {
            TalkText label = new TalkText(at, color, size, false);
            parent.Components.Add(label);
            return label;
        }

        public static TalkText Centered(float y, Color color, Panel parent, float size = Body)
        {
            TalkText label = new TalkText(new Vector2(0, y), color, size, true);
            parent.Components.Add(label);
            return label;
        }

        /// <summary>Breaks words into lines no wider than "width" units of the 320x200 screen at a lettering height.</summary>
        public static List<string> Wrap(string text, float width, float size, float scale)
        {
            List<string> lines = new List<string>();
            if (string.IsNullOrEmpty(text))
                return lines;
            if (scale <= 0f)
                scale = 1f;
            float limit = width * scale, height = size * RetroUI.Unit * scale;
            foreach (string part in text.Replace("\r", "").Split('\n'))
            {
                string line = "";
                foreach (string word in part.Split(' '))
                {
                    if (word.Length == 0)
                        continue;
                    string longer = line.Length == 0 ? word : line + " " + word;
                    if (line.Length > 0 && RetroUI.TextWidth(longer, height) > limit)
                    {
                        lines.Add(line);
                        line = word;
                    }
                    else
                        line = longer;
                }
                if (line.Length > 0)
                    lines.Add(line);
            }
            return lines;
        }

        static Texture2D shade;

        /// <summary>One picture over the whole screen: black at the bottom edge fading out by the middle, and a
        /// lighter dusk at the top edge. Reason: the 320x200 panel is narrower than a wide screen, so strips placed
        /// in it ended in two hard edges left and right.</summary>
        public static Texture2D Shade()
        {
            if (shade != null)
                return shade;
            const int n = 200;
            shade = new Texture2D(1, n, TextureFormat.ARGB32, false);
            for (int y = 0; y < n; y++)
            {
                // Reason: texture row 0 is the bottom of the picture. The lowest strip is the bar under the buttons.
                float v = y / (float)(n - 1), a = 0f;
                if (v < 0.07f)
                    a = 0.96f;
                else if (v < 0.5f)
                    a = 0.8f * Mathf.Sqrt(1f - (v - 0.07f) / 0.43f);
                else if (v > 0.8f)
                    a = 0.5f * ((v - 0.8f) / 0.2f) * ((v - 0.8f) / 0.2f);
                shade.SetPixel(0, y, new Color(0f, 0f, 0f, a));
            }
            shade.wrapMode = TextureWrapMode.Clamp;
            shade.Apply(false);
            return shade;
        }
    }
}
