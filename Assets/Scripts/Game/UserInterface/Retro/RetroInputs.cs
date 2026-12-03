// Project:         Daggerfall United
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Slider, toggle and divider of the New Classic UI.

using System;
using UnityEngine;

namespace DaggerfallWorkshop.Game.UserInterface
{
    /// <summary>A brass rule with a small diamond in its middle.</summary>
    public class RetroRule : BaseScreenComponent
    {
        readonly bool diamond;

        public RetroRule(Rect rect, bool diamond = true)
        {
            Position = rect.position;
            Size = rect.size;
            this.diamond = diamond;
        }

        public override void Draw()
        {
            if (!Enabled)
                return;
            base.Draw();
            RetroUI.Rule(Rectangle, RetroUI.Pixel(LocalScale.y), diamond);
        }
    }

    /// <summary>
    /// A straight brass line of a table or divider, drawn on whole screen pixels and never thinner than one.
    /// Reason: a plain coloured panel this thin falls between pixels and is not drawn at all.
    /// </summary>
    public class RetroLine : BaseScreenComponent
    {
        public Color Color = new Color32(0x8A, 0x6A, 0x34, 255);

        public RetroLine(Rect rect)
        {
            Position = rect.position;
            Size = rect.size;
        }

        public override void Draw()
        {
            if (!Enabled)
                return;
            base.Draw();
            Rect rect = Rectangle;
            float x = Mathf.Round(rect.x), y = Mathf.Round(rect.y);
            RetroUI.Fill(new Rect(x, y, Mathf.Max(1f, Mathf.Round(rect.width)), Mathf.Max(1f, Mathf.Round(rect.height))), Color);
        }
    }

    /// <summary>
    /// A gauge the player sets by clicking or dragging along it.
    /// </summary>
    public class RetroSlider : Button
    {
        /// <summary>How full, 0 to 1.</summary>
        public float Amount;
        /// <summary>Number of steps the gauge snaps to; 0 for a smooth one.</summary>
        public int Steps;
        public event Action<float> OnChange;

        bool dragging;

        public RetroSlider(Rect rect)
        {
            Position = rect.position;
            Size = rect.size;
            OnMouseDown += (sender, position) => { dragging = true; Set(position.x); };
            OnMouseClick += (sender, position) => Set(position.x);
        }

        public override void Update()
        {
            base.Update();
            // Reason: a drag is followed while the button stays down, also when the pointer leaves the gauge
            if (!dragging)
                return;
            if (!Input.GetMouseButton(0))
            {
                dragging = false;
                return;
            }
            Rect rect = Rectangle;
            if (rect.width > 0 && LocalScale.x > 0)
                Set((MousePosition.x - rect.x) / LocalScale.x);
        }

        void Set(float x)
        {
            float amount = Size.x > 0 ? Mathf.Clamp01(x / Size.x) : 0;
            // Reason: makes it easy to reach the very ends
            if (amount > 0.985f)
                amount = 1;
            else if (amount < 0.015f)
                amount = 0;
            if (Steps > 0)
                amount = Mathf.Round(amount * Steps) / Steps;
            if (Mathf.Approximately(amount, Amount))
                return;
            Amount = amount;
            if (OnChange != null)
                OnChange(amount);
        }

        public override void Draw()
        {
            if (!Enabled)
                return;
            RetroMeter.Paint(Rectangle, "HealthFill", Amount, false, RetroUI.Pixel(LocalScale.y));
            base.Draw();
        }
    }

    /// <summary>A word with a small box after it that is filled while the option is on.</summary>
    public class RetroToggle : Button
    {
        public string Text;
        public bool IsOn;
        public float FontSize = 36f;

        public RetroToggle(string text, Rect rect)
        {
            Text = text;
            Position = rect.position;
            Size = rect.size;
        }

        public override void Draw()
        {
            if (!Enabled)
                return;
            base.Draw();
            Rect rect = Rectangle;
            float unit = RetroUI.Unit * LocalScale.y;
            float pixel = RetroUI.Pixel(LocalScale.y);
            float side = Mathf.Round(36 * unit);
            float gap = 22 * unit;
            float width = RetroUI.TextWidth(Text, FontSize * unit);
            float x = Mathf.Round(rect.center.x - (width + gap + side) * 0.5f);
            RetroUI.Text(new Rect(x, rect.y, width, rect.height), Text, FontSize * unit, MouseOverComponent ? Color.white : RetroUI.Ivory, TextAnchor.MiddleLeft);
            Rect box = new Rect(Mathf.Round(x + width + gap), Mathf.Round(rect.center.y - side * 0.5f), side, side);
            RetroUI.Draw9(box, RetroUI.Tex("ToggleOff"), pixel, 3);
            if (IsOn)
            {
                float inset = 4 * pixel;
                RetroUI.Fill(new Rect(box.x + inset, box.y + inset, box.width - inset * 2, box.height - inset * 2), new Color32(0xA8, 0x1E, 0x28, 255));
            }
        }
    }
}
