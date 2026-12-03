// Project:         Daggerfall United
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Building blocks of the New Classic UI: framed panel, lettering, button and meter.

using UnityEngine;

namespace DaggerfallWorkshop.Game.UserInterface
{
    /// <summary>A panel with one of the set's frame pictures behind its content.</summary>
    public class RetroPanel : Panel
    {
        /// <summary>Name of the frame picture ("Window", "Inset", "TitlePlaque" ...).</summary>
        public string Skin;
        public int Border = 8;
        /// <summary>False keeps the middle of the frame open (a picture frame).</summary>
        public bool FillCentre = true;

        public RetroPanel(string skin, Rect rect)
        {
            Skin = skin;
            Position = rect.position;
            Size = rect.size;
        }

        public override void Draw()
        {
            if (!Enabled)
                return;
            RetroUI.Draw9(Rectangle, RetroUI.Tex(Skin), RetroUI.Pixel(LocalScale.y), Border, FillCentre);
            base.Draw();
        }
    }

    /// <summary>A line (or wrapped block) of the set's serif lettering.</summary>
    public class RetroLabel : BaseScreenComponent
    {
        public string Text;
        /// <summary>Height of the lettering in pixels of a design picture.</summary>
        public float FontSize = 30f;
        public Color Color = RetroUI.Ivory;
        public TextAnchor Anchor = TextAnchor.MiddleLeft;
        public bool Heavy = true;
        public bool Shadow = true;
        public bool Wrap;

        public RetroLabel(string text, Rect rect, float fontSize = 30f, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            Text = text;
            Position = rect.position;
            Size = rect.size;
            FontSize = fontSize;
            Anchor = anchor;
        }

        public override void Draw()
        {
            if (!Enabled)
                return;
            base.Draw();
            RetroUI.Text(Rectangle, Text, FontSize * RetroUI.Unit * LocalScale.y, Color, Anchor, Heavy, Shadow, Wrap);
        }
    }

    /// <summary>
    /// A button, tab, list row or slot of the set: its frame follows the pointer, and it can stay selected.
    /// Reason: built on <see cref="Button"/> so the game's own hotkeys and click handling keep working.
    /// </summary>
    public class RetroButton : Button
    {
        /// <summary>Start of the picture names: "Button", "Tab", "ListRow" or "Slot".</summary>
        public string Kind = "Button";
        public string Text;
        public float FontSize = 30f;
        public TextAnchor Anchor = TextAnchor.MiddleCenter;
        /// <summary>Stays drawn as chosen (a tab, a row, the main action).</summary>
        public bool Selected;
        /// <summary>Drawn greyed and not clickable.</summary>
        public bool Disabled;
        /// <summary>Small picture left of the text; null for none.</summary>
        public Texture2D Icon;
        /// <summary>Height of the picture in design pixels; 0 lets the button's height decide.</summary>
        public float IconSize;
        /// <summary>Space in design pixels between the frame and the text when it is not centred.</summary>
        public float Padding = 18f;
        /// <summary>No frame of its own: a cell of a bar or table that only lights up under the pointer.</summary>
        public bool Frameless;
        /// <summary>Colour behind a frameless cell (a table heading); clear for none.</summary>
        public Color Fill = Color.clear;
        public Color TextColor = RetroUI.Ivory;

        public RetroButton(string kind, string text, Rect rect, float fontSize = 30f)
        {
            Kind = kind;
            Text = text;
            Position = rect.position;
            Size = rect.size;
            FontSize = fontSize;
        }

        public override void Draw()
        {
            if (!Enabled)
                return;
            bool over = MouseOverComponent && !Disabled;
            string state = Disabled ? "Disabled" : Selected ? "Selected" : (over && Input.GetMouseButton(0)) ? "Pressed" : over ? "Hover" : "Normal";
            Rect rect = Rectangle;
            float pixel = RetroUI.Pixel(LocalScale.y);
            if (!Frameless)
                RetroUI.Draw9(rect, RetroUI.Tex(Kind + state), pixel);
            else
            {
                RetroUI.Fill(rect, Fill);
                if (Selected)
                    RetroUI.Fill(rect, RetroUI.Burgundy);
                if (over)
                    RetroUI.Fill(rect, new Color(1f, 0.85f, 0.55f, Input.GetMouseButton(0) ? 0.20f : 0.10f));
            }
            base.Draw();

            float unit = RetroUI.Unit * LocalScale.y;
            float pad = Padding * unit;
            Rect text = new Rect(rect.x + pad, rect.y, rect.width - pad * 2, rect.height);
            if (Icon != null)
            {
                float side = IconSize > 0 ? IconSize * unit : Mathf.Min(rect.height - 6 * pixel, Icon.height * pixel * 2f);
                float total = side + 12 * unit + RetroUI.TextWidth(Text, FontSize * unit);
                float x = Anchor == TextAnchor.MiddleCenter ? rect.center.x - total * 0.5f : rect.x + pad;
                DaggerfallUI.DrawTexture(new Rect(Mathf.Round(x), Mathf.Round(rect.center.y - side * 0.5f), side, side), Icon, ScaleMode.ScaleToFit, true);
                text = new Rect(x + side + 12 * unit, rect.y, rect.xMax - (x + side + 12 * unit), rect.height);
                RetroUI.Text(text, Text, FontSize * unit, Disabled ? RetroUI.Dim : TextColor, TextAnchor.MiddleLeft);
                return;
            }
            RetroUI.Text(text, Text, FontSize * unit, Disabled ? RetroUI.Dim : TextColor, Anchor);
        }
    }

    /// <summary>A gauge: a framed track with a coloured fill, lying or standing.</summary>
    public class RetroMeter : BaseScreenComponent
    {
        /// <summary>Name of the fill picture ("HealthFill", "FatigueFill", "MagickaFill", "ProgressFill").</summary>
        public string Fill;
        /// <summary>How full, 0 to 1.</summary>
        public float Amount;
        public bool Vertical;
        /// <summary>Text drawn over the gauge ("2/7"); null for none.</summary>
        public string Text;
        public float FontSize = 20f;

        public RetroMeter(string fill, Rect rect, bool vertical = false)
        {
            Fill = fill;
            Position = rect.position;
            Size = rect.size;
            Vertical = vertical;
        }

        public override void Draw()
        {
            if (!Enabled)
                return;
            base.Draw();
            // Reason: a gauge is a fine thing; its frame is drawn one step lighter than a panel's
            Paint(Rectangle, Fill, Amount, Vertical, Mathf.Max(1f, RetroUI.Pixel(LocalScale.y) - 1f));
            if (!string.IsNullOrEmpty(Text))
                RetroUI.Text(Rectangle, Text, FontSize * RetroUI.Unit * LocalScale.y, RetroUI.Ivory);
        }

        /// <summary>Paints a gauge into a screen rectangle; the fill is cut to the amount, the frame is whole.</summary>
        public static void Paint(Rect rect, string fill, float amount, bool vertical, float pixel)
        {
            const int border = 4;
            amount = float.IsNaN(amount) ? 0 : Mathf.Clamp01(amount);
            RetroUI.Draw9(rect, RetroUI.Tex(vertical ? "VerticalTrack" : "Track"), pixel, border);
            Texture2D texture = RetroUI.Tex(fill);
            if (texture == null || amount <= 0)
                return;
            float inset = (border - 1) * pixel;
            Rect inner = new Rect(rect.x + inset, rect.y + inset, rect.width - inset * 2, rect.height - inset * 2);
            if (vertical)
            {
                // Reason: the fill pictures lie on their side; standing gauges are filled with their middle colour band
                float height = Mathf.Round(inner.height * amount);
                Rect dst = new Rect(inner.x, inner.yMax - height, inner.width, height);
                DaggerfallUI.DrawTextureWithTexCoords(dst, texture, new Rect(0.45f, 0, 0.1f, 1), true);
                // A lit edge on the left and a shaded one on the right give the tube its roundness
                RetroUI.Fill(new Rect(dst.x, dst.y, Mathf.Max(1, pixel), dst.height), new Color(1, 1, 1, 0.28f));
                RetroUI.Fill(new Rect(dst.xMax - Mathf.Max(1, pixel), dst.y, Mathf.Max(1, pixel), dst.height), new Color(0, 0, 0, 0.35f));
            }
            else
            {
                Rect dst = new Rect(inner.x, inner.y, Mathf.Round(inner.width * amount), inner.height);
                DaggerfallUI.DrawTextureWithTexCoords(dst, texture, new Rect(0.2f, 0, 0.6f, 1), true);
            }
        }
    }
}
