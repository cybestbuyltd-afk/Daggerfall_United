// Project:         Daggerfall United
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           One line of a Daggerfall United settings page: "label ........ value".

using System;
using UnityEngine;

namespace DaggerfallWorkshop.Game.UserInterface
{
    /// <summary>
    /// A settings line. The value is held by the game's own controls (a <see cref="Checkbox"/> or a
    /// <see cref="HorizontalSlider"/>), which are not drawn: the row shows their state as "On"/"Off" or
    /// "&lt; value &gt;" and changes it when clicked.
    /// Reason: the code that reads and saves settings keeps working on the same controls as before the redesign.
    /// </summary>
    public class UnitedRow : Panel
    {
        public enum Kinds { Section, Toggle, Choice, Action, Info, Control }

        public const float RowHeight = 15f;
        const float pad = 3f;

        public readonly Kinds Kind;

        /// <summary>Explanation shown at the bottom of the window while the mouse is on the row.</summary>
        public string Help;

        /// <summary>How far one click moves a number.</summary>
        public int Step = 1;

        public Checkbox Box { get; private set; }
        public HorizontalSlider Slider { get; private set; }

        readonly TextLabel label;
        TextLabel value;
        TextLabel lower;
        Action action;
        Func<string> valueText;
        string onText = "On", offText = "Off";

        // Hold-to-repeat on a number
        float holdSince = -1, nextRepeat;
        int holdDirection;

        UnitedRow(Kinds kind, string text, float width, float height)
        {
            Kind = kind;
            Size = new Vector2(width, height);
            bool section = kind == Kinds.Section;
            label = UnitedTheme.Label(this, text, pad, 0, section ? UnitedTheme.Gold : UnitedTheme.Cream, section ? 1.08f : 1f);
            label.VerticalAlignment = VerticalAlignment.Middle;
        }

        #region Makers

        public static UnitedRow Section(string title, float width)
        {
            UnitedRow row = new UnitedRow(Kinds.Section, title, width, RowHeight + 3);
            // Reason: the title sits low in its row, close to the rule under it and away from the row above
            row.label.VerticalAlignment = VerticalAlignment.None;
            row.label.Position = new Vector2(pad, 6);
            return row;
        }

        public static UnitedRow Toggle(string text, Checkbox box, float width)
        {
            UnitedRow row = new UnitedRow(Kinds.Toggle, text, width, RowHeight);
            row.Box = box;
            row.AddValue();
            return row;
        }

        public static UnitedRow Choice(string text, HorizontalSlider slider, float width)
        {
            UnitedRow row = new UnitedRow(Kinds.Choice, text, width, RowHeight);
            row.Slider = slider;
            row.AddValue();
            row.lower = UnitedTheme.Label(row, "<", 0, 0, UnitedTheme.Gold);
            row.lower.VerticalAlignment = VerticalAlignment.Middle;
            return row;
        }

        /// <summary>A line that does something when clicked ("Open &gt;"); <paramref name="state"/> may give a value to show instead.</summary>
        public static UnitedRow Link(string text, string verb, Action onClick, float width, Func<string> state = null)
        {
            UnitedRow row = new UnitedRow(Kinds.Action, text, width, RowHeight);
            row.action = onClick;
            row.valueText = state != null ? state : () => verb + " >";
            row.AddValue();
            return row;
        }

        /// <summary>A line that only tells something; <paramref name="state"/> is shown on the right.</summary>
        public static UnitedRow Info(string text, Func<string> state, float width)
        {
            UnitedRow row = new UnitedRow(Kinds.Info, text, width, RowHeight);
            if (state != null)
            {
                row.valueText = state;
                row.AddValue();
                row.value.TextColor = UnitedTheme.Cream;
            }
            return row;
        }

        /// <summary>A note of several lines (an add-on's description).</summary>
        public static UnitedRow Note(string text, float width)
        {
            UnitedRow row = new UnitedRow(Kinds.Info, string.Empty, width, RowHeight);
            row.label.VerticalAlignment = VerticalAlignment.None;
            row.label.Position = new Vector2(pad, 5);
            row.label.TextColor = UnitedTheme.Grey;
            float scale = 0.9f * UnitedTheme.TextSize;
            row.label.TextScale = scale;
            row.label.MaxWidth = (int)((width - pad * 2) / scale);
            row.label.WrapText = true;
            row.label.WrapWords = true;
            row.label.Text = text;
            row.Size = new Vector2(width, Mathf.Max(RowHeight, row.label.Size.y + 9));
            row.plain = true;
            return row;
        }

        /// <summary>A line with one of the game's own controls (text box, colour box, button) on the right.</summary>
        public static UnitedRow Control(string text, BaseScreenComponent control, float width)
        {
            UnitedRow row = new UnitedRow(Kinds.Control, text, width, RowHeight);
            control.Position = new Vector2(width - pad - control.Size.x, (RowHeight - control.Size.y) * 0.5f);
            control.HorizontalAlignment = HorizontalAlignment.None;
            row.Components.Add(control);
            return row;
        }

        /// <summary>A line that hosts a panel of its own (a preview); as tall as the panel needs.</summary>
        public static UnitedRow Custom(Panel content, float width)
        {
            UnitedRow row = new UnitedRow(Kinds.Info, string.Empty, width, content.Size.y + 6);
            content.Position = new Vector2(pad, 3);
            row.Components.Add(content);
            row.plain = true;
            return row;
        }

        #endregion

        // No rule under the line (notes and previews)
        bool plain;

        /// <summary>Words shown for a checked and an unchecked box (default "On" / "Off").</summary>
        public void SetToggleWords(string on, string off)
        {
            onText = on;
            offText = off;
        }

        void AddValue()
        {
            value = UnitedTheme.Label(this, string.Empty, 0, 0, UnitedTheme.Gold);
            value.VerticalAlignment = VerticalAlignment.Middle;
        }

        public override void Update()
        {
            if (!Enabled)
                return;
            Refresh();
            base.Update();
            Repeat();
        }

        // Shows the present state of the control behind the row
        void Refresh()
        {
            if (value == null)
                return;
            string text;
            if (Kind == Kinds.Toggle)
            {
                text = Box.IsChecked ? onText : offText;
                value.TextColor = Box.IsChecked ? UnitedTheme.Mint : UnitedTheme.Gold;
            }
            else if (Kind == Kinds.Choice)
                text = (Slider.Indicator != null ? Slider.Indicator.Text : Slider.Value.ToString()) + "  >";
            else
                text = valueText != null ? valueText() : string.Empty;

            if (value.Text != text)
                value.Text = text;
            value.Position = new Vector2(Size.x - pad - value.Size.x, 0);
            if (lower != null)
                lower.Position = new Vector2(value.Position.x - 9, 0);
        }

        protected override void MouseClick(Vector2 clickPosition)
        {
            base.MouseClick(clickPosition);
            if (Kind == Kinds.Toggle)
                Box.TriggerMouseClick();
            else if (Kind == Kinds.Action && action != null)
                action();
            else if (Kind == Kinds.Choice)
            {
                holdDirection = Direction(clickPosition.x);
                Move(holdDirection);
                holdSince = Time.realtimeSinceStartup;
                nextRepeat = holdSince + 0.4f;
            }
        }

        protected override void RightMouseClick(Vector2 clickPosition)
        {
            base.RightMouseClick(clickPosition);
            if (Kind == Kinds.Choice)
                Move(-1);
        }

        // Left of the value text (the "<") lowers, the text and the ">" raise; the label does nothing
        int Direction(float x)
        {
            float left = lower.Position.x - 4;
            if (x < left)
                return 0;
            float middle = (left + Size.x) * 0.5f;
            // Reason: a short value ("< 9 >") would leave a sliver for "<", so its half is never under 12 wide
            middle = Mathf.Max(middle, left + 12);
            return x < middle ? -1 : 1;
        }

        void Move(int direction)
        {
            if (direction != 0)
                Slider.ScrollIndex += direction * Step;
        }

        // While the mouse button stays down on a number it keeps counting, faster after a while
        void Repeat()
        {
            if (holdSince < 0)
                return;
            if (!MouseOverComponent || !InputManager.Instance.GetMouseButton(0))
            {
                holdSince = -1;
                return;
            }
            float now = Time.realtimeSinceStartup;
            if (now < nextRepeat)
                return;
            nextRepeat = now + 0.05f;
            Move(holdDirection * (now - holdSince > 2f ? 4 : 1));
        }

        public override void Draw()
        {
            if (!Enabled)
                return;
            bool live = Kind != Kinds.Section && Kind != Kinds.Info;
            if (live && MouseOverComponent)
                UnitedTheme.Fill(Rectangle, UnitedTheme.RowHover);
            base.Draw();

            // Thin rule under the row (gold under a section title)
            if (plain)
                return;
            Rect rect = Rectangle;
            float line = Mathf.Max(1f, Mathf.Round(LocalScale.y * 0.5f));
            UnitedTheme.Fill(new Rect(Mathf.Round(rect.x), Mathf.Round(rect.yMax) - line, Mathf.Round(rect.width), line),
                Kind == Kinds.Section ? UnitedTheme.GoldLine : UnitedTheme.Separator);
        }
    }
}
