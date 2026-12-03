// Project:         Daggerfall United
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           The pause window in the New Classic look.

using System;
using UnityEngine;
using DaggerfallWorkshop.Game.UserInterface;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// "Game Paused" drawn as a slate window over the world: Continue first, Save and Load side by side, three
    /// sliders, two toggles, Controls, Exit Game. Every control does what the stone window's did.
    /// Reason: a subclass, so the game keeps one pause window and everything that opens it still works.
    /// </summary>
    public class RetroPauseWindow : DaggerfallPauseOptionsWindow
    {
        RetroSlider sound, music, detail;
        RetroToggle fullScreen, headBobbing;

        public RetroPauseWindow(IUserInterfaceManager uiManager, IUserInterfaceWindow previousWindow = null)
            : base(uiManager, previousWindow)
        {
            NativePanel.Size = new Vector2(RetroUI.NativeWidth, RetroUI.NativeHeight);
        }

        protected override void Setup()
        {
            ParentPanel.BackgroundColor = new Color(0, 0, 0, 0.25f);

            RetroPanel window = new RetroPanel("Window", RetroUI.R(388, 37, 896, 838));
            NativePanel.Components.Add(window);

            window.Components.Add(new RetroLabel(RetroUI.T("retroPaused"), RetroUI.R(0, 14, 896, 76), 54, TextAnchor.MiddleCenter));
            window.Components.Add(new RetroRule(RetroUI.R(64, 44, 164, 16)));
            window.Components.Add(new RetroRule(RetroUI.R(668, 44, 164, 16)));

            RetroButton resume = Add(window, "retroContinue", RetroUI.R(42, 106, 814, 80), 48);
            resume.Selected = true;
            resume.OnMouseClick += ContinueButton_OnMouseClick;
            resume.Hotkey = DaggerfallShortcut.GetBinding(DaggerfallShortcut.Buttons.OptionsContinue);

            RetroButton save = Add(window, "retroSaveGame", RetroUI.R(42, 210, 396, 74), 44);
            save.OnMouseClick += SaveButton_OnMouseClick;
            save.Hotkey = DaggerfallShortcut.GetBinding(DaggerfallShortcut.Buttons.OptionsSave);

            RetroButton load = Add(window, "retroLoadGame", RetroUI.R(458, 210, 398, 74), 44);
            load.OnMouseClick += LoadButton_OnMouseClick;
            load.Hotkey = DaggerfallShortcut.GetBinding(DaggerfallShortcut.Buttons.OptionsLoad);

            window.Components.Add(new RetroRule(RetroUI.R(42, 296, 814, 12), false));

            sound = AddSlider(window, "retroSound", 326, DaggerfallUnity.Settings.SoundVolume);
            sound.OnChange += v => { DaggerfallUnity.Settings.SoundVolume = (float)Math.Round(v, 2); saveSettings = true; };
            music = AddSlider(window, "retroMusic", 384, DaggerfallUnity.Settings.MusicVolume);
            music.OnChange += v => { DaggerfallUnity.Settings.MusicVolume = (float)Math.Round(v, 2); saveSettings = true; };
            int levels = Mathf.Max(1, QualitySettings.names.Length - 1);
            detail = AddSlider(window, "retroDetail", 442, QualitySettings.GetQualityLevel() / (float)levels);
            detail.Steps = levels;
            detail.OnChange += v =>
            {
                QualitySettings.SetQualityLevel(DaggerfallUnity.Settings.QualityLevel = Mathf.RoundToInt(v * levels));
                GameManager.UpdateShadowDistance();
                GameManager.UpdateShadowResolution();
                saveSettings = true;
            };

            RetroPanel toggles = new RetroPanel("ButtonNormal", RetroUI.R(42, 504, 814, 72));
            window.Components.Add(toggles);
            fullScreen = new RetroToggle(RetroUI.T("retroFullScreen"), RetroUI.R(0, 0, 407, 72));
            fullScreen.IsOn = !DaggerfallUnity.Settings.LargeHUD;
            fullScreen.Hotkey = DaggerfallShortcut.GetBinding(DaggerfallShortcut.Buttons.OptionsFullScreen);
            // Reason: as in the stone window, "full screen" means the large HUD strip is hidden
            fullScreen.OnMouseClick += (s, p) => Toggle(fullScreen, v => DaggerfallUnity.Settings.LargeHUD = !v);
            toggles.Components.Add(fullScreen);
            headBobbing = new RetroToggle(RetroUI.T("retroHeadBobbing"), RetroUI.R(407, 0, 407, 72));
            headBobbing.IsOn = DaggerfallUnity.Settings.HeadBobbing;
            headBobbing.Hotkey = DaggerfallShortcut.GetBinding(DaggerfallShortcut.Buttons.OptionsHeadBobbing);
            headBobbing.OnMouseClick += (s, p) => Toggle(headBobbing, v => DaggerfallUnity.Settings.HeadBobbing = v);
            toggles.Components.Add(headBobbing);
            toggles.Components.Add(new RetroLine(RetroUI.R(406, 8, 2, 56)));

            RetroButton controls = Add(window, "retroControls", RetroUI.R(42, 598, 814, 78), 46);
            controls.OnMouseClick += ControlsButton_OnMouseClick;
            controls.Hotkey = DaggerfallShortcut.GetBinding(DaggerfallShortcut.Buttons.OptionsControls);

            window.Components.Add(new RetroRule(RetroUI.R(42, 694, 814, 16)));

            RetroButton exit = Add(window, "retroExitGame", RetroUI.R(248, 731, 402, 74), 44);
            exit.OnMouseClick += ExitButton_OnMouseClick;
            exit.Hotkey = DaggerfallShortcut.GetBinding(DaggerfallShortcut.Buttons.OptionsExit);
            window.Components.Add(new RetroRule(RetroUI.R(64, 760, 164, 16)));
            window.Components.Add(new RetroRule(RetroUI.R(668, 760, 164, 16)));

            if (ExtraButtonAction != null)
            {
                RetroButton extra = new RetroButton("Button", ExtraButtonText, RetroUI.R(1300, 801, 340, 74), 34);
                extra.OnMouseClick += (sender, position) =>
                {
                    DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                    ExtraButtonAction();
                };
                NativePanel.Components.Add(extra);
            }

            // Reason: the base window's Update and OnPop count on these two being there
            dropdown = new PauseOptionsDropdown(uiManager);
            ParentPanel.Components.Add(dropdown);
            versionTextLabel = new TextLabel();
            versionTextLabel.Text = string.Format("{0} {1} {2}", VersionInfo.DaggerfallUnityProductName, VersionInfo.DaggerfallUnityStatus, VersionInfo.DaggerfallUnityVersion);
            versionTextLabel.TextColor = versionTextColor;
            versionTextLabel.ShadowColor = versionShadowColor;
            versionTextLabel.ShadowPosition = Vector2.one;
            versionTextLabel.HorizontalAlignment = HorizontalAlignment.Right;
            ParentPanel.Components.Add(versionTextLabel);
        }

        public override void OnPush()
        {
            base.OnPush();
            // Reason: the settings can be changed elsewhere (settings window, hotkeys) while this window is kept alive
            if (fullScreen != null)
            {
                fullScreen.IsOn = !DaggerfallUnity.Settings.LargeHUD;
                headBobbing.IsOn = DaggerfallUnity.Settings.HeadBobbing;
                sound.Amount = DaggerfallUnity.Settings.SoundVolume;
                music.Amount = DaggerfallUnity.Settings.MusicVolume;
                detail.Amount = QualitySettings.GetQualityLevel() / (float)Mathf.Max(1, QualitySettings.names.Length - 1);
            }
        }

        static RetroButton Add(Panel parent, string textKey, Rect rect, float fontSize)
        {
            RetroButton button = new RetroButton("Button", RetroUI.T(textKey), rect, fontSize);
            parent.Components.Add(button);
            return button;
        }

        static RetroSlider AddSlider(Panel parent, string textKey, float y, float amount)
        {
            parent.Components.Add(new RetroLabel(RetroUI.T(textKey), RetroUI.R(54, y - 8, 150, 44), 38));
            RetroSlider slider = new RetroSlider(RetroUI.R(196, y, 658, 28));
            slider.Amount = amount;
            parent.Components.Add(slider);
            return slider;
        }

        void Toggle(RetroToggle toggle, Action<bool> store)
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            toggle.IsOn = !toggle.IsOn;
            store(toggle.IsOn);
            saveSettings = true;
        }
    }
}
