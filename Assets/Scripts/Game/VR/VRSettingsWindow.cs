// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           In-game VR settings menu: every DaggerfallVR.json option worth changing while playing,
//                  grouped in tabs. Opened from the pause menu's "VR Settings" button or a VRSettings binding.
//                  Changes apply immediately and are saved straight away.
//

using System;
using System.Collections.Generic;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using UnityEngine;
namespace DaggerfallWorkshop.Game.VR
{
    public class VRSettingsWindow : DaggerfallPopupWindow
    {
        const float firstRowY = 30f;
        const float rowHeight = 12f;
        // Reason: eight tabs share the panel width, so the names are kept short enough to fit their buttons
        static readonly string[] tabNames = { "Input", "Comfort", "Moving", "View", "Body", "Combat", "Magic", "Video" };
        static readonly Color panelColor = new Color(0.05f, 0.04f, 0.03f, 0.94f);
        static readonly Color tabColor = new Color(0.2f, 0.16f, 0.1f, 0.9f);
        static readonly Color activeTabColor = new Color(0.5f, 0.38f, 0.16f, 0.95f);
        static readonly Color valueColor = new Color(0.12f, 0.2f, 0.3f, 0.9f);
        static readonly Color stepColor = new Color(0.25f, 0.2f, 0.12f, 0.9f);

        static int lastTab;

        /// <summary>One adjustable row: its label, current value text and a step forward (+1) or back (-1).</summary>
        class Setting
        {
            public string Label;
            public Func<string> Value;
            public Action<int> Change;
            public Button ValueButton;

            // Number settings also get a slider
            public Func<float> Get;
            public Action<float> Set;
            public float Min, Max, StepSize;
            public VRSettingSlider Slider;
        }

        readonly Panel mainPanel = new Panel();
        readonly Panel rowsPanel = new Panel();
        readonly List<Button> tabButtons = new List<Button>();
        readonly List<Setting> rows = new List<Setting>();
        int tab;

        public VRSettingsWindow(IUserInterfaceManager uiManager, IUserInterfaceWindow previous = null)
            : base(uiManager, previous)
        {
        }

        /// <summary>Opens the settings on top of whatever is showing (gameplay or the pause menu).</summary>
        public static void Open()
        {
            if (!DaggerfallUI.Instance)
                return;
            IUserInterfaceManager ui = DaggerfallUI.UIManager;
            ui.PushWindow(new VRSettingsWindow(ui, ui.TopWindow));
        }

        static VRConfig Config { get { return VRSession.Config; } }

        protected override void Setup()
        {
            mainPanel.HorizontalAlignment = HorizontalAlignment.Center;
            mainPanel.VerticalAlignment = VerticalAlignment.Middle;
            mainPanel.Size = new Vector2(304, 190);
            mainPanel.BackgroundColor = panelColor;
            mainPanel.Outline.Enabled = true;
            NativePanel.Components.Add(mainPanel);

            AddLabel(mainPanel, new Vector2(6, 4), "VR SETTINGS - point and click, changes are saved at once");
            float tabSpacing = 294f / tabNames.Length;
            for (int i = 0; i < tabNames.Length; i++)
            {
                int index = i;
                Button button = AddButton(mainPanel, new Rect(6 + i * tabSpacing, 14, tabSpacing - 2, 11), tabColor, () => SelectTab(index));
                button.Label.Text = tabNames[i];
                tabButtons.Add(button);
            }

            rowsPanel.Position = Vector2.zero;
            rowsPanel.Size = mainPanel.Size;
            mainPanel.Components.Add(rowsPanel);

            AddButton(mainPanel, new Rect(6, 175, 110, 11), stepColor, OpenBindings).Label.Text = "Button bindings...";
            AddButton(mainPanel, new Rect(238, 175, 60, 11), stepColor, CloseWindow).Label.Text = "Close";

            SelectTab(lastTab);
        }

        void SelectTab(int index)
        {
            tab = lastTab = Mathf.Clamp(index, 0, tabNames.Length - 1);
            for (int i = 0; i < tabButtons.Count; i++)
                tabButtons[i].BackgroundColor = i == tab ? activeTabColor : tabColor;

            rows.Clear();
            rowsPanel.Components.Clear();
            switch (tab)
            {
                case 0: BuildControls(); break;
                case 1: BuildComfort(); break;
                case 2: BuildMoving(); break;
                case 3: BuildView(); break;
                case 4: BuildBody(); break;
                case 5: BuildCombat(); break;
                case 6: BuildMagic(); break;
                default: BuildGraphics(); break;
            }

            for (int i = 0; i < rows.Count; i++)
                BuildRow(rows[i], firstRowY + i * rowHeight);
            Refresh();
        }

        #region Pages

        void BuildControls()
        {
            Toggle("Play style", () => !Config.ClassicMode, v => { if (v == Config.ClassicMode) VRClassicMode.Toggle("VR Settings, Play style"); }, "Immersive VR", "Classic Daggerfall");
            Toggle("Weapon hand", () => !Config.LeftHanded, v => Config.LeftHanded = !v, "Right", "Left");
            Choice("A/B button layout", new[] { "Auto", "As reported", "Swapped" }, () => Config.FaceButtonLayout, v => Config.FaceButtonLayout = v);
            Step("Stick deadzone", () => Config.StickDeadzone, v => Config.StickDeadzone = v, 0.05f, 0.5f, 0.05f, "0.00");
            Step("Straight walking snap", () => Config.MoveAxisSnapAngle, v => Config.MoveAxisSnapAngle = v, 0f, 45f, 5f, "0' deg'", "Off");
            Toggle("Walk direction", () => Config.ControllerRelativeMovement, v => Config.ControllerRelativeMovement = v, "Controller", "Head");
            Step("Swing speed to attack", () => Config.SwingSpeedThreshold, v => Config.SwingSpeedThreshold = v, 0.8f, 3f, 0.2f, "0.0' m/s'");
            Toggle("Vibration", () => Config.Haptics, v => Config.Haptics = v);
            Toggle("Laser during play", () => Config.ShowWorldLaser, v => Config.ShowWorldLaser = v);
            Step("Laser angle", () => Config.PointerPitchOffset, v => Config.PointerPitchOffset = v, -45f, 45f, 5f, "0' deg'");
            Toggle("Virtual keyboard", () => Config.VirtualKeyboard, v => Config.VirtualKeyboard = v);
        }

        void BuildComfort()
        {
            Toggle("Turning", () => Config.SnapTurn, v => Config.SnapTurn = v, "Snap", "Smooth");
            Step("Snap turn angle", () => Config.SnapTurnAngle, v => Config.SnapTurnAngle = v, 15f, 90f, 15f, "0' deg'");
            Step("Smooth turn speed", () => Config.SmoothTurnSpeed, v => Config.SmoothTurnSpeed = v, 60f, 300f, 30f, "0' deg/s'");
            Toggle("Tunnel vignette", () => Config.Vignette, v => Config.Vignette = v);
            Step("Vignette strength", () => Config.VignetteStrength, v => Config.VignetteStrength = v, 0.25f, 1f, 0.25f, "0%");
            Step("Max lean distance", () => Config.MaxHeadOffset, v => Config.MaxHeadOffset = v, 0.2f, 1f, 0.1f, "0.0' m'");
            Toggle("Classic mode turning", () => Config.ClassicSmoothTurn, v => Config.ClassicSmoothTurn = v, "Smooth", "Snap");
            Step("Classic screen size", () => Config.ClassicScreenFill, v => Config.ClassicScreenFill = v, 0.5f, 1f, 0.05f, "0%");
            Step("Classic screen distance", () => Config.HudDistance, v => Config.HudDistance = v, 1f, 3f, 0.2f, "0.0' m'");
            Toggle("Classic screen", () => Config.ClassicHeadLocked, v => Config.ClassicHeadLocked = v, "Fixed to head", "Follows slowly");
        }

        void BuildMoving()
        {
            Choice("Movement", new[] { "Thumbstick", "Teleport", "Arm swing" }, () => Config.Locomotion, v => Config.Locomotion = v);
            Toggle("Walk in your room", () => Config.Roomscale, v => Config.Roomscale = v);
            Toggle("Dark when head in wall", () => Config.HeadInWallFade, v => Config.HeadInWallFade = v);
            Toggle("Climb with hands", () => Config.HandClimbing, v => Config.HandClimbing = v);
            Toggle("Open and take by hand", () => Config.HandInteraction, v => Config.HandInteraction = v);
            Toggle("Wrist menu (palm up)", () => Config.WristMenu, v => Config.WristMenu = v);
            Toggle("Bag over the shoulder", () => Config.InventoryBag, v => Config.InventoryBag = v);
            Toggle("Horse", () => Config.Horse3D, v => Config.Horse3D = v, "3D model", "Classic picture");
        }

        void BuildView()
        {
            Step("Brightness (dark places)", () => Config.Brightness, v => Config.Brightness = v, 1f, 3f, 0.25f, "0.00x");
            Toggle("Stats and compass", () => Config.StatsHud, v => Config.StatsHud = v, "VR HUD", "Classic");
            Choice("HUD placement", new[] { "Fixed in view", "On wrists" }, () => Config.HudPlacement, v => Config.HudPlacement = v);
            Toggle("VR mode HUD", () => Config.HudHeadLocked, v => Config.HudHeadLocked = v, "Fixed to head", "Follows slowly");
            Toggle("Fade HUD when full", () => Config.HudAutoFade, v => Config.HudAutoFade = v);
            Step("Stats HUD distance", () => Config.StatsHudDistance, v => Config.StatsHudDistance = v, 1f, 3f, 0.25f, "0.00' m'");
            Step("Stats HUD size", () => Config.StatsHudScale, v => Config.StatsHudScale = v, 0.6f, 1.6f, 0.1f, "0%");
            Step("Compass height", () => Config.CompassElevation, v => Config.CompassElevation = v, 4f, 30f, 2f, "0' deg'");
            Step("Bars height", () => Config.StatsElevation, v => Config.StatsElevation = v, -36f, -8f, 2f, "0' deg'");
            Step("Menu distance", () => Config.MenuDistance, v => Config.MenuDistance = v, 0.8f, 2.5f, 0.1f, "0.0' m'");
            Step("Menu size", () => Config.MenuWidth, v => Config.MenuWidth = v, 1f, 2.4f, 0.2f, "0.0' m'");
            Step("Other HUD opacity", () => Config.HudOpacity, v => Config.HudOpacity = v, 0.3f, 1f, 0.1f, "0%");
        }

        void BuildBody()
        {
            Toggle("Show body", () => Config.ShowBody, v => Config.ShowBody = v);
            Step("Body size", () => Config.BodyScale, v => Config.BodyScale = v, 0.8f, 1.2f, 0.05f, "0%");
            Toggle("3D weapons and hands", () => Config.ShowWeaponModels, v => Config.ShowWeaponModels = v);
            Toggle("Daggerfall weapon art", () => Config.PixelWeapons, v => Config.PixelWeapons = v);
            Toggle("Retro pixel shading", () => Config.RetroShading, v => Config.RetroShading = v);
            Toggle("Weapons stop at walls", () => Config.WeaponCollision, v => Config.WeaponCollision = v);
            Toggle("Hands stop at creatures", () => Config.SolidCreatures, v => Config.SolidCreatures = v);
            Toggle("Body blocked by sprites", () => Config.BodyCollision, v => Config.BodyCollision = v);
            Step("Hand angle", () => Config.WeaponPitchOffset, v => Config.WeaponPitchOffset = v, -45f, 45f, 5f, "0' deg'");
            Step("Hand up / down", () => Config.HandOffsetUp, v => Config.HandOffsetUp = v, -0.1f, 0.1f, 0.01f, "0.00' m'");
            Step("Hand forward / back", () => Config.HandOffsetForward, v => Config.HandOffsetForward = v, -0.1f, 0.1f, 0.01f, "0.00' m'");
        }

        void BuildCombat()
        {
            Toggle("Hits follow the blade", () => Config.BladeHits, v => Config.BladeHits = v);
            Toggle("Harder swing, more damage", () => Config.SwingStrength, v => Config.SwingStrength = v);
            Toggle("Shield block", () => Config.ShieldBlock, v => Config.ShieldBlock = v);
            Toggle("Parry with weapon", () => Config.WeaponParry, v => Config.WeaponParry = v);
            Toggle("Pull bow string by hand", () => Config.PhysicalBow, v => Config.PhysicalBow = v);
            Toggle("Draw from hip / back", () => Config.BodyHolsters, v => Config.BodyHolsters = v);
            Toggle("Holsters (hips and back)", () => Config.WeaponHolsters, v => Config.WeaponHolsters = v);
            Toggle("Sheathed weapon on body", () => Config.ShowSheathedWeapon, v => Config.ShowSheathedWeapon = v);
            Toggle("Two-handed grip", () => Config.TwoHandedGrip, v => Config.TwoHandedGrip = v);
            Toggle("Swing trails", () => Config.SwingTrails, v => Config.SwingTrails = v);
            Toggle("Enchanted weapons glow", () => Config.MagicWeaponGlow, v => Config.MagicWeaponGlow = v);
            Toggle("Enemy health bars", () => Config.EnemyHealthBars, v => Config.EnemyHealthBars = v);
        }

        void BuildMagic()
        {
            Toggle("Spells cast from", () => Config.CastFromOffHand, v => Config.CastFromOffHand = v, "Off hand", "Weapon hand");
            Toggle("Spell glow in hand", () => Config.SpellHandEffects, v => Config.SpellHandEffects = v);
            Toggle("Spell lights the room", () => Config.SpellLight, v => Config.SpellLight = v);
            Toggle("Draw signs to ready", () => Config.SpellGestures, v => Config.SpellGestures = v);
            Toggle("Touch spells by touching", () => Config.TouchSpellsOnContact, v => Config.TouchSpellsOnContact = v);
            Toggle("Throw to cast", () => Config.ThrowSpells, v => Config.ThrowSpells = v);
            string[] spells = SpellChoices();
            for (int i = 0; i < VRGestureShapes.Names.Length; i++)
                GestureChoice(VRGestureShapes.Names[i] + " sign", (VRGestureShapes.Shape)i, spells);
        }

        /// <summary>"Last spell" followed by the spellbook, for choosing what each drawn sign readies.</summary>
        static string[] SpellChoices()
        {
            List<string> names = new List<string> { "Last spell" };
            GameManager gm = GameManager.HasInstance ? GameManager.Instance : null;
            if (gm && gm.PlayerEntity != null)
            {
                foreach (MagicAndEffects.EffectBundleSettings spell in gm.PlayerEntity.GetSpells())
                {
                    if (!string.IsNullOrEmpty(spell.Name) && !names.Contains(spell.Name))
                        names.Add(spell.Name);
                }
            }
            return names.ToArray();
        }

        void GestureChoice(string label, VRGestureShapes.Shape shape, string[] spells)
        {
            // Index 0 is "Last spell", stored as an empty name; a spell no longer in the book shows as Last spell
            Choice(label, spells, () => Mathf.Max(0, Array.IndexOf(spells, VRSpellGestures.SpellFor(shape))),
                   v => VRSpellGestures.SetSpellFor(shape, v == 0 ? string.Empty : spells[v]));
        }

        void BuildGraphics()
        {
            PresetRow();
            Step("Render resolution", () => Config.RenderScale, v => Config.RenderScale = v, 0.6f, 2f, 0.05f, "0%");
            Choice("Anti-aliasing (edges)", new[] { "Off", "2x", "4x", "8x" }, () => MsaaIndex(Config.Msaa), v => Config.Msaa = v == 0 ? 0 : 1 << v);
            Choice("Textures", new[] { "Game setting", "Pixelated", "Smooth (sharp far)" }, () => Config.TextureFilter + 1, v => Config.TextureFilter = v - 1);
            Step("Distance sharpness", () => Config.DistanceSharpness, v => Config.DistanceSharpness = v, 0f, 1.5f, 0.25f, "0.00", "Off");
            Toggle("Ambient occlusion", () => Config.AmbientOcclusion, v => Config.AmbientOcclusion = v, "Game setting", "Off (no haze)");
            Step("Sprite thickness", () => Config.SpriteThickness, v => Config.SpriteThickness = v, 0f, 0.1f, 0.02f, "0.00' m'", "Off");
            Toggle("Trees and plants", () => Config.StaticScenery, v => Config.StaticScenery = v, "Stand still", "Turn to you");
            Toggle("Hills and woods on the horizon", () => Config.SkyDistantLand, v => Config.SkyDistantLand = v);
            Toggle("Dynamic resolution", () => Config.DynamicResolution, v => Config.DynamicResolution = v);
            Step("Lowest dynamic resolution", () => Config.MinDynamicResolution, v => Config.MinDynamicResolution = v, 0.5f, 1f, 0.05f, "0%");
            Toggle("Weapon sounds from hand", () => Config.HandSounds, v => Config.HandSounds = v);
        }

        static int MsaaIndex(int samples)
        {
            return samples >= 8 ? 3 : samples >= 4 ? 2 : samples >= 2 ? 1 : 0;
        }

        /// <summary>One click sets resolution, anti-aliasing, textures and distance sharpness together.</summary>
        void PresetRow()
        {
            VRPictureQuality.Preset[] presets = VRPictureQuality.Presets;
            rows.Add(new Setting
            {
                Label = "Picture quality",
                Value = () =>
                {
                    int current = VRPictureQuality.CurrentPreset();
                    return current >= 0 ? presets[current].Name : "Custom";
                },
                Change = direction =>
                {
                    int current = VRPictureQuality.CurrentPreset();
                    int next = current < 0 ? (direction > 0 ? 0 : presets.Length - 1) : (current + direction + presets.Length) % presets.Length;
                    VRPictureQuality.ApplyPreset(next);
                },
            });
        }

        #endregion

        #region Row helpers

        void Toggle(string label, Func<bool> get, Action<bool> set, string onText = "On", string offText = "Off")
        {
            rows.Add(new Setting { Label = label, Value = () => get() ? onText : offText, Change = direction => set(!get()) });
        }

        void Choice(string label, string[] names, Func<int> get, Action<int> set)
        {
            rows.Add(new Setting
            {
                Label = label,
                Value = () => names[Mathf.Clamp(get(), 0, names.Length - 1)],
                Change = direction => set((get() + direction + names.Length) % names.Length),
            });
        }

        void Step(string label, Func<float> get, Action<float> set, float min, float max, float step, string format, string zeroText = null)
        {
            rows.Add(new Setting
            {
                Label = label,
                Get = get,
                Set = set,
                Min = min,
                Max = max,
                StepSize = step,
                Value = () =>
                {
                    float value = get();
                    return zeroText != null && Mathf.Abs(value) < step * 0.5f ? zeroText : value.ToString(format);
                },
                Change = direction =>
                {
                    // Reason: snap to the step grid so values edited by hand in the JSON line up again
                    float next = Mathf.Round((get() + direction * step) / step) * step;
                    set(Mathf.Clamp(next, min, max));
                },
            });
        }

        void BuildRow(Setting setting, float y)
        {
            AddLabel(rowsPanel, new Vector2(10, y + 2), setting.Label);
            if (setting.Get != null)
            {
                BuildSliderRow(setting, y);
                return;
            }
            AddButton(rowsPanel, new Rect(150, y, 16, 10), stepColor, () => Change(setting, -1)).Label.Text = "-";
            setting.ValueButton = AddButton(rowsPanel, new Rect(168, y, 108, 10), valueColor, () => Change(setting, 1));
            AddButton(rowsPanel, new Rect(278, y, 16, 10), stepColor, () => Change(setting, 1)).Label.Text = "+";
        }

        /// <summary>Number row: - button, a bar to click or drag, + button and the value.</summary>
        void BuildSliderRow(Setting setting, float y)
        {
            AddButton(rowsPanel, new Rect(150, y, 12, 10), stepColor, () => Change(setting, -1)).Label.Text = "-";
            setting.Slider = new VRSettingSlider(setting.Min, setting.Max, setting.StepSize, value => Slide(setting, value))
            {
                Position = new Vector2(164, y + 1),
                Size = new Vector2(70, 8),
                BackgroundColor = new Color(0f, 0f, 0f, 0.8f),
                TintColor = new Color(0.95f, 0.8f, 0.5f, 1f),
            };
            rowsPanel.Components.Add(setting.Slider);
            AddButton(rowsPanel, new Rect(236, y, 12, 10), stepColor, () => Change(setting, 1)).Label.Text = "+";
            setting.ValueButton = AddButton(rowsPanel, new Rect(250, y, 44, 10), valueColor, () => Change(setting, 1));
        }

        void Slide(Setting setting, float value)
        {
            value = Mathf.Clamp(value, setting.Min, setting.Max);
            // Reason: the slider reports every frame while dragged; only real changes are applied and saved
            if (Mathf.Abs(value - setting.Get()) < setting.StepSize * 0.5f)
                return;
            setting.Set(value);
            Config.Save();
            Refresh();
        }

        void Change(Setting setting, int direction)
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            setting.Change(direction);
            Config.Save();
            Refresh();
        }

        void Refresh()
        {
            foreach (Setting setting in rows)
            {
                setting.ValueButton.Label.Text = setting.Value();
                if (setting.Slider != null)
                    setting.Slider.Show(setting.Get());
            }
        }

        void OpenBindings()
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            uiManager.PushWindow(new VRControlsWindow(uiManager, this));
        }

        static void AddLabel(Panel parent, Vector2 position, string text)
        {
            TextLabel label = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, position, text, parent);
            label.TextColor = DaggerfallUI.DaggerfallDefaultTextColor;
        }

        static Button AddButton(Panel parent, Rect rect, Color color, Action onClick)
        {
            Button button = DaggerfallUI.AddTextButton(rect, string.Empty, parent);
            button.BackgroundColor = color;
            button.OnMouseClick += (sender, position) => onClick();
            return button;
        }

        #endregion
    }
}
