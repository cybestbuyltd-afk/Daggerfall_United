// Project:         Daggerfall Unity
// Copyright:       Copyright (C) 2009-2023 Daggerfall Workshop
// Web Site:        http://www.dfworkshop.net
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
// Source Code:     https://github.com/Interkarma/daggerfall-unity
// Original Author: Gavin Clayton (interkarma@dfworkshop.net)
// Contributors:    
// 
// Notes:
//

//#define DEBUG_BUTTON_PLACEMENT
//#define DEBUG_BUTTON_CLICKS

using UnityEngine;

namespace DaggerfallWorkshop.Game.UserInterface
{
    /// <summary>
    /// A simple button component.
    /// </summary>
    public class Button : Panel
    {
        TextLabel label = new TextLabel();
        AudioClip clickSound;
        HotkeySequence shortcutKey = HotkeySequence.None;

        public string ClickMessage { get; set; }
        public string DoubleClickMessage { get; set; }
        public bool DefaultButton { get; set; }

        public TextLabel Label
        {
            get { return label; }
        }

        public AudioClip ClickSound
        {
            get { return clickSound; }
            set { clickSound = value; }
        }

        public HotkeySequence Hotkey
        {
            get { return shortcutKey; }
            set { shortcutKey = value; }
        }

        public Button()
            : base()
        {
            label.Parent = this;
            label.HorizontalAlignment = UserInterface.HorizontalAlignment.Center;
            label.VerticalAlignment = UserInterface.VerticalAlignment.Middle;
            label.TextColor = DaggerfallUI.DaggerfallDefaultTextColor;
            label.ShadowColor = DaggerfallUI.DaggerfallDefaultShadowColor;
            label.ShadowPosition = DaggerfallUI.DaggerfallDefaultShadowPos;

            OnMouseClick += ClickHandler;
            OnMouseDoubleClick += DoubleClickHandler;

#if DEBUG_BUTTON_PLACEMENT
            BackgroundColor = new Color(1, 1, 0, 0.25f);
#endif
        }

        public override void Update()
        {
            base.Update();
            label.Update();
        }

        /// <summary>
        /// The word on this button in the New Classic look. While that look is on, the button draws itself as a
        /// button of the set with this word, in place of whatever picture lies under or on it.
        /// Reason: the stone menus have their words painted into one picture; this lets such a menu wear the new
        /// look while its buttons, places, clicks and shortcut keys stay exactly as they are.
        /// </summary>
        public string RetroText;

        /// <summary>The button of the New Classic look is shown as not available.</summary>
        public bool RetroDim;

        public override void Draw()
        {
            if (RetroText != null && RetroUI.Enabled)
            {
                if (!Enabled)
                    return;
                Rect rect = Rectangle;
                bool over = MouseOverComponent && !RetroDim;
                string state = RetroDim ? "Disabled" : (over && Input.GetMouseButton(0)) ? "Pressed" : over ? "Hover" : "Normal";
                float pixel = RetroUI.Pixel(LocalScale.y);
                if (rect.height >= 26 * pixel)
                    RetroUI.Draw9(rect, RetroUI.Tex("Button" + state), pixel);
                else
                {
                    // Reason: a row too low for the frame of the set is a line of a list: a thin brass rule
                    // under it, and it lights up under the pointer
                    if (over)
                        RetroUI.Fill(rect, Input.GetMouseButton(0) ? RetroUI.Burgundy : new Color(1f, 0.85f, 0.55f, 0.12f));
                    RetroUI.Fill(new Rect(rect.x, rect.yMax, rect.width, pixel), new Color32(0x8A, 0x6A, 0x34, 255));
                }
                // Reason: a tall button holds two lines; a low one is lettered as large as its height allows
                float size = Mathf.Min(rect.height * 0.62f, 5.4f * LocalScale.y);
                float room = rect.width - 4 * LocalScale.x;
                bool wrap = rect.height > size * 2.6f;
                float wide = RetroUI.TextWidth(RetroText, size);
                if (!wrap && wide > room)
                    size *= Mathf.Max(0.6f, room / wide);
                RetroUI.Text(new Rect(rect.x + 2 * LocalScale.x, rect.y, room, rect.height), RetroText, size, RetroDim ? RetroUI.Dim : RetroUI.Ivory, TextAnchor.MiddleCenter, true, true, wrap);
                return;
            }
            base.Draw();
            label.Draw();
        }

        new public bool ProcessHotkeySequences(HotkeySequence.KeyModifiers keyModifiers)
        {
            bool isKeyDown = DaggerfallUI.Instance.KeyEvent.type == EventType.KeyDown;
            bool isActivated = isKeyDown ? shortcutKey.IsDownWith(keyModifiers) : shortcutKey.IsUpWith(keyModifiers);
            if (isActivated)
            {
                if (!KeyboardEvent(DaggerfallUI.Instance.KeyEvent))
                {
                    // Legacy support fallback, OnMouseClick handlers receive KeyDown events as faked clicks
                    if (isKeyDown)
                        TriggerMouseClick();
                }
            }
            return isActivated;
        }

        void ClickHandler(BaseScreenComponent sender, Vector2 position)
        {
            if (clickSound != null)
                DaggerfallUI.Instance.PlayOneShot(clickSound);

            if (!string.IsNullOrEmpty(ClickMessage))
            {
                DaggerfallUI.PostMessage(ClickMessage);

#if DEBUG_BUTTON_CLICKS
                Debug.Log("Sending click message " + ClickMessage);
#endif
            }
        }

        void DoubleClickHandler(BaseScreenComponent sender, Vector2 position)
        {
            if (!string.IsNullOrEmpty(DoubleClickMessage))
            {
                DaggerfallUI.PostMessage(DoubleClickMessage);

#if DEBUG_BUTTON_CLICKS
                Debug.Log("Sending double-click message " + DoubleClickMessage);
#endif
            }
        }
    }
}
