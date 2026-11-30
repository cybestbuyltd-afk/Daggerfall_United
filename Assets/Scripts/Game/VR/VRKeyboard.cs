// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           On-screen keyboard shown below the menu panel whenever a text box is waiting for input
//                  (character names, save names, bank amounts, chat). Point the laser at a key and pull the trigger.
//

using System.Collections.Generic;
using DaggerfallWorkshop.Game.UserInterface;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    // Reason: runs after VRUIPanel (-150) has placed the menu and before VRLaserPointer (-140) draws the beam
    [DefaultExecutionOrder(-145)]
    public class VRKeyboard : MonoBehaviour
    {
        const float unit = 0.05f;                   // Metres per key width at the default menu size
        const float keyGap = 0.006f;
        const float padding = 0.015f;
        const float panelGap = 0.03f;               // Space between the menu's bottom edge and the keyboard
        const float tiltDegrees = 30f;              // Top edge leans away, like a keyboard on a desk
        const float labelHeight = 0.026f;
        const float defaultMenuWidth = 1.6f;
        const float flashTime = 0.12f;
        const int maxSearchDepth = 12;

        static readonly Color backColor = new Color(0.05f, 0.04f, 0.03f, 0.85f);
        static readonly Color keyColor = new Color(0.22f, 0.19f, 0.15f, 0.95f);
        static readonly Color hoverColor = new Color(0.55f, 0.42f, 0.18f, 1f);
        static readonly Color latchedColor = new Color(0.3f, 0.45f, 0.22f, 1f);
        static readonly Color pressColor = new Color(1f, 0.85f, 0.3f, 1f);
        static readonly Color labelColor = new Color(0.95f, 0.9f, 0.8f, 1f);

        enum Special { None, Backspace, Enter, Shift, Caps, Left, Right, Space }

        class Key
        {
            public string Chars;                    // Normal and shifted character, for printable keys
            public Special Special;
            public Rect Rect;                       // Keyboard-local metres, centred on the keyboard
            public Material Material;
            public VRHudText Label;
            public float FlashUntil;
        }

        struct KeyDef
        {
            public string Chars;
            public Special Special;
            public float Width;
            public KeyDef(string chars, Special special = Special.None, float width = 1f) { Chars = chars; Special = special; Width = width; }
        }

        static readonly KeyDef[][] layout =
        {
            Row("1! 2@ 3# 4$ 5% 6^ 7& 8* 9( 0) -_", new KeyDef(null, Special.Backspace, 1.6f)),
            Row("qQ wW eE rR tT yY uU iI oO pP '\""),
            Row("aA sS dD fF gG hH jJ kK lL", new KeyDef(null, Special.Enter, 2f)),
            Concat(new[] { new KeyDef(null, Special.Shift, 1.5f) }, Row("zZ xX cC vV bB nN mM ,; .: /?")),
            new[] { new KeyDef(null, Special.Caps, 1.6f), new KeyDef(null, Special.Left), new KeyDef(null, Special.Right), new KeyDef(null, Special.Space, 6f) },
        };

        readonly List<Key> keys = new List<Key>();
        Transform root;
        Vector2 size;
        Key hovered;
        bool shift;
        bool caps;
        bool pointerOnKeyboard;
        Vector3 pointerHit;

        public static VRKeyboard Instance { get; private set; }

        /// <summary>True while the menu laser is over the keyboard (the laser then ends at PointerHit).</summary>
        public bool PointerOnKeyboard { get { return pointerOnKeyboard; } }
        public Vector3 PointerHit { get { return pointerHit; } }

        void Awake()
        {
            Instance = this;
            Build();
            root.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            foreach (Key key in keys)
                key.Label.Destroy();
            if (root)
                Destroy(root.gameObject);
        }

        void LateUpdate()
        {
            pointerOnKeyboard = false;
            VRUIPanel panel = VRUIPanel.Instance;
            bool show = VRSession.Config.VirtualKeyboard && VRUIPanel.IsMenuMode && panel && panel.Panel &&
                        panel.Panel.gameObject.activeInHierarchy && HasActiveTextBox();
            if (root.gameObject.activeSelf != show)
                root.gameObject.SetActive(show);
            if (!show)
            {
                hovered = null;
                shift = false;
                return;
            }

            Place(panel.Panel);
            UpdatePointer(panel);
            UpdateVisuals();
        }

        #region Text box detection

        /// <summary>
        /// Whether the top window has a text box that would accept typing right now.
        /// </summary>
        static bool HasActiveTextBox()
        {
            if (!DaggerfallUI.HasInstance)
                return false;
            IUserInterfaceWindow top = DaggerfallUI.Instance.UserInterfaceManager.TopWindow;
            if (top == null || top == DaggerfallUI.Instance.DaggerfallHUD || top.ParentPanel == null)
                return false;
            return FindTextBox(top.ParentPanel, 0);
        }

        static bool FindTextBox(Panel parent, int depth)
        {
            if (depth > maxSearchDepth)
                return false;
            foreach (BaseScreenComponent component in parent.Components)
            {
                if (component == null || !component.Enabled)
                    continue;
                // Reason: matches TextBox.Update, which ignores input when read-only or focus-based without focus
                TextBox textBox = component as TextBox;
                if (textBox != null)
                {
                    if (!textBox.ReadOnly && (!textBox.UseFocus || textBox.HasFocus()))
                        return true;
                    continue;
                }
                Panel child = component as Panel;
                if (child != null && FindTextBox(child, depth + 1))
                    return true;
            }
            return false;
        }

        #endregion

        #region Layout

        static KeyDef[] Row(string pairs, params KeyDef[] extra)
        {
            List<KeyDef> row = new List<KeyDef>();
            foreach (string pair in pairs.Split(' '))
                row.Add(new KeyDef(pair));
            row.AddRange(extra);
            return row.ToArray();
        }

        static KeyDef[] Concat(KeyDef[] first, KeyDef[] second)
        {
            List<KeyDef> row = new List<KeyDef>(first);
            row.AddRange(second);
            return row.ToArray();
        }

        void Build()
        {
            root = new GameObject("VR Keyboard").transform;
            root.SetParent(transform, false);

            float widest = 0;
            foreach (KeyDef[] row in layout)
            {
                float width = 0;
                foreach (KeyDef def in row)
                    width += def.Width * unit;
                widest = Mathf.Max(widest, width);
            }
            size = new Vector2(widest + padding * 2, layout.Length * unit + padding * 2);

            GameObject back = VRMaterials.CreateQuad("VR Keyboard Back", root, VRMaterials.CreateOverlay(backColor, null, 3));
            back.transform.localScale = new Vector3(size.x, size.y, 1);

            for (int r = 0; r < layout.Length; r++)
            {
                float rowWidth = 0;
                foreach (KeyDef def in layout[r])
                    rowWidth += def.Width * unit;
                // Each row is centred; rows run top to bottom
                float x = -rowWidth * 0.5f;
                float y = size.y * 0.5f - padding - (r + 0.5f) * unit;
                foreach (KeyDef def in layout[r])
                {
                    float width = def.Width * unit;
                    keys.Add(CreateKey(def, new Rect(x, y - unit * 0.5f, width, unit)));
                    x += width;
                }
            }
        }

        Key CreateKey(KeyDef def, Rect rect)
        {
            Key key = new Key { Chars = def.Chars, Special = def.Special, Rect = rect };
            key.Material = VRMaterials.CreateOverlay(keyColor, null, 4);
            GameObject quad = VRMaterials.CreateQuad("VR Key", root, key.Material);
            quad.transform.localPosition = new Vector3(rect.center.x, rect.center.y, -0.002f);
            quad.transform.localScale = new Vector3(rect.width - keyGap, rect.height - keyGap, 1);
            key.Label = new VRHudText("VR Key Label", root, labelHeight, VRHudText.Align.Center, 5);
            key.Label.Transform.localPosition = new Vector3(rect.center.x, rect.center.y, -0.004f);
            return key;
        }

        void Place(Transform panel)
        {
            // Reason: the keyboard grows with the "Menu size" setting so it keeps its proportion to the menu
            float scale = VRSession.Config.MenuWidth / defaultMenuWidth;
            root.localScale = Vector3.one * scale;
            Quaternion rotation = panel.rotation * Quaternion.Euler(tiltDegrees, 0, 0);
            Vector3 edge = panel.position - panel.up * (panel.lossyScale.y * 0.5f + panelGap * scale);
            root.SetPositionAndRotation(edge - rotation * Vector3.up * (size.y * 0.5f * scale), rotation);
        }

        #endregion

        #region Input

        void UpdatePointer(VRUIPanel panel)
        {
            hovered = null;
            VRHands hands = VRHands.Instance;
            if (!hands || !hands.MainValid)
                return;

            Ray ray = hands.MainPointer;
            Plane plane = new Plane(-root.forward, root.position);
            float enter;
            if (!plane.Raycast(ray, out enter) || enter <= 0)
                return;

            Vector3 hit = ray.GetPoint(enter);
            Vector3 local = root.InverseTransformPoint(hit);
            if (Mathf.Abs(local.x) > size.x * 0.5f || Mathf.Abs(local.y) > size.y * 0.5f)
                return;

            pointerOnKeyboard = true;
            pointerHit = hit;
            // Reason: Daggerfall's UI has no stacking order, so the menu must not also see the laser here
            panel.ReleasePointer();

            foreach (Key key in keys)
            {
                if (key.Rect.Contains(new Vector2(local.x, local.y)))
                {
                    hovered = key;
                    break;
                }
            }

            VRDevices devices = VRDevices.Instance;
            if (hovered != null && devices != null && devices.MainHand.Down(VRButton.Trigger))
                Press(hovered, devices.MainHand);
        }

        void Press(Key key, VRHand hand)
        {
            key.FlashUntil = Time.unscaledTime + flashTime;
            VRBindingInput.Haptic(hand, 0.3f, 0.03f);
            DaggerfallUI ui = DaggerfallUI.Instance;
            switch (key.Special)
            {
                case Special.Backspace: ui.SendVirtualKey(KeyCode.Backspace, (char)0); break;
                case Special.Enter: ui.SendVirtualKey(KeyCode.Return, (char)0); break;
                case Special.Left: ui.SendVirtualKey(KeyCode.LeftArrow, (char)0); break;
                case Special.Right: ui.SendVirtualKey(KeyCode.RightArrow, (char)0); break;
                case Special.Space: ui.SendVirtualKey(KeyCode.None, ' '); break;
                case Special.Shift: shift = !shift; break;
                case Special.Caps: caps = !caps; break;
                default:
                    ui.SendVirtualKey(KeyCode.None, CharacterOf(key));
                    shift = false;
                    break;
            }
        }

        char CharacterOf(Key key)
        {
            char normal = key.Chars[0];
            if (char.IsLetter(normal))
                return shift != caps ? key.Chars[1] : normal;
            return shift ? key.Chars[1] : normal;
        }

        #endregion

        void UpdateVisuals()
        {
            float now = Time.unscaledTime;
            foreach (Key key in keys)
            {
                bool latched = (key.Special == Special.Shift && shift) || (key.Special == Special.Caps && caps);
                Color color = now < key.FlashUntil ? pressColor : key == hovered ? hoverColor : latched ? latchedColor : keyColor;
                if (key.Material.color != color)
                    key.Material.color = color;
                key.Label.Set(LabelOf(key), labelColor);
            }
        }

        string LabelOf(Key key)
        {
            switch (key.Special)
            {
                case Special.Backspace: return "Back";
                case Special.Enter: return "Enter";
                case Special.Shift: return "Shift";
                case Special.Caps: return "Caps";
                case Special.Left: return "<";
                case Special.Right: return ">";
                case Special.Space: return "Space";
                default: return CharacterOf(key).ToString();
            }
        }
    }
}
