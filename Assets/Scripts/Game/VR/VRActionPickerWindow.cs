// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Grid of every bindable action; a single click picks one (no double-click needed with a laser).
//

using System;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public class VRActionPickerWindow : DaggerfallPopupWindow
    {
        const int columns = 3;
        const float cellWidth = 98f;
        const float cellHeight = 11f;
        static readonly Color panelColor = new Color(0.05f, 0.04f, 0.03f, 0.95f);
        static readonly Color cellColor = new Color(0.25f, 0.2f, 0.12f, 0.9f);
        static readonly Color currentColor = new Color(0.55f, 0.4f, 0.12f, 0.95f);

        readonly string current;
        readonly Action<string> onPicked;

        public VRActionPickerWindow(IUserInterfaceManager uiManager, IUserInterfaceWindow previous, string current, Action<string> onPicked)
            : base(uiManager, previous)
        {
            this.current = current ?? VRBindings.None;
            this.onPicked = onPicked;
        }

        protected override void Setup()
        {
            string[] actions = VRBindings.PickableActions;
            int rows = Mathf.CeilToInt(actions.Length / (float)columns);

            Panel panel = new Panel();
            panel.HorizontalAlignment = HorizontalAlignment.Center;
            panel.VerticalAlignment = VerticalAlignment.Middle;
            panel.Size = new Vector2(columns * (cellWidth + 2) + 6, rows * (cellHeight + 1) + 16);
            panel.BackgroundColor = panelColor;
            panel.Outline.Enabled = true;
            NativePanel.Components.Add(panel);

            TextLabel title = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(4, 3), "Choose an action (B = cancel)", panel);
            title.TextColor = DaggerfallUI.DaggerfallDefaultTextColor;

            for (int i = 0; i < actions.Length; i++)
            {
                string action = actions[i];
                Rect rect = new Rect(4 + (i % columns) * (cellWidth + 2), 13 + (i / columns) * (cellHeight + 1), cellWidth, cellHeight);
                Button button = DaggerfallUI.AddTextButton(rect, VRBindings.ActionName(action), panel);
                button.BackgroundColor = action == current ? currentColor : cellColor;
                button.OnMouseClick += (sender, position) => Pick(action);
            }
        }

        void Pick(string action)
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            CloseWindow();
            if (onPicked != null)
                onPicked(action);
        }
    }
}
