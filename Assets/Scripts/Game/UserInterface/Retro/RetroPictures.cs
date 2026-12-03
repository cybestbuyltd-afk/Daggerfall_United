// Project:         Daggerfall United
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Pictures of the New Classic UI: a plain picture, a section heading and the framed portrait.

using UnityEngine;

namespace DaggerfallWorkshop.Game.UserInterface
{
    /// <summary>One picture of the set drawn into its rectangle (stretched, or kept in shape).</summary>
    public class RetroImage : BaseScreenComponent
    {
        public Texture2D Picture;
        /// <summary>True keeps the picture's shape inside the rectangle.</summary>
        public bool Fit;
        public Color Tint = Color.white;

        public RetroImage(string name, Rect rect, bool fit = false)
        {
            Picture = RetroUI.Tex(name);
            Position = rect.position;
            Size = rect.size;
            Fit = fit;
        }

        public override void Draw()
        {
            if (!Enabled || Picture == null)
                return;
            base.Draw();
            DaggerfallUI.DrawTexture(Rectangle, Picture, Fit ? ScaleMode.ScaleToFit : ScaleMode.StretchToFill, true, Tint);
        }
    }

    /// <summary>
    /// A section heading: a burgundy plaque with the word on it and a small brass ornament at each side
    /// (it sits on the top edge of the panel it names).
    /// </summary>
    public class RetroHeading : BaseScreenComponent
    {
        public string Text;
        public float FontSize;
        /// <summary>Length in design pixels of the ornament at each side; 0 for none.</summary>
        public float Wings = 46f;

        public RetroHeading(string text, Rect rect, float fontSize = 28f)
        {
            Text = text;
            Position = rect.position;
            Size = rect.size;
            FontSize = fontSize;
        }

        public override void Draw()
        {
            if (!Enabled)
                return;
            base.Draw();
            Rect rect = Rectangle;
            float pixel = RetroUI.Pixel(LocalScale.y);
            float unit = RetroUI.Unit * LocalScale.y;
            if (Wings > 0)
            {
                float wing = Wings * unit;
                RetroUI.Rule(new Rect(rect.x - wing, rect.y, wing, rect.height), pixel);
                RetroUI.Rule(new Rect(rect.xMax, rect.y, wing, rect.height), pixel);
            }
            RetroUI.Draw9(rect, RetroUI.Tex("TitlePlaque"), pixel);
            RetroUI.Text(rect, Spaced(Text), FontSize * unit, RetroUI.Ivory);
        }

        // Reason: the design letters its headings wide apart; a thin space between the letters does that
        static string Spaced(string text)
        {
            if (string.IsNullOrEmpty(text))
                return text;
            System.Text.StringBuilder wide = new System.Text.StringBuilder(text.Length * 2);
            for (int i = 0; i < text.Length; i++)
            {
                wide.Append(text[i]);
                if (i < text.Length - 1 && text[i] != ' ')
                    wide.Append('\u200A');
            }
            return wide.ToString();
        }
    }

    /// <summary>
    /// The player's figure standing in the snowy town, in a brass picture frame.
    /// Reason: the figure is the game's own paper doll (what the player really wears), only the scene is new.
    /// </summary>
    public class RetroPortrait : BaseScreenComponent
    {
        /// <summary>Part of the frame's inner height the figure takes.</summary>
        public float FigureHeight = 0.95f;
        /// <summary>Part of the inner height left under the figure's feet.</summary>
        public float GroundGap = 0.02f;

        public RetroPortrait(Rect rect)
        {
            Position = rect.position;
            Size = rect.size;
        }

        /// <summary>Where the figure is drawn on screen (for clicks on what it wears).</summary>
        public Rect FigureRect
        {
            get
            {
                Rect rect = Rectangle;
                float height = rect.height * FigureHeight;
                float width = height * 110f / 184f;
                return new Rect(Mathf.Round(rect.center.x - width * 0.5f), Mathf.Round(rect.yMax - rect.height * GroundGap - height), Mathf.Round(width), Mathf.Round(height));
            }
        }

        public override void Draw()
        {
            if (!Enabled)
                return;
            base.Draw();
            Rect rect = Rectangle;
            float pixel = RetroUI.Pixel(LocalScale.y);
            float inset = 3 * pixel;
            Rect inner = new Rect(rect.x + inset, rect.y + inset, rect.width - inset * 2, rect.height - inset * 2);
            RetroUI.DrawCover(inner, RetroUI.Tex("WinterTown"), 0.6f);
            Texture2D figure = DaggerfallUI.Instance.PaperDollRenderer.PaperDollTexture;
            if (figure != null)
                DaggerfallUI.DrawTexture(FigureRect, figure, ScaleMode.StretchToFill, true);
            RetroUI.Draw9(rect, RetroUI.Tex("PortraitFrame"), pixel, 8, false);
        }
    }
}
