// Project:         Daggerfall United
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Framed panel and menu button of the Daggerfall United launcher screens.

using UnityEngine;

namespace DaggerfallWorkshop.Game.UserInterface
{
    /// <summary>A panel with one of the launcher's painted frames behind its content.</summary>
    public class UnitedBox : Panel
    {
        public UnitedTheme.Frames Frame = UnitedTheme.Frames.Window;

        public UnitedBox(UnitedTheme.Frames frame, float x, float y, float width, float height)
        {
            Frame = frame;
            Position = new Vector2(x, y);
            Size = new Vector2(width, height);
        }

        public override void Draw()
        {
            if (!Enabled)
                return;
            UnitedTheme.Paint(Rectangle, LocalScale.x, Frame, false);
            base.Draw();
        }
    }

    /// <summary>
    /// A launcher button: optional picture, text, and a marker while it is the selected entry.
    /// Reason: built on <see cref="Button"/> so the game's own hotkeys and click handling keep working.
    /// </summary>
    public class UnitedButton : Button
    {
        readonly Panel icon = new Panel();
        readonly TextLabel marker;
        bool selected;

        /// <summary>Frame used while not selected (Button, or ButtonSave for the save button).</summary>
        public UnitedTheme.Frames NormalFrame = UnitedTheme.Frames.Button;

        public bool Selected
        {
            get { return selected; }
            set
            {
                selected = value;
                Label.TextColor = selected ? UnitedTheme.Gold : UnitedTheme.Cream;
                marker.Enabled = selected;
            }
        }

        public UnitedButton(string text, string iconName, float x, float y, float width, float height)
        {
            Position = new Vector2(x, y);
            Size = new Vector2(width, height);

            Texture2D picture = UnitedTheme.Icon(iconName);
            if (picture != null)
            {
                float side = Mathf.Min(15f, height - 2f);
                icon.Size = new Vector2(side, side);
                icon.Position = new Vector2(5, (height - side) * 0.5f);
                icon.BackgroundTexture = picture;
                icon.BackgroundTextureLayout = BackgroundLayout.StretchToFill;
                Components.Add(icon);
            }

            Label.TextScale = UnitedTheme.TextSize;
            Label.Text = text;
            Label.TextColor = UnitedTheme.Cream;
            Label.ShadowColor = UnitedTheme.Shadow;
            Label.ShadowPosition = new Vector2(0.5f, 0.5f);
            if (picture != null || iconName == "")
            {
                // Menu entry: text starts after the picture
                Label.HorizontalAlignment = HorizontalAlignment.None;
                Label.Position = new Vector2(picture != null ? 26 : 8, 0);
            }

            marker = UnitedTheme.Label(this, ">", width - 11, 0, UnitedTheme.Gold);
            marker.VerticalAlignment = VerticalAlignment.Middle;
            marker.Enabled = false;
        }

        /// <summary>Changes the height of the button; its picture shrinks with it.</summary>
        public void SetHeight(float height)
        {
            Size = new Vector2(Size.x, height);
            float side = Mathf.Min(15f, height - 2f);
            icon.Size = new Vector2(side, side);
            icon.Position = new Vector2(5, (height - side) * 0.5f);
        }

        public override void Draw()
        {
            if (!Enabled)
                return;
            UnitedTheme.Paint(Rectangle, LocalScale.x, selected ? UnitedTheme.Frames.ButtonSelected : NormalFrame, MouseOverComponent);
            base.Draw();
        }
    }
}
