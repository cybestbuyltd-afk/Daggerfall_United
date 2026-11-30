// Project:         Daggerfall United
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Look of the Daggerfall United start screen and settings: colours, pictures and frame painting.

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DaggerfallWorkshop.Game.UserInterface
{
    /// <summary>
    /// Shared look of the Daggerfall United launcher screens.
    /// Reason: the start menu, the settings window and the add-on pages are separate classes, and one place for
    /// colours, sizes and frame painting keeps them looking like one product.
    /// </summary>
    public static class UnitedTheme
    {
        /// <summary>Design space of the launcher screens (16:9). Windows scale this to fit the screen.</summary>
        public const int Width = 512;
        public const int Height = 288;

        /// <summary>Size of ordinary text. Reason: the game's font is small for this design space at scale 1.</summary>
        public const float TextSize = 1.3f;

        public enum Frames { Window, Content, Button, ButtonSelected, ButtonSave, Slot }

        // Text
        public static readonly Color Gold = new Color32(0xef, 0xcd, 0x90, 255);
        public static readonly Color Cream = new Color32(0xe9, 0xe3, 0xd5, 255);
        public static readonly Color Grey = new Color32(0x9d, 0x96, 0x93, 255);
        public static readonly Color Mint = new Color32(0xac, 0xda, 0xc0, 255);
        public static readonly Color Shadow = new Color32(0x12, 0x0e, 0x16, 255);

        // Surfaces
        public static readonly Color WindowFill = new Color32(0x25, 0x23, 0x2e, 255);
        public static readonly Color ContentFill = new Color32(0x39, 0x36, 0x3d, 255);
        public static readonly Color RowHover = new Color32(0x45, 0x41, 0x4a, 255);
        public static readonly Color Separator = new Color32(0x4c, 0x49, 0x50, 255);
        public static readonly Color GoldLine = new Color32(0x96, 0x85, 0x73, 255);
        public static readonly Color DarkLine = new Color32(0x4a, 0x39, 0x29, 255);

        static readonly Color dark = new Color32(0x14, 0x0e, 0x1c, 255);
        static readonly Color frameGrey = new Color32(0x58, 0x50, 0x5b, 255);
        static readonly Color frameBrown = new Color32(0x2f, 0x24, 0x22, 255);
        static readonly Color contentDark = new Color32(0x1b, 0x18, 0x21, 255);
        static readonly Color contentGrey = new Color32(0x5b, 0x53, 0x5e, 255);

        static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        static Texture2D white;

        public static Texture2D Logo { get { return Load("UnitedLogo"); } }
        public static Texture2D Backdrop { get { return Load("UnitedBackdrop"); } }

        /// <summary>One of the small menu pictures: sword, shield, key, horn, gem, scroll, torch, helm, door.</summary>
        public static Texture2D Icon(string name)
        {
            return string.IsNullOrEmpty(name) ? null : Load("UnitedIcon_" + name);
        }

        static Texture2D Load(string name)
        {
            Texture2D texture;
            if (!textures.TryGetValue(name, out texture) || texture == null)
            {
                texture = Resources.Load<Texture2D>("United/" + name);
                textures[name] = texture;
            }
            return texture;
        }

        /// <summary>
        /// Shows the backdrop picture on a full-screen panel, cut (not stretched) to the shape of the screen.
        /// Call again when the screen size may have changed.
        /// </summary>
        public static void ApplyBackdrop(Panel panel)
        {
            Texture2D texture = Backdrop;
            if (panel == null || texture == null || Screen.height == 0)
                return;
            float screen = (float)Screen.width / Screen.height;
            float picture = (float)texture.width / texture.height;
            Rect crop = new Rect(0, 0, texture.width, texture.height);
            if (screen > picture)
            {
                // Screen is wider than the picture: cut top and bottom
                crop.height = texture.width / screen;
                crop.y = (texture.height - crop.height) * 0.5f;
            }
            else
            {
                crop.width = texture.height * screen;
                crop.x = (texture.width - crop.width) * 0.5f;
            }
            panel.BackgroundColor = Color.black;
            panel.BackgroundTexture = texture;
            panel.BackgroundCroppedRect = crop;
            panel.BackgroundTextureLayout = BackgroundLayout.Cropped;
        }

        /// <summary>
        /// Shows the backdrop behind a window, but only on the start screen.
        /// Reason: windows that also open in a running game (mod list, mod settings) keep the game world behind
        /// them there; on the start screen nothing is behind them but an empty scene.
        /// </summary>
        public static void ApplyBackdropOnStartScreen(Panel panel)
        {
            if (SceneManager.GetActiveScene().buildIndex == Utility.SceneControl.StartupSceneIndex)
                ApplyBackdrop(panel);
        }

        /// <summary>A text label in the launcher's style, added to a panel.</summary>
        public static TextLabel Label(Panel parent, string text, float x, float y, Color color, float scale = 1f)
        {
            TextLabel label = new TextLabel();
            label.Position = new Vector2(x, y);
            label.TextScale = scale * TextSize;
            label.TextColor = color;
            label.ShadowColor = Shadow;
            label.ShadowPosition = new Vector2(0.5f, 0.5f);
            label.Text = text;
            if (parent != null)
                parent.Components.Add(label);
            return label;
        }

        /// <summary>A flat one-colour bar (rule under a title, row separator).</summary>
        public static Panel Line(Panel parent, float x, float y, float width, Color color, float thickness = 0.5f)
        {
            Panel line = new Panel();
            line.Position = new Vector2(x, y);
            line.Size = new Vector2(width, thickness);
            line.BackgroundColor = color;
            parent.Components.Add(line);
            return line;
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
        /// Paints a frame into a screen rectangle. <paramref name="unit"/> is the size on screen of one design pixel;
        /// the frame lines are half of that, so they stay fine at any resolution.
        /// Reason: frames are painted, not pictures, so they stay sharp on any screen and need no art per size.
        /// </summary>
        public static void Paint(Rect rect, float unit, Frames frame, bool hover)
        {
            rect = Snap(rect);
            float m = Mathf.Max(1f, Mathf.Round(unit * 0.5f));
            switch (frame)
            {
                case Frames.Window:
                    Ring(ref rect, m, dark);
                    Ring(ref rect, m * 3, frameGrey);
                    Ring(ref rect, m * 2, frameBrown);
                    Ring(ref rect, m, GoldLine);
                    Ring(ref rect, m, DarkLine);
                    Fill(rect, WindowFill);
                    break;
                case Frames.Content:
                    Ring(ref rect, m * 2, contentDark);
                    Ring(ref rect, m * 3, contentGrey);
                    Ring(ref rect, m * 2, ContentFill);
                    Rect line = rect;
                    Ring(ref rect, m, GoldLine);
                    Fill(rect, ContentFill);
                    Corners(line, m * 3);
                    break;
                case Frames.Button:
                    Raised(rect, m, new Color32(0x12, 0x0f, 0x1a, 255), new Color32(0x62, 0x5e, 0x69, 255),
                        hover ? new Color32(0x45, 0x41, 0x4c, 255) : new Color32(0x36, 0x33, 0x3b, 255), new Color32(0x25, 0x21, 0x2d, 255));
                    break;
                case Frames.ButtonSelected:
                    Raised(rect, m, new Color32(0x1d, 0x0f, 0x1e, 255), new Color32(0x9e, 0x57, 0x5b, 255),
                        hover ? new Color32(0x82, 0x3f, 0x4c, 255) : new Color32(0x73, 0x37, 0x44, 255), new Color32(0x45, 0x21, 0x2e, 255));
                    break;
                case Frames.ButtonSave:
                    Raised(rect, m, new Color32(0x0d, 0x10, 0x17, 255), new Color32(0x4a, 0x6a, 0x69, 255),
                        hover ? new Color32(0x2c, 0x53, 0x53, 255) : new Color32(0x22, 0x42, 0x43, 255), new Color32(0x1a, 0x2f, 0x33, 255));
                    break;
                case Frames.Slot:
                    Ring(ref rect, m, new Color32(0x12, 0x0f, 0x1a, 255));
                    Ring(ref rect, m * 2, new Color32(0x58, 0x53, 0x5d, 255));
                    Fill(rect, new Color32(0x24, 0x21, 0x2a, 255));
                    break;
            }
        }

        // A button: dark edge, a light band on top and left, a shaded band at the bottom
        static void Raised(Rect rect, float m, Color edge, Color light, Color body, Color shade)
        {
            Ring(ref rect, m, edge);
            Fill(rect, light);
            rect.yMin += m * 3;
            rect.xMin += m * 2;
            Fill(rect, body);
            Fill(new Rect(rect.x, rect.yMax - m * 3, rect.width, m * 3), shade);
        }

        // Small gold studs on the four corners of a content frame's gold line
        static void Corners(Rect line, float size)
        {
            float half = Mathf.Floor(size * 0.5f);
            Fill(new Rect(line.xMin - half, line.yMin - half, size, size), GoldLine);
            Fill(new Rect(line.xMax - size + half, line.yMin - half, size, size), GoldLine);
            Fill(new Rect(line.xMin - half, line.yMax - size + half, size, size), GoldLine);
            Fill(new Rect(line.xMax - size + half, line.yMax - size + half, size, size), GoldLine);
        }

        static void Ring(ref Rect rect, float thickness, Color color)
        {
            Fill(rect, color);
            rect = new Rect(rect.x + thickness, rect.y + thickness, rect.width - thickness * 2, rect.height - thickness * 2);
        }

        static Rect Snap(Rect rect)
        {
            float x = Mathf.Round(rect.x), y = Mathf.Round(rect.y);
            return new Rect(x, y, Mathf.Round(rect.xMax) - x, Mathf.Round(rect.yMax) - y);
        }
    }
}
