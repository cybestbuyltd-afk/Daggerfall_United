// NPC Minds - multi-line text entry drawn inside the talk window's "player says" box.
// Input handling comes from TextBox; drawing wraps the text over several lines.
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterface;

namespace NpcMinds
{
    public class NpcChatBox : TextBox
    {
        const float Pad = 1f;

        /// <summary>Grey text shown while nothing is typed (e.g. "Talk to Mara...").</summary>
        public string Hint = "";

        public NpcChatBox()
            : base(DaggerfallUI.DefaultFont)
        {
            // Reason: a focused control that overrides hotkeys stops talk-window shortcuts (and Escape-to-close)
            // from firing while the player types letters such as T, W, L or P.
            UseFocus = true;
            OverridesHotkeySequences = true;
            FixedSize = true;
            MaxCharacters = 240;
        }

        /// <summary>
        /// True from the frame Return arrives from an on-screen keyboard (e.g. in VR) until the box's next update.
        /// </summary>
        public bool VirtualReturn { get; private set; }

        public override void Update()
        {
            // Reason: on-screen keyboards only fill LastKeyCode, which Input.GetKeyDown never sees; a physical
            // Enter is excluded because it is already handled through Input (the key is still down or just released)
            VirtualReturn = !ReadOnly && HasFocus() && DaggerfallUI.Instance.LastKeyCode == KeyCode.Return &&
                            !Input.GetKey(KeyCode.Return) && !Input.GetKeyUp(KeyCode.Return) &&
                            !Input.GetKey(KeyCode.KeypadEnter) && !Input.GetKeyUp(KeyCode.KeypadEnter);
            // Reason: the voice key is held to speak, not to type - Tab would put a tab character into the line
            KeyCode voice = NpcModSettings.VoiceKey;
            if (Input.GetKey(voice) || Input.GetKeyUp(voice))
                return;
            base.Update();
        }

        public override void Draw()
        {
            Rect rect = Rectangle;
            Vector2 scale = LocalScale;
            DaggerfallFont font = Font;
            bool typing = !ReadOnly && HasFocus();
            bool caretOn = typing && ((int)(Time.realtimeSinceStartup * 2f) % 2 == 0);

            string body = Text;
            Color color = DaggerfallUI.DaggerfallDefaultInputTextColor;
            if (body.Length == 0)
            {
                body = Hint;
                color = DefaultTextColor;
            }
            if (typing && Text.Length > 0)
                body += caretOn ? "_" : " ";

            float lineHeight = (font.GlyphHeight + 1) * scale.y;
            int maxLines = Mathf.Max(1, Mathf.FloorToInt((rect.height - Pad * scale.y) / lineHeight));
            // Reason: CalculateTextWidth returns unscaled pixels, so the box width must be unscaled too.
            float width = rect.width / Mathf.Max(0.01f, scale.x) - Pad * 2;
            List<string> lines = Wrap(body, width, font, scale);
            int first = Mathf.Max(0, lines.Count - maxLines);

            float y = rect.y + Pad * scale.y;
            for (int i = first; i < lines.Count; i++)
            {
                font.DrawText(lines[i], new Vector2(rect.x + Pad * scale.x, y), scale, color);
                y += lineHeight;
            }
            if (typing && Text.Length == 0 && caretOn)
                font.DrawText("_", new Vector2(rect.x + Pad * scale.x, y), scale, DaggerfallUI.DaggerfallDefaultInputTextColor);
        }

        /// <summary>Word-wraps to the given width in unscaled font pixels.</summary>
        static List<string> Wrap(string text, float width, DaggerfallFont font, Vector2 scale)
        {
            var lines = new List<string>();
            string line = "";
            foreach (string word in text.Split(' '))
            {
                string candidate = line.Length == 0 ? word : line + " " + word;
                if (font.CalculateTextWidth(candidate, scale) <= width)
                {
                    line = candidate;
                    continue;
                }
                if (line.Length > 0)
                    lines.Add(line);
                line = word;
                // Reason: a single word wider than the box is split so it never runs outside the frame.
                while (line.Length > 1 && font.CalculateTextWidth(line, scale) > width)
                {
                    int cut = line.Length - 1;
                    while (cut > 1 && font.CalculateTextWidth(line.Substring(0, cut), scale) > width)
                        cut--;
                    lines.Add(line.Substring(0, cut));
                    line = line.Substring(cut);
                }
            }
            lines.Add(line);
            return lines;
        }
    }
}
