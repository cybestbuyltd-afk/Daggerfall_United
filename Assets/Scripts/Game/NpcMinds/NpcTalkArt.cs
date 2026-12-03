// NPC Minds - the drawn parts of the new talk screen: framed boxes (a thick gold line, a thin bronze line inside,
// studs in the corners) and small pixel pictures (mood, bond, place, trade, journal, topics, door, arrow, diamond).
// Everything is made in code from a few rows of characters, so the mod ships no picture files.
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterface;

namespace NpcMinds
{
    /// <summary>A dark box with a retro double border. Place() moves and resizes it with its border.</summary>
    public class TalkFrame
    {
        public readonly Panel Body;
        readonly Panel[] lines = new Panel[8], studs = new Panel[4];
        readonly bool inner;

        public TalkFrame(Panel parent, Rect rect, bool innerLine)
        {
            inner = innerLine;
            Body = DaggerfallUI.AddPanel(rect, parent);
            Body.BackgroundColor = NpcTalkArt.Ink;
            for (int i = 0; i < lines.Length; i++)
            {
                lines[i] = DaggerfallUI.AddPanel(new Rect(0, 0, 1, 1), Body);
                lines[i].BackgroundColor = i < 4 ? NpcTalkArt.Line : NpcTalkArt.Bronze;
                lines[i].Enabled = i < 4 || inner;
            }
            for (int i = 0; i < studs.Length; i++)
            {
                studs[i] = DaggerfallUI.AddPanel(new Rect(0, 0, 1, 1), Body);
                studs[i].BackgroundColor = NpcTalkArt.Gold;
                studs[i].Enabled = inner;
            }
            Place(rect);
        }

        public void Place(Rect r)
        {
            Body.Position = new Vector2(r.x, r.y);
            Body.Size = new Vector2(r.width, r.height);
            float w = r.width, h = r.height;
            // Reason: a panel thinner than one unit of the 320x200 screen is not drawn at all.
            const float t = 1f, g = 2.5f, s = 1f, c = 3f;   // outer line, gap to the inner line, inner line, stud
            Set(lines[0], 0, 0, w, t);
            Set(lines[1], 0, h - t, w, t);
            Set(lines[2], 0, 0, t, h);
            Set(lines[3], w - t, 0, t, h);
            Set(lines[4], g, g, w - g * 2, s);
            Set(lines[5], g, h - g - s, w - g * 2, s);
            Set(lines[6], g, g, s, h - g * 2);
            Set(lines[7], w - g - s, g, s, h - g * 2);
            Set(studs[0], 0, 0, c, c);
            Set(studs[1], w - c, 0, c, c);
            Set(studs[2], 0, h - c, c, c);
            Set(studs[3], w - c, h - c, c, c);
        }

        static void Set(Panel p, float x, float y, float w, float h)
        {
            p.Position = new Vector2(x, y);
            p.Size = new Vector2(Mathf.Max(0f, w), Mathf.Max(0f, h));
        }
    }

    public static class NpcTalkArt
    {
        public static readonly Color Gold = new Color(0.97f, 0.8f, 0.42f);
        public static readonly Color Line = new Color(0.78f, 0.58f, 0.24f);
        public static readonly Color Bronze = new Color(0.45f, 0.31f, 0.13f);
        public static readonly Color Cream = new Color(0.93f, 0.9f, 0.82f);
        public static readonly Color Dim = new Color(0.74f, 0.66f, 0.5f);
        public static readonly Color Ink = new Color(0.055f, 0.045f, 0.04f, 0.93f);
        public static readonly Color Wine = new Color(0.36f, 0.07f, 0.08f, 0.95f);

        // '#' is gold, '+' bronze, anything else see-through.
        public static readonly string[] Arrow = { "...#...", "...##..", "######.", "#######", "######.", "...##..", "...#..." };
        public static readonly string[] Diamond = { "...#...", "..#+#..", ".#+++#.", "#++#++#", ".#+++#.", "..#+#..", "...#..." };
        public static readonly string[] Mood = { ".######.", "########", "#..##..#", "########", "#.####.#", "##....##", ".######." };
        public static readonly string[] Bond = { ".###.###.", "#...#...#", "#..#.#..#", "#...#...#", ".###.###." };
        public static readonly string[] Tower = { "#.#.#.#.#", "#########", ".#######.", ".##+#+##.", ".#######.", ".###+###.", ".###+###.", "#########" };
        public static readonly string[] Bag = { "..####..", "...##...", "..####..", ".######.", "###++###", "###++###", "########", ".######." };
        public static readonly string[] Book = { "####.####", "#++#.#++#", "#++#.#++#", "#++#.#++#", "####.####", ".#######." };
        public static readonly string[] Bubble = { ".#######.", "#########", "#+#+#+#+#", "#########", ".#######.", "..##.....", "..#......" };
        public static readonly string[] Door = { "#######", "#+++++#", "#+++++#", "#+++#+#", "#+++++#", "#+++++#", "#######" };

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

        public static TextLabel Label(Vector2 at, Color color, Panel parent)
        {
            TextLabel label = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, at, "", parent);
            label.TextColor = color;
            label.ShadowColor = Color.black;
            label.ShadowPosition = DaggerfallUI.DaggerfallDefaultShadowPos;
            return label;
        }

        public static TextLabel Centered(float y, Color color, Panel parent)
        {
            TextLabel label = Label(new Vector2(0, y), color, parent);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            return label;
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
