// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           In-game editor for controller bindings and the most used VR settings.
//                  Opened from the pause menu's "VR Controls" button or a VRControls binding.
//

using System.Collections.Generic;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public class VRControlsWindow : DaggerfallPopupWindow
    {
        const float rowHeight = 10f;
        const float firstRowY = 22f;
        static readonly float[] brightnessSteps = { 1f, 1.25f, 1.5f, 1.75f, 2f, 2.5f, 3f };
        static readonly Color panelColor = new Color(0.05f, 0.04f, 0.03f, 0.92f);
        static readonly Color buttonColor = new Color(0.25f, 0.2f, 0.12f, 0.9f);
        static readonly Color settingColor = new Color(0.12f, 0.2f, 0.3f, 0.9f);

        readonly Panel mainPanel = new Panel();
        readonly List<Button> tapButtons = new List<Button>();
        readonly List<Button> holdButtons = new List<Button>();
        readonly List<string> keys = new List<string>();
        Button classicButton;
        Button brightnessButton;
        Button snapButton;
        Button laserButton;
        Button hudButton;

        public VRControlsWindow(IUserInterfaceManager uiManager, IUserInterfaceWindow previous = null)
            : base(uiManager, previous)
        {
        }

        /// <summary>Opens the editor on top of whatever is showing (gameplay or the pause menu).</summary>
        public static void Open()
        {
            if (!DaggerfallUI.Instance)
                return;
            IUserInterfaceManager ui = DaggerfallUI.UIManager;
            ui.PushWindow(new VRControlsWindow(ui, ui.TopWindow));
        }

        protected override void Setup()
        {
            mainPanel.HorizontalAlignment = HorizontalAlignment.Center;
            mainPanel.VerticalAlignment = VerticalAlignment.Middle;
            mainPanel.Size = new Vector2(304, 190);
            mainPanel.BackgroundColor = panelColor;
            mainPanel.Outline.Enabled = true;
            NativePanel.Components.Add(mainPanel);

            AddLabel(new Vector2(6, 4), "VR CONTROLS - click an action to change it");
            AddLabel(new Vector2(6, 13), "Button");
            AddLabel(new Vector2(104, 13), "Tap / Press");
            AddLabel(new Vector2(214, 13), "Hold");

            int row = 0;
            foreach (bool mainHand in new[] { true, false })
            {
                foreach (VRButton button in VRBindings.Buttons)
                {
                    string key = VRBindings.Key(mainHand, button);
                    float y = firstRowY + row * rowHeight;
                    AddLabel(new Vector2(6, y + 1.5f), VRBindings.ButtonName(mainHand, button));
                    int index = keys.Count;
                    keys.Add(key);
                    tapButtons.Add(AddButton(new Rect(98, y, 100, rowHeight - 1), buttonColor, () => PickAction(index, false)));
                    holdButtons.Add(AddButton(new Rect(200, y, 98, rowHeight - 1), buttonColor, () => PickAction(index, true)));
                    row++;
                }
            }

            float settingsY = firstRowY + row * rowHeight + 4;
            classicButton = AddButton(new Rect(6, settingsY, 72, 11), settingColor, ToggleClassic);
            brightnessButton = AddButton(new Rect(80, settingsY, 72, 11), settingColor, CycleBrightness);
            snapButton = AddButton(new Rect(154, settingsY, 72, 11), settingColor, ToggleSnapTurn);
            laserButton = AddButton(new Rect(228, settingsY, 70, 11), settingColor, ToggleLaser);

            float bottomY = settingsY + 14;
            AddButton(new Rect(6, bottomY, 100, 11), buttonColor, ResetDefaults).Label.Text = "Reset to defaults";
            hudButton = AddButton(new Rect(110, bottomY, 84, 11), settingColor, ToggleStatsHud);
            AddButton(new Rect(198, bottomY, 100, 11), buttonColor, CloseWindow).Label.Text = "Close";

            Refresh();
        }

        void Refresh()
        {
            VRConfig config = VRSession.Config;
            for (int i = 0; i < keys.Count; i++)
            {
                VRBinding binding = VRBindings.Find(config, keys[i]);
                tapButtons[i].Label.Text = VRBindings.ActionName(binding != null ? binding.Tap : VRBindings.None);
                holdButtons[i].Label.Text = VRBindings.ActionName(binding != null ? binding.Hold : VRBindings.None);
            }
            classicButton.Label.Text = "Classic: " + (config.ClassicMode ? "On" : "Off");
            brightnessButton.Label.Text = string.Format("Brightness: {0:0.##}", config.Brightness);
            snapButton.Label.Text = "Turn: " + (config.SnapTurn ? "Snap" : "Smooth");
            laserButton.Label.Text = "Game laser: " + (config.ShowWorldLaser ? "On" : "Off");
            hudButton.Label.Text = "HUD: " + (config.StatsHud ? "VR" : "Classic");
        }

        void PickAction(int index, bool hold)
        {
            VRConfig config = VRSession.Config;
            VRBinding binding = VRBindings.Find(config, keys[index]);
            if (binding == null)
                return;
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            string current = hold ? binding.Hold : binding.Tap;
            uiManager.PushWindow(new VRActionPickerWindow(uiManager, this, current, picked =>
            {
                if (hold)
                    binding.Hold = picked;
                else
                    binding.Tap = picked;
                config.Save();
                Refresh();
            }));
        }

        void ToggleClassic()
        {
            VRClassicMode.Toggle("VR Controls window");
            Refresh();
        }

        void CycleBrightness()
        {
            VRConfig config = VRSession.Config;
            int next = 0;
            for (int i = 0; i < brightnessSteps.Length; i++)
            {
                if (brightnessSteps[i] > config.Brightness + 0.01f)
                {
                    next = i;
                    break;
                }
            }
            config.Brightness = brightnessSteps[next];
            SaveAndRefresh();
        }

        void ToggleSnapTurn()
        {
            VRSession.Config.SnapTurn = !VRSession.Config.SnapTurn;
            SaveAndRefresh();
        }

        void ToggleLaser()
        {
            VRSession.Config.ShowWorldLaser = !VRSession.Config.ShowWorldLaser;
            SaveAndRefresh();
        }

        void ToggleStatsHud()
        {
            VRSession.Config.StatsHud = !VRSession.Config.StatsHud;
            SaveAndRefresh();
        }

        void ResetDefaults()
        {
            VRBindings.ResetToDefaults(VRSession.Config);
            SaveAndRefresh();
        }

        void SaveAndRefresh()
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            VRSession.Config.Save();
            Refresh();
        }

        void AddLabel(Vector2 position, string text)
        {
            TextLabel label = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, position, text, mainPanel);
            label.TextColor = DaggerfallUI.DaggerfallDefaultTextColor;
        }

        Button AddButton(Rect rect, Color color, System.Action onClick)
        {
            Button button = DaggerfallUI.AddTextButton(rect, string.Empty, mainPanel);
            button.BackgroundColor = color;
            button.OnMouseClick += (sender, position) => onClick();
            return button;
        }
    }
}
