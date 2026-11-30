// Reason: stone plaques / buttons matching classic char-gen screens.
using System;
using System.Reflection;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.Game.StatRollHelper
{
    public static class StatRollUi
    {
        public static readonly Color TextColor = DaggerfallUI.DaggerfallDefaultTextColor;
        public static readonly Color GoodColor = Color.green;
        public static readonly Color BadColor = DaggerfallUI.DaggerfallBrighterSelectedTextColor;
        public static readonly Color StoneShadow = DaggerfallUI.DaggerfallAlternateShadowColor1;

        static readonly Color RimColor = new Color32(40, 36, 32, 255);
        static readonly Color ButtonFace = new Color(0f, 0f, 0f, 0.2f);
        static readonly Color FallbackStone = new Color32(112, 108, 102, 255);

        static readonly FieldInfo ToolTipField =
            typeof(DaggerfallBaseWindow).GetField("defaultToolTip", BindingFlags.Instance | BindingFlags.NonPublic);

        public static ToolTip GetToolTip(DaggerfallBaseWindow window)
        {
            return ToolTipField != null ? ToolTipField.GetValue(window) as ToolTip : null;
        }

        public static Texture2D CutStone(string imgName, Rect patch)
        {
            try
            {
                Texture2D full;
                bool shared = DaggerfallWorkshop.Utility.AssetInjection.TextureReplacement.TryImportImage(imgName, false, out full);
                if (!shared)
                    full = DaggerfallUI.GetTextureFromImg(imgName, TextureFormat.ARGB32, false);
                if (full == null)
                    return null;
                Texture2D stone = ImageReader.GetSubTexture(full, patch, new DaggerfallConnect.Utility.DFSize(320, 200));
                if (!shared)
                    UnityEngine.Object.Destroy(full);
                if (stone != null)
                    stone.filterMode = DaggerfallUI.Instance.GlobalFilterMode;
                return stone;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("StatRollHelper stone texture: " + ex.Message);
                return null;
            }
        }

        public static Panel AddPlaque(Panel parent, Rect rect, Texture2D stone, Vector2 patchSize)
        {
            Panel plaque = DaggerfallUI.AddPanel(rect, parent);
            if (stone != null)
            {
                int nx = Mathf.Max(1, Mathf.RoundToInt(rect.width / patchSize.x));
                int ny = Mathf.Max(1, Mathf.RoundToInt(rect.height / patchSize.y));
                float w = rect.width / nx;
                float h = rect.height / ny;
                for (int y = 0; y < ny; y++)
                {
                    for (int x = 0; x < nx; x++)
                    {
                        Panel tile = DaggerfallUI.AddPanel(new Rect(x * w, y * h, w, h), plaque);
                        tile.BackgroundTexture = stone;
                        tile.BackgroundTextureLayout = BackgroundLayout.StretchToFill;
                    }
                }
            }
            else
            {
                plaque.BackgroundColor = FallbackStone;
            }

            var rim = new Outline();
            rim.AutoSize = AutoSizeModes.ResizeToFill;
            rim.Color = RimColor;
            plaque.Components.Add(rim);
            return plaque;
        }

        public static Button AddButton(Panel parent, Rect rect, string text, ToolTip toolTip, string tip)
        {
            Button button = DaggerfallUI.AddButton(rect, parent);
            button.BackgroundColor = ButtonFace;
            button.Outline.Enabled = true;
            button.Outline.Color = RimColor;
            button.Label.Text = text;
            button.Label.ShadowColor = StoneShadow;
            SetTip(button, toolTip, tip);
            return button;
        }

        public static TextLabel AddCentredLabel(Panel parent, float y, string text)
        {
            TextLabel label = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(0, y), text, parent);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            label.TextColor = TextColor;
            label.ShadowColor = StoneShadow;
            return label;
        }

        public static void SetTip(BaseScreenComponent component, ToolTip toolTip, string tip)
        {
            if (toolTip == null || string.IsNullOrEmpty(tip))
                return;
            component.ToolTip = toolTip;
            component.ToolTipText = tip;
        }
    }
}
