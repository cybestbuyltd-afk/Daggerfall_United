// Project:         Daggerfall United
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Look of the New Classic UI: pictures, colours, lettering and frame painting.

using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game.VR;

namespace DaggerfallWorkshop.Game.UserInterface
{
    /// <summary>
    /// Shared look of the New Classic UI (slate panels, brass borders, ivory lettering, burgundy selections).
    /// Reason: the HUD and every redrawn window are separate classes; one place for pictures, colours, sizes and
    /// frame painting keeps them looking like one set.
    /// </summary>
    public static class RetroUI
    {
        /// <summary>Size of the design pictures every layout was measured on.</summary>
        public const float RefWidth = 1672f;
        public const float RefHeight = 941f;

        /// <summary>Size of the panel a New Classic window lays itself out on (same height as the game's own 320x200).</summary>
        public const float NativeHeight = 200f;
        public const float NativeWidth = RefWidth * NativeHeight / RefHeight;

        /// <summary>Panel units per pixel of a design picture.</summary>
        public const float Unit = NativeHeight / RefHeight;

        public static readonly Color Ivory = new Color32(0xF5, 0xE5, 0xC5, 255);
        public static readonly Color Brass = new Color32(0xE2, 0xB2, 0x5A, 255);
        public static readonly Color Dim = new Color32(0x9A, 0x93, 0x8C, 255);
        public static readonly Color Ink = new Color32(0x2A, 0x1C, 0x12, 255);
        public static readonly Color Shadow = new Color32(0x08, 0x08, 0x0C, 230);
        public static readonly Color Slate = new Color32(0x1B, 0x20, 0x2B, 255);
        public static readonly Color Burgundy = new Color32(0x5E, 0x1B, 0x22, 255);

        static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        static readonly GUIStyle style = new GUIStyle();
        static Font regular, bold, osFace;
        static Texture2D white;

        /// <summary>The New Classic UI is switched on.</summary>
        public static bool Enabled { get { return DaggerfallUnity.Settings.NewClassicUI && !ForceOff; } }

        /// <summary>Switches the look off for this run only, without touching the saved setting (test runs).</summary>
        public static bool ForceOff;

        /// <summary>Windows (character sheet, inventory, spellbook, pause) are drawn in the new look.</summary>
        public static bool Windows { get { return Enabled && DaggerfallUnity.Settings.NewClassicWindows; } }

        /// <summary>
        /// The screen while playing is drawn in the new look.
        /// Reason: a headset has its own display for health and compass, so this is for a monitor only.
        /// </summary>
        public static bool Hud { get { return Enabled && DaggerfallUnity.Settings.NewClassicHUD && !VRSession.IsActive; } }

        /// <summary>A picture of the set by file name ("ButtonNormal", "Window"); null when it is missing.</summary>
        public static Texture2D Tex(string name)
        {
            Texture2D texture;
            if (!textures.TryGetValue(name, out texture) || texture == null)
            {
                texture = Resources.Load<Texture2D>("RetroUI/" + name);
                if (texture != null)
                {
                    // Reason: small frame art must stay crisp; large paintings are shown smaller than they are and must not shimmer
                    texture.filterMode = texture.width > 256 ? FilterMode.Bilinear : FilterMode.Point;
                    texture.wrapMode = TextureWrapMode.Clamp;
                }
                textures[name] = texture;
            }
            return texture;
        }

        /// <summary>A word or line of the New Classic UI in the player's language (table "RetroUI").</summary>
        public static string T(string key)
        {
            return TextManager.Instance.HasText("RetroUI", key) ? TextManager.Instance.GetText("RetroUI", key) : key;
        }

        /// <summary>
        /// Gives a small stone menu the New Classic look: the slate frame in place of its picture and a word on
        /// each button (given as button, word, button, word ...; a missing button is skipped).
        /// False, and nothing done, while the windows of the look are off.
        /// </summary>
        public static bool DressMenu(Panel panel, params object[] buttonsAndWords)
        {
            if (!Windows)
                return false;
            panel.BackgroundTexture = null;
            panel.RetroSkin = "Window";
            for (int i = 0; i + 1 < buttonsAndWords.Length; i += 2)
            {
                Button button = buttonsAndWords[i] as Button;
                if (button == null)
                    continue;
                button.RetroText = buttonsAndWords[i + 1] as string ?? "";
                // Reason: the stone look greys an option out with a picture laid on its button
                if (button.BackgroundTexture != null)
                {
                    button.BackgroundTexture = null;
                    button.RetroDim = true;
                }
            }
            return true;
        }

        /// <summary>A rectangle given in pixels of a design picture, as panel units.</summary>
        public static Rect R(float x, float y, float width, float height)
        {
            return new Rect(x * Unit, y * Unit, width * Unit, height * Unit);
        }

        /// <summary>How many pixels of a design picture one pixel of frame art covers there (its frames are that heavy).</summary>
        public const float ArtScale = 1.75f;

        /// <summary>Screen pixels one pixel of frame art is drawn with: a whole number, so frames stay even.</summary>
        public static float Pixel(float localScale)
        {
            return Mathf.Max(1f, Mathf.Round(localScale * Unit * ArtScale));
        }

        /// <summary>Fills a screen rectangle with one colour.</summary>
        public static void Fill(Rect rect, Color color)
        {
            if (rect.width <= 0 || rect.height <= 0)
                return;
            if (white == null)
            {
                white = new Texture2D(1, 1);
                white.SetPixel(0, 0, Color.white);
                white.Apply(false, true);
            }
            DaggerfallUI.DrawTexture(rect, white, ScaleMode.StretchToFill, true, color);
        }

        /// <summary>
        /// Paints a frame picture into a screen rectangle: corners at their own size, edges stretched one way,
        /// the middle filled. <paramref name="border"/> is the width of the frame in the picture, in its pixels.
        /// </summary>
        public static void Draw9(Rect rect, Texture2D texture, float pixel, int border = 8, bool fillCentre = true)
        {
            if (texture == null || rect.width <= 0 || rect.height <= 0)
                return;
            rect = Snap(rect);
            float b = border * pixel;
            // Reason: a rectangle smaller than two corners would draw them over each other
            b = Mathf.Floor(Mathf.Min(b, rect.width * 0.5f, rect.height * 0.5f));
            float u = (float)border / texture.width, v = (float)border / texture.height;

            float[] xs = { rect.x, rect.x + b, rect.xMax - b, rect.xMax };
            float[] ys = { rect.y, rect.y + b, rect.yMax - b, rect.yMax };
            float[] us = { 0, u, 1 - u, 1 };
            // Texture rows count from the bottom, screen rows from the top
            float[] vs = { 1, 1 - v, v, 0 };
            for (int row = 0; row < 3; row++)
            {
                for (int col = 0; col < 3; col++)
                {
                    if (row == 1 && col == 1 && !fillCentre)
                        continue;
                    Rect dst = new Rect(xs[col], ys[row], xs[col + 1] - xs[col], ys[row + 1] - ys[row]);
                    if (dst.width <= 0 || dst.height <= 0)
                        continue;
                    Rect src = new Rect(us[col], vs[row + 1], us[col + 1] - us[col], vs[row] - vs[row + 1]);
                    DaggerfallUI.DrawTextureWithTexCoords(dst, texture, src, true);
                }
            }
        }

        /// <summary>Draws a picture into a screen rectangle, keeping its shape and cutting what does not fit.</summary>
        public static void DrawCover(Rect rect, Texture2D texture, float focusY = 0.5f)
        {
            if (texture == null || rect.width <= 0 || rect.height <= 0)
                return;
            float want = rect.width / rect.height;
            float have = (float)texture.width / texture.height;
            Rect src = new Rect(0, 0, 1, 1);
            if (have > want)
            {
                src.width = want / have;
                src.x = (1 - src.width) * 0.5f;
            }
            else
            {
                src.height = have / want;
                src.y = (1 - src.height) * (1 - focusY);
            }
            DaggerfallUI.DrawTextureWithTexCoords(rect, texture, src, true);
        }

        /// <summary>
        /// Writes text into a screen rectangle in the set's serif lettering. <paramref name="size"/> is the
        /// height of the lettering in screen pixels.
        /// Reason: the game's own pixel fonts do not match the look; this draws real letters at any size.
        /// </summary>
        public static void Text(Rect rect, string text, float size, Color color, TextAnchor anchor = TextAnchor.MiddleCenter,
            bool heavy = true, bool shadow = true, bool wrap = false)
        {
            if (string.IsNullOrEmpty(text) || Event.current == null || Event.current.type != EventType.Repaint)
                return;
            UseFont(heavy);
            style.fontSize = Mathf.Max(6, Mathf.RoundToInt(size));
            style.alignment = anchor;
            style.wordWrap = wrap;
            style.clipping = TextClipping.Overflow;
            style.richText = false;
            if (shadow)
            {
                float d = Mathf.Max(1f, Mathf.Round(size / 14f));
                style.normal.textColor = Shadow;
                GUI.Label(new Rect(rect.x + d, rect.y + d, rect.width, rect.height), text, style);
            }
            style.normal.textColor = color;
            GUI.Label(rect, text, style);
        }

        // Picks the lettering for the next piece of text.
        // Reason: the design is lettered in an old-style book face. Windows carries one (Palatino Linotype) that
        // may be used but not handed out with the game, so it is taken from the computer when it is there and
        // the serif that ships with the game is used when it is not.
        static void UseFont(bool heavy)
        {
            if (bold == null)
            {
                string[] wanted = { "Palatino Linotype", "Book Antiqua" };
                List<string> installed = new List<string>(Font.GetOSInstalledFontNames());
                foreach (string name in wanted)
                {
                    if (!installed.Contains(name))
                        continue;
                    osFace = Font.CreateDynamicFontFromOSFont(name, 32);
                    break;
                }
                bold = osFace != null ? osFace : Resources.Load<Font>("RetroUI/Fonts/DejaVuSerif-Bold");
                regular = osFace != null ? osFace : Resources.Load<Font>("RetroUI/Fonts/DejaVuSerif");
            }
            style.font = heavy ? bold : regular;
            // Reason: one file of the computer's face holds every weight; the shipped serif has a file for each
            style.fontStyle = (osFace != null && heavy) ? FontStyle.Bold : FontStyle.Normal;
        }

        /// <summary>Width on screen of a line of text at a lettering height.</summary>
        public static float TextWidth(string text, float size, bool heavy = true)
        {
            if (string.IsNullOrEmpty(text))
                return 0;
            UseFont(heavy);
            style.fontSize = Mathf.Max(6, Mathf.RoundToInt(size));
            style.wordWrap = false;
            return style.CalcSize(new GUIContent(text)).x;
        }

        /// <summary>Height on screen of text wrapped into a width at a lettering height.</summary>
        public static float TextHeight(string text, float size, float width, bool heavy = true)
        {
            if (string.IsNullOrEmpty(text))
                return 0;
            TextWidth("x", size, heavy);
            style.wordWrap = true;
            return style.CalcHeight(new GUIContent(text), width);
        }

        /// <summary>
        /// Room on screen that wrapped text takes when blocks of it stand under each other: its number of lines
        /// times the step from one line to the next.
        /// Reason: the measured height of a text is less than that (it ends at the last line's letters), so
        /// blocks stacked by it ran into each other.
        /// </summary>
        public static float BlockHeight(string text, float size, float width, bool heavy = true)
        {
            if (string.IsNullOrEmpty(text))
                return 0;
            float one = TextHeight("X", size, width, heavy);
            float step = TextHeight("X\nX", size, width, heavy) - one;
            if (step <= 0)
                return TextHeight(text, size, width, heavy);
            int lines = Mathf.Max(1, Mathf.RoundToInt((TextHeight(text, size, width, heavy) - one) / step) + 1);
            return lines * step;
        }

        /// <summary>
        /// A thin brass rule with a small diamond in the middle (the divider under a title).
        /// </summary>
        public static void Rule(Rect rect, float pixel, bool diamond = true)
        {
            float y = Mathf.Round(rect.center.y);
            Fill(new Rect(rect.x, y, rect.width, pixel), new Color32(0x8A, 0x6A, 0x34, 255));
            if (!diamond)
                return;
            Texture2D mark = Tex("Focus");
            if (mark == null)
                return;
            float side = mark.width * pixel;
            DaggerfallUI.DrawTexture(new Rect(Mathf.Round(rect.center.x - side * 0.5f), Mathf.Round(y - side * 0.5f + pixel * 0.5f), side, side), mark, ScaleMode.StretchToFill, true);
        }

        static Rect Snap(Rect rect)
        {
            float x = Mathf.Round(rect.x), y = Mathf.Round(rect.y);
            return new Rect(x, y, Mathf.Round(rect.xMax) - x, Mathf.Round(rect.yMax) - y);
        }
    }
}
