// Reason: the start screen's Virtual Reality page opens these with Configure. They are the same options as
// the in-game VR Settings window, written to DaggerfallVR.json the moment they change.
using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.VR;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    public partial class AdvancedSettingsWindow
    {
        const string groupVr = "vr";

        UnitedPage vrListPage;
        UnitedPage vrFirstPage;
        bool vrIgnore;
        Checkbox vrShowBodyBox;
        Checkbox vrWeaponBox;
        Checkbox vrBodyBox;
        HorizontalSlider vrRenderSlider;
        HorizontalSlider vrMsaaSlider;
        HorizontalSlider vrFilterSlider;
        HorizontalSlider vrSharpSlider;
        HorizontalSlider vrMinSlider;

        /// <summary>Number of VR Configure pages ("-uishot" test runs).</summary>
        public int VrPageCount { get { return CountOf(groupVr); } }

        /// <summary>Opens one VR Configure page ("-uishot" test runs).</summary>
        public void ShowVrPage(int index)
        {
            shell.Show(PageOf(groupVr, index));
        }

        void BuildVrPages()
        {
            shell.AddGroup(groupVr, "VR SETTINGS");
            vrIgnore = true;
            VrInput();
            VrComfort();
            VrMoving();
            VrView();
            VrBody();
            VrCombat();
            VrMagic();
            VrVideo();
            vrIgnore = false;
        }

        /// <summary>Keeps the four lines on the Virtual Reality page in step with the Configure pages.</summary>
        void LinkVrSummary()
        {
            if (addonVrShowBody != null)
                addonVrShowBody.OnToggleState += () => { if (vrShowBodyBox != null) vrShowBodyBox.IsChecked = addonVrShowBody.IsChecked; };
            if (addonVrWeaponCollision != null)
                addonVrWeaponCollision.OnToggleState += () => { if (vrWeaponBox != null) vrWeaponBox.IsChecked = addonVrWeaponCollision.IsChecked; };
            if (addonVrBodyCollision != null)
                addonVrBodyCollision.OnToggleState += () => { if (vrBodyBox != null) vrBodyBox.IsChecked = addonVrBodyCollision.IsChecked; };
            if (addonVrRenderScale != null)
                addonVrRenderScale.OnScroll += SyncRenderFromSummary;
        }

        void SyncRenderFromSummary()
        {
            if (vrIgnore || vrRenderSlider == null || addonVrRenderScale == null)
                return;
            int index = Mathf.Clamp(Mathf.RoundToInt((addonVrRenderScale.Value - 50) / 5f), 0, 30);
            vrIgnore = true;
            vrRenderSlider.ScrollIndex = index;
            vrIgnore = false;
        }

        void TouchVr()
        {
            if (!vrIgnore)
                VRSession.Config.Save();
        }

        void BeginVr(string title, string icon)
        {
            UnitedPage made = shell.AddPage(groupVr, title, "Virtual Reality", icon, null);
            if (vrFirstPage == null)
                vrFirstPage = made;
            page = made;
        }

        Checkbox VrToggle(string label, string help, bool value, Action<bool> set)
        {
            Checkbox box = AddCheckbox(label, help, value);
            box.OnToggleState += () =>
            {
                if (vrIgnore)
                    return;
                set(box.IsChecked);
                TouchVr();
            };
            return box;
        }

        HorizontalSlider VrChoice(string label, string help, string[] names, int selected, Action<int> set)
        {
            HorizontalSlider slider = new HorizontalSlider();
            slider.DisplayUnits = 20;
            slider.SetIndicator(names, Mathf.Clamp(selected, 0, names.Length - 1));
            UnitedRow row = UnitedRow.Choice(label, slider, UnitedShell.ListWidth);
            row.Step = 1;
            AddRow(row, help);
            slider.OnScroll += () =>
            {
                if (vrIgnore)
                    return;
                set(slider.ScrollIndex);
                TouchVr();
            };
            return slider;
        }

        HorizontalSlider VrStep(string label, string help, float value, float min, float max, float step, Func<float, string> text, Action<float> set)
        {
            int count = Mathf.Max(1, Mathf.RoundToInt((max - min) / step) + 1);
            string[] names = new string[count];
            int selected = 0;
            float nearest = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                float v = min + i * step;
                names[i] = text(v);
                float distance = Mathf.Abs(v - value);
                if (distance < nearest)
                {
                    nearest = distance;
                    selected = i;
                }
            }
            return VrChoice(label, help, names, selected, index => set(min + index * step));
        }

        void VrInput()
        {
            VRConfig c = VRSession.Config;
            BeginVr("Input", "key");
            VrToggle("Play style", "Immersive uses 3D weapons and swing attacks. Classic keeps the flat game's controls in the headset.",
                !c.ClassicMode, v =>
                {
                    bool classic = !v;
                    if (classic == c.ClassicMode)
                        return;
                    if (VRSession.IsActive)
                        VRClassicMode.Toggle("VR settings");
                    else
                        c.ClassicMode = classic;
                });
            VrToggle("Weapon hand", "Which hand holds the weapon.", !c.LeftHanded, v => c.LeftHanded = !v);
            VrChoice("A/B button layout", "Change this if A and B do each other's actions.",
                new[] { "Auto", "As reported", "Swapped" }, c.FaceButtonLayout, v => c.FaceButtonLayout = v);
            VrStep("Stick deadzone", "How far the stick must move before it counts.", c.StickDeadzone, 0.05f, 0.5f, 0.05f, v => v.ToString("0.00"), v => c.StickDeadzone = v);
            VrStep("Straight walking snap", "A stick pushed almost straight walks exactly straight. Off means no snap.", c.MoveAxisSnapAngle, 0f, 45f, 5f, v => v < 2.5f ? "Off" : v.ToString("0"), v => c.MoveAxisSnapAngle = v);
            VrToggle("Walk direction", "Controller follows the hand. Head follows where you look.", c.ControllerRelativeMovement, v => c.ControllerRelativeMovement = v);
            VrStep("Swing speed to attack", "How fast a swing must be before it hits.", c.SwingSpeedThreshold, 0.8f, 3f, 0.2f, v => v.ToString("0.0"), v => c.SwingSpeedThreshold = v);
            VrToggle("Vibration", "The controllers buzz on hits and blocks.", c.Haptics, v => c.Haptics = v);
            VrToggle("Laser during play", "A pointer beam while you play. Menus always have one.", c.ShowWorldLaser, v => c.ShowWorldLaser = v);
            VrStep("Laser angle", "Tilts the pointer and the weapon aim.", c.PointerPitchOffset, -45f, 45f, 5f, v => v.ToString("0"), v => c.PointerPitchOffset = v);
            VrToggle("Virtual keyboard", "An on-screen keyboard when a text box is open.", c.VirtualKeyboard, v => c.VirtualKeyboard = v);
            AddLink("Button bindings", "Which action each controller button does. The same list as in the game.", "unitedOpen",
                () => uiManager.PushWindow(new VRControlsWindow(uiManager, this)));
        }

        void VrComfort()
        {
            VRConfig c = VRSession.Config;
            BeginVr("Comfort", "shield");
            VrToggle("Turning", "Snap turns in steps. Smooth turns like a mouse.", c.SnapTurn, v => c.SnapTurn = v);
            VrStep("Snap turn angle", "Degrees of one snap turn.", c.SnapTurnAngle, 15f, 90f, 15f, v => v.ToString("0"), v => c.SnapTurnAngle = v);
            VrStep("Smooth turn speed", "Degrees per second while turning smoothly.", c.SmoothTurnSpeed, 60f, 300f, 30f, v => v.ToString("0"), v => c.SmoothTurnSpeed = v);
            VrToggle("Tunnel vignette", "Darkens the edges of the view while moving.", c.Vignette, v => c.Vignette = v);
            VrStep("Vignette strength", "How strong that darkening is.", c.VignetteStrength, 0.25f, 1f, 0.25f, v => Mathf.RoundToInt(v * 100f) + "%", v => c.VignetteStrength = v);
            VrStep("Max lean distance", "How far your head may lean from the recentred spot.", c.MaxHeadOffset, 0.2f, 1f, 0.1f, v => v.ToString("0.0"), v => c.MaxHeadOffset = v);
            VrToggle("Classic mode turning", "While classic style is on: smooth like a mouse, or snap.", c.ClassicSmoothTurn, v => c.ClassicSmoothTurn = v);
            VrStep("Classic screen size", "How much of the view the classic screen fills.", c.ClassicScreenFill, 0.5f, 1f, 0.05f, v => Mathf.RoundToInt(v * 100f) + "%", v => c.ClassicScreenFill = v);
            VrStep("Classic screen distance", "How far the classic screen sits from your face.", c.HudDistance, 1f, 3f, 0.2f, v => v.ToString("0.0"), v => c.HudDistance = v);
            VrToggle("Classic screen", "Fixed to the head, or follows a little late.", c.ClassicHeadLocked, v => c.ClassicHeadLocked = v);
        }

        void VrMoving()
        {
            VRConfig c = VRSession.Config;
            BeginVr("Moving", "door");
            VrChoice("Movement", "Thumbstick walks. Teleport aims with the stick. Arm swing walks while both grips are held.",
                new[] { "Thumbstick", "Teleport", "Arm swing" }, c.Locomotion, v => c.Locomotion = v);
            VrToggle("Walk in your room", "Stepping around the real room moves you. Walls stop the body.", c.Roomscale, v => c.Roomscale = v);
            VrToggle("Dark when head in wall", "The view fades out while your head is inside a wall.", c.HeadInWallFade, v => c.HeadInWallFade = v);
            VrToggle("Climb with hands", "Grip a wall to climb. Let go to drop.", c.HandClimbing, v => c.HandClimbing = v);
            VrToggle("Open and take by hand", "Grip doors and loot by touching them. An open hand pushes doors.", c.HandInteraction, v => c.HandInteraction = v);
            VrToggle("Wrist menu", "Look at the inside of the off-hand wrist for the menu.", c.WristMenu, v => c.WristMenu = v);
            VrToggle("Bag over the shoulder", "Grip over the shoulder to pull out a bag.", c.InventoryBag, v => c.InventoryBag = v);
            VrToggle("Horse", "A 3D horse head while riding, or the classic picture.", c.Horse3D, v => c.Horse3D = v);
        }

        void VrView()
        {
            VRConfig c = VRSession.Config;
            BeginVr("View", "gem");
            VrStep("Brightness", "Light in dark places. 1 matches the flat game.", c.Brightness, 1f, 3f, 0.25f, v => v.ToString("0.00"), v => c.Brightness = v);
            VrToggle("Stats and compass", "The VR compass and bars, or the classic corner widgets.", c.StatsHud, v => c.StatsHud = v);
            VrChoice("HUD placement", "Fixed in the view, or worn on the wrists.", new[] { "Fixed in view", "On wrists" }, c.HudPlacement, v => c.HudPlacement = v);
            VrToggle("VR mode HUD", "Fixed to the head, or follows a little late.", c.HudHeadLocked, v => c.HudHeadLocked = v);
            VrToggle("Fade HUD when full", "Dims the bars while health magicka and fatigue are full.", c.HudAutoFade, v => c.HudAutoFade = v);
            VrStep("Stats HUD distance", "How far the bars sit.", c.StatsHudDistance, 1f, 3f, 0.25f, v => v.ToString("0.00"), v => c.StatsHudDistance = v);
            VrStep("Stats HUD size", "Size of the bars and compass.", c.StatsHudScale, 0.6f, 1.6f, 0.1f, v => Mathf.RoundToInt(v * 100f) + "%", v => c.StatsHudScale = v);
            VrStep("Compass height", "Degrees above the centre of the view.", c.CompassElevation, 4f, 30f, 2f, v => v.ToString("0"), v => c.CompassElevation = v);
            VrStep("Bars height", "Degrees below the centre of the view.", c.StatsElevation, -36f, -8f, 2f, v => v.ToString("0"), v => c.StatsElevation = v);
            VrStep("Menu distance", "How far menus sit.", c.MenuDistance, 0.8f, 2.5f, 0.1f, v => v.ToString("0.0"), v => c.MenuDistance = v);
            VrStep("Menu size", "Width of menus.", c.MenuWidth, 1f, 2.4f, 0.2f, v => v.ToString("0.0"), v => c.MenuWidth = v);
            VrStep("Other HUD opacity", "Strength of the remaining HUD.", c.HudOpacity, 0.3f, 1f, 0.1f, v => Mathf.RoundToInt(v * 100f) + "%", v => c.HudOpacity = v);
        }

        void VrBody()
        {
            VRConfig c = VRSession.Config;
            BeginVr("Body", "helm");
            vrShowBodyBox = VrToggle("Show body", "Full body dressed from equipped armour and clothes.", c.ShowBody, v =>
            {
                c.ShowBody = v;
                if (addonVrShowBody != null)
                    addonVrShowBody.IsChecked = v;
            });
            VrStep("Body size", "Size of the body if your height differs.", c.BodyScale, 0.8f, 1.2f, 0.05f, v => Mathf.RoundToInt(v * 100f) + "%", v => c.BodyScale = v);
            VrToggle("3D weapons and hands", "Solid weapons and hands instead of the flat pictures.", c.ShowWeaponModels, v => c.ShowWeaponModels = v);
            VrToggle("Daggerfall weapon art", "Held weapons use the inventory pictures made solid.", c.PixelWeapons, v => c.PixelWeapons = v);
            VrToggle("Retro pixel shading", "Pixel grain and stepped light on hands weapons and the body.", c.RetroShading, v => c.RetroShading = v);
            vrWeaponBox = VrToggle("Weapons stop at walls", "Weapons and hands stop at walls doors and furniture.", c.WeaponCollision, v =>
            {
                c.WeaponCollision = v;
                if (addonVrWeaponCollision != null)
                    addonVrWeaponCollision.IsChecked = v;
            });
            VrToggle("Hands stop at creatures", "Hands and weapons also stop at creatures and people. Hits still land.", c.SolidCreatures, v => c.SolidCreatures = v);
            vrBodyBox = VrToggle("Body blocked by sprites", "You cannot walk through trees lamps barrels and other flat sprites.", c.BodyCollision, v =>
            {
                c.BodyCollision = v;
                if (addonVrBodyCollision != null)
                    addonVrBodyCollision.IsChecked = v;
            });
            VrStep("Hand angle", "Tilt of the hand and weapon.", c.WeaponPitchOffset, -45f, 45f, 5f, v => v.ToString("0"), v => c.WeaponPitchOffset = v);
            VrStep("Hand up / down", "Raises or lowers the hand.", c.HandOffsetUp, -0.1f, 0.1f, 0.01f, v => v.ToString("0.00"), v => c.HandOffsetUp = v);
            VrStep("Hand forward / back", "Moves the hand forward or back.", c.HandOffsetForward, -0.1f, 0.1f, 0.01f, v => v.ToString("0.00"), v => c.HandOffsetForward = v);
        }

        void VrCombat()
        {
            VRConfig c = VRSession.Config;
            BeginVr("Combat", "sword");
            VrToggle("Hits follow the blade", "Melee hits land where the weapon swept.", c.BladeHits, v => c.BladeHits = v);
            VrToggle("Harder swing more damage", "A hard swing deals full damage. A slow tap deals about half.", c.SwingStrength, v => c.SwingStrength = v);
            VrToggle("Shield block", "A shield held between you and a blow blocks it.", c.ShieldBlock, v => c.ShieldBlock = v);
            VrToggle("Parry with weapon", "A weapon held across a blow halves its damage.", c.WeaponParry, v => c.WeaponParry = v);
            VrToggle("Pull bow string by hand", "Grab the string and pull. Draw length sets the power.", c.PhysicalBow, v => c.PhysicalBow = v);
            VrToggle("Draw from hip / back", "Grip at the hip or back to draw and to sheathe.", c.BodyHolsters, v => c.BodyHolsters = v);
            VrToggle("Holsters", "Both hips and the back each keep a weapon.", c.WeaponHolsters, v => c.WeaponHolsters = v);
            VrToggle("Sheathed weapon on body", "The sheathed weapon hangs on the hip or back.", c.ShowSheathedWeapon, v => c.ShowSheathedWeapon = v);
            VrToggle("Two-handed grip", "Bring the off hand to a two-handed weapon to hold it with both.", c.TwoHandedGrip, v => c.TwoHandedGrip = v);
            VrToggle("Swing trails", "A faint trail behind a swinging weapon.", c.SwingTrails, v => c.SwingTrails = v);
            VrToggle("Enchanted weapons glow", "Enchanted weapons glow in their element's colour.", c.MagicWeaponGlow, v => c.MagicWeaponGlow = v);
            VrToggle("Enemy health bars", "Health bars over enemies in the world.", c.EnemyHealthBars, v => c.EnemyHealthBars = v);
        }

        void VrMagic()
        {
            VRConfig c = VRSession.Config;
            BeginVr("Magic", "horn");
            VrToggle("Spells cast from", "Off hand casts from the free hand. Weapon hand casts from the weapon hand.", c.CastFromOffHand, v => c.CastFromOffHand = v);
            VrToggle("Spell glow in hand", "A readied spell glows in the casting hand.", c.SpellHandEffects, v => c.SpellHandEffects = v);
            VrToggle("Spell lights the room", "The readied spell lights its surroundings.", c.SpellLight, v => c.SpellLight = v);
            VrToggle("Draw signs to ready", "Draw a shape in the air to ready a spell.", c.SpellGestures, v => c.SpellGestures = v);
            VrToggle("Touch spells by touching", "A touch spell goes off when the hand meets a target.", c.TouchSpellsOnContact, v => c.TouchSpellsOnContact = v);
            VrToggle("Throw to cast", "A throwing motion releases the spell.", c.ThrowSpells, v => c.ThrowSpells = v);
            string[] spells = SpellNames();
            Gesture("Circle sign", c.GestureCircle, v => c.GestureCircle = v, spells);
            Gesture("Triangle sign", c.GestureTriangle, v => c.GestureTriangle = v, spells);
            Gesture("Square sign", c.GestureSquare, v => c.GestureSquare = v, spells);
            Gesture("Zigzag sign", c.GestureZigzag, v => c.GestureZigzag = v, spells);
            Gesture("Swipe sign", c.GestureSwipeUp, v => c.GestureSwipeUp = v, spells);
        }

        void Gesture(string label, string current, Action<string> set, string[] spells)
        {
            int selected = 0;
            if (!string.IsNullOrEmpty(current))
            {
                selected = Array.IndexOf(spells, current);
                if (selected < 0)
                {
                    string[] grown = new string[spells.Length + 1];
                    Array.Copy(spells, grown, spells.Length);
                    grown[spells.Length] = current;
                    spells = grown;
                    selected = spells.Length - 1;
                }
            }
            VrChoice(label, "The spell this sign readies. Last spell keeps the previous one.", spells, selected,
                index => set(index == 0 ? string.Empty : spells[index]));
        }

        static string[] SpellNames()
        {
            List<string> names = new List<string>();
            names.Add("Last spell");
            // Reason: the start screen has no player. PlayerEntity throws there, Setup never finishes, and the add-on list stays blank while the window tries again every frame.
            GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
            DaggerfallWorkshop.Game.GameManager game = DaggerfallWorkshop.Game.GameManager.HasInstance ? DaggerfallWorkshop.Game.GameManager.Instance : null;
            if (players != null && players.Length > 0 && game != null)
            {
                foreach (DaggerfallWorkshop.Game.MagicAndEffects.EffectBundleSettings spell in game.PlayerEntity.GetSpells())
                {
                    if (!string.IsNullOrEmpty(spell.Name) && !names.Contains(spell.Name))
                        names.Add(spell.Name);
                }
            }
            return names.ToArray();
        }

        void VrVideo()
        {
            VRConfig c = VRSession.Config;
            BeginVr("Video", "torch");
            VRPictureQuality.Preset[] presets = VRPictureQuality.Presets;
            int current = VRPictureQuality.CurrentPreset();
            string[] presetNames = new string[presets.Length + 1];
            for (int i = 0; i < presets.Length; i++)
                presetNames[i] = presets[i].Name;
            presetNames[presets.Length] = "Custom";
            VrChoice("Picture quality", "One choice sets resolution anti-aliasing textures and distance sharpness together.",
                presetNames, current < 0 ? presets.Length : current, ApplyVrPreset);
            vrRenderSlider = VrStep("Render resolution", "Headset resolution. Higher is sharper and heavier.",
                c.RenderScale, 0.5f, 2f, 0.05f, v => Mathf.RoundToInt(v * 100f) + "%", v =>
                {
                    c.RenderScale = v;
                    if (addonVrRenderScale != null)
                    {
                        vrIgnore = true;
                        addonVrRenderScale.Value = Mathf.RoundToInt(v * 100f);
                        vrIgnore = false;
                    }
                });
            vrMsaaSlider = VrChoice("Anti-aliasing", "Smooths shimmering edges.", new[] { "Off", "2x", "4x", "8x" },
                c.Msaa >= 8 ? 3 : c.Msaa >= 4 ? 2 : c.Msaa >= 2 ? 1 : 0, v => c.Msaa = v == 0 ? 0 : 1 << v);
            vrFilterSlider = VrChoice("Textures", "Game setting uses the flat game's filter. Pixelated keeps hard pixels. Smooth stays sharp far away.",
                new[] { "Game setting", "Pixelated", "Smooth (sharp far)" }, c.TextureFilter + 1, v => c.TextureFilter = v - 1);
            vrSharpSlider = VrStep("Distance sharpness", "More detail far away. Higher can shimmer. Off leaves the game's own levels.",
                c.DistanceSharpness, 0f, 1.5f, 0.25f, v => v < 0.1f ? "Off" : v.ToString("0.00"), v => c.DistanceSharpness = v);
            VrToggle("Ambient occlusion", "The game's own ambient occlusion. Off avoids a grey haze in the headset.", c.AmbientOcclusion, v => c.AmbientOcclusion = v);
            VrStep("Sprite thickness", "Depth given to enemies people and items. Off is paper-flat.",
                c.SpriteThickness, 0f, 0.1f, 0.02f, v => v < 0.01f ? "Off" : v.ToString("0.00"), v => c.SpriteThickness = v);
            VrToggle("Trees and plants", "Stand still as two crossed pictures, or turn to face you.", c.StaticScenery, v => c.StaticScenery = v);
            VrToggle("Hills and woods on the horizon", "Distant land on the VR sky.", c.SkyDistantLand, v => c.SkyDistantLand = v);
            VrToggle("Dynamic resolution", "Lowers resolution when the headset cannot keep up.", c.DynamicResolution, v => c.DynamicResolution = v);
            vrMinSlider = VrStep("Lowest dynamic resolution", "The lowest share of render resolution it may drop to.",
                c.MinDynamicResolution, 0.5f, 1f, 0.05f, v => Mathf.RoundToInt(v * 100f) + "%", v => c.MinDynamicResolution = v);
            VrToggle("Weapon sounds from hand", "Draw and swing sounds come from the weapon hand.", c.HandSounds, v => c.HandSounds = v);
        }

        void ApplyVrPreset(int index)
        {
            VRPictureQuality.Preset[] presets = VRPictureQuality.Presets;
            if (index < 0 || index >= presets.Length)
                return;
            VRPictureQuality.ApplyPreset(index);
            VRConfig c = VRSession.Config;
            vrIgnore = true;
            if (vrRenderSlider != null)
                vrRenderSlider.ScrollIndex = Mathf.RoundToInt((c.RenderScale - 0.5f) / 0.05f);
            if (vrMsaaSlider != null)
                vrMsaaSlider.ScrollIndex = c.Msaa >= 8 ? 3 : c.Msaa >= 4 ? 2 : c.Msaa >= 2 ? 1 : 0;
            if (vrFilterSlider != null)
                vrFilterSlider.ScrollIndex = c.TextureFilter + 1;
            if (vrSharpSlider != null)
                vrSharpSlider.ScrollIndex = Mathf.RoundToInt(c.DistanceSharpness / 0.25f);
            if (vrMinSlider != null)
                vrMinSlider.ScrollIndex = Mathf.RoundToInt((c.MinDynamicResolution - 0.5f) / 0.05f);
            if (addonVrRenderScale != null)
                addonVrRenderScale.Value = Mathf.RoundToInt(c.RenderScale * 100f);
            vrIgnore = false;
        }
    }
}
