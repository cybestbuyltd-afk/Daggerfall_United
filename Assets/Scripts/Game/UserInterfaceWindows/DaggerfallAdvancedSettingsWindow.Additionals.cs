// Reason: Additionals tab — one settings page per core-folded addon (enable + mod options).
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game.StatRollHelper;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.VR;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    public partial class AdvancedSettingsWindow
    {
        // Per-addon enable (defaults on via settings.ini / defaults.ini)
        Checkbox addonCustomClassLibraryEnabled;
        Checkbox addonStatRollHelperEnabled;
        Checkbox addonDreamEnabled;
        Checkbox addonVrEnabled;
        Checkbox addonVrShowBody;
        Checkbox addonVrWeaponCollision;
        Checkbox addonVrBodyCollision;

        // Stat Roll Helper options
        HorizontalSlider addonStatRollTargetBelowMax;
        HorizontalSlider addonVrRenderScale;

        readonly List<Panel> addonPages = new List<Panel>();
        readonly List<Button> addonPageButtons = new List<Button>();
        int currentAddonPage;

        Color addonButtonSelected = Color.white;
        Color addonButtonUnselected = Color.gray;

        void Additionals(Panel leftPanel, Panel rightPanel)
        {
            AddSectionTitle(leftPanel, "coreAddons");
            AddInfo(leftPanel, GetText("coreAddonsListHint"), GetText("coreAddonsListHintInfo"));

            // Reason: left column is the addon index; right column hosts each addon's settings page
            float savedY = y;
            AddAddonNavButton(leftPanel, "addonCustomClassLibrary", 0);
            AddAddonNavButton(leftPanel, "addonStatRollHelper", 1);
            AddAddonNavButton(leftPanel, "addonVirtualReality", 2);
            AddAddonNavButton(leftPanel, "addonDream", 3);
            AddAddonNavButton(leftPanel, "addonNpcMinds", 4);
            AddAddonNavButton(leftPanel, "addonNpcVoices", 5);
            AddAddonNavButton(leftPanel, "addonLiveSky", 6);
            AddAddonNavButton(leftPanel, "addonHotkeyBar", 7);
            y = 0;

            Panel ccl = CreateAddonContentPanel(rightPanel);
            BuildCustomClassLibraryPage(ccl);
            addonPages.Add(ccl);

            Panel srh = CreateAddonContentPanel(rightPanel);
            srh.Enabled = false;
            BuildStatRollHelperPage(srh);
            addonPages.Add(srh);

            Panel vr = CreateAddonContentPanel(rightPanel);
            vr.Enabled = false;
            BuildVirtualRealityPage(vr);
            addonPages.Add(vr);

            Panel dream = CreateAddonContentPanel(rightPanel);
            dream.Enabled = false;
            BuildDreamPage(dream);
            addonPages.Add(dream);

            Panel npcMinds = CreateAddonContentPanel(rightPanel);
            npcMinds.Enabled = false;
            BuildNpcMindsPage(npcMinds);
            addonPages.Add(npcMinds);

            Panel npcVoices = CreateAddonContentPanel(rightPanel);
            npcVoices.Enabled = false;
            BuildNpcVoicesPage(npcVoices);
            addonPages.Add(npcVoices);

            Panel liveSky = CreateAddonContentPanel(rightPanel);
            liveSky.Enabled = false;
            BuildLiveSkyPage(liveSky);
            addonPages.Add(liveSky);

            Panel hotkeys = CreateAddonContentPanel(rightPanel);
            hotkeys.Enabled = false;
            BuildHotkeyBarPage(hotkeys);
            addonPages.Add(hotkeys);

            currentAddonPage = 0;
            if (addonPageButtons.Count > 0)
                addonPageButtons[0].Label.TextColor = addonButtonSelected;

            y = savedY;
            WatchAdditionals();
        }

        // Time at which a change on this tab is written to disk; negative when nothing waits
        float addonSaveAt = -1;

        /// <summary>
        /// Makes every box and slider of this tab save itself shortly after it is changed.
        /// Reason: these pages say "restart after toggling", and a player who then quits straight away (without
        /// the Close button) would lose the change. A dragged slider reports every step, hence the short wait.
        /// </summary>
        void WatchAdditionals()
        {
            Checkbox[] boxes =
            {
                addonCustomClassLibraryEnabled, addonStatRollHelperEnabled, addonDreamEnabled, addonVrEnabled,
                addonVrShowBody, addonVrWeaponCollision, addonVrBodyCollision, addonNpcMindsEnabled, addonNpcVoicesEnabled,
                addonLiveSkyEnabled, addonLiveSkyLand,
                addonHotkeyBarEnabled, addonHotkeyShow, addonHotkeyPictures
            };
            foreach (Checkbox box in boxes)
            {
                if (box != null)
                    box.OnToggleState += MarkAdditionalsChanged;
            }
            HorizontalSlider[] sliders = { addonStatRollTargetBelowMax, addonVrRenderScale, addonHotkeySize, addonHotkeySlots, addonHotkeyRows };
            foreach (HorizontalSlider slider in sliders)
            {
                if (slider != null)
                    slider.OnScroll += MarkAdditionalsChanged;
            }
        }

        void MarkAdditionalsChanged()
        {
            addonSaveAt = Time.realtimeSinceStartup + 0.4f;
        }

        /// <summary>Called every frame by the window; writes a waiting change of this tab to disk.</summary>
        void SaveAdditionalsWhenChanged()
        {
            if (addonSaveAt < 0 || Time.realtimeSinceStartup < addonSaveAt)
                return;
            addonSaveAt = -1;
            SaveAdditionalsSettings();
            DaggerfallUnity.Settings.SaveSettings();
        }

        Panel CreateAddonContentPanel(Panel parent)
        {
            Panel panel = new Panel();
            panel.Position = Vector2.zero;
            panel.Size = parent.Size;
            parent.Components.Add(panel);
            return panel;
        }

        void AddAddonNavButton(Panel panel, string titleKey, int pageIndex)
        {
            Button button = DaggerfallUI.AddButton(new Vector2(0, y), new Vector2(panel.Size.x, 10), panel);
            button.Label.Text = GetText(titleKey);
            button.Label.TextColor = addonButtonUnselected;
            button.Label.TextScale = itemTextScale;
            button.Label.HorizontalAlignment = HorizontalAlignment.Left;
            button.BackgroundColor = new Color(0f, 0.35f, 0f, 0.35f);
            button.Outline.Enabled = true;
            button.ToolTip = defaultToolTip;
            button.ToolTipText = GetInfo(titleKey);
            int index = pageIndex;
            button.OnMouseClick += (sender, pos) => SelectAddonPage(index);
            addonPageButtons.Add(button);
            y += itemSpacing + 4;
        }

        void SelectAddonPage(int index)
        {
            if (index < 0 || index >= addonPages.Count)
                return;

            addonPages[currentAddonPage].Enabled = false;
            if (currentAddonPage < addonPageButtons.Count)
                addonPageButtons[currentAddonPage].Label.TextColor = addonButtonUnselected;

            currentAddonPage = index;
            addonPages[currentAddonPage].Enabled = true;
            if (currentAddonPage < addonPageButtons.Count)
                addonPageButtons[currentAddonPage].Label.TextColor = addonButtonSelected;
        }

        void BuildCustomClassLibraryPage(Panel panel)
        {
            float localY = 0;
            localY = AddAddonSectionTitle(panel, "addonCustomClassLibrary", localY);
            localY = AddAddonInfo(panel, GetText("addonCustomClassLibraryBlurb"), localY);

            float prevY = y;
            y = localY;
            addonCustomClassLibraryEnabled = AddCheckbox(panel, "addonEnabled", DaggerfallUnity.Settings.CustomClassLibrary);
            y = prevY;
        }

        void BuildStatRollHelperPage(Panel panel)
        {
            float localY = 0;
            localY = AddAddonSectionTitle(panel, "addonStatRollHelper", localY);
            localY = AddAddonInfo(panel, GetText("addonStatRollHelperBlurb"), localY);

            float prevY = y;
            y = localY;
            addonStatRollHelperEnabled = AddCheckbox(panel, "addonEnabled", DaggerfallUnity.Settings.StatRollHelper);

            int maxBelow = StatRollMath.MaxExtra - StatRollMath.MinPool;
            int below = Mathf.Clamp(StatRollStore.Settings.TargetBelowMax, 0, maxBelow);
            addonStatRollTargetBelowMax = AddSlider(panel, "statRollTargetBelowMax", 0, maxBelow, below);
            y = prevY;
        }

        void BuildVirtualRealityPage(Panel panel)
        {
            VRConfig vr = VRSession.Config;
            float localY = 0;
            localY = AddAddonSectionTitle(panel, "addonVirtualReality", localY);
            localY = AddAddonInfo(panel, GetText("addonVirtualRealityBlurb"), localY);

            float prevY = y;
            y = localY;
            // Reason: the box is the saved choice; a shortcut's -vrmode decides only the run it starts
            addonVrEnabled = AddCheckbox(panel, "addonEnabled", vr.EnabledChoice);
            if (vr.EnabledForcedByLaunch)
                AddInfo(panel, GetText(vr.Enabled ? "vrForcedOn" : "vrForcedOff"), GetText("vrForcedInfo"));
            addonVrShowBody = AddCheckbox(panel, "vrShowBody", vr.ShowBody);
            addonVrWeaponCollision = AddCheckbox(panel, "vrWeaponCollision", vr.WeaponCollision);
            addonVrBodyCollision = AddCheckbox(panel, "vrBodyCollision", vr.BodyCollision);
            int scale = Mathf.RoundToInt(Mathf.Clamp(vr.RenderScale, 0.5f, 2f) * 100f);
            addonVrRenderScale = AddSlider(panel, "vrRenderScale", 50, 200, scale);
            y = prevY;
        }

        void BuildDreamPage(Panel panel)
        {
            float localY = 0;
            localY = AddAddonSectionTitle(panel, "addonDream", localY);
            localY = AddAddonInfo(panel, GetText("addonDreamBlurb"), localY);

            float prevY = y;
            y = localY;
            addonDreamEnabled = AddCheckbox(panel, "addonEnabled", DaggerfallUnity.Settings.DreamGraphics);
            y = prevY;
        }

        float AddAddonSectionTitle(Panel panel, string titleKey, float atY)
        {
            TextLabel textLabel = new TextLabel();
            textLabel.Text = GetText(titleKey);
            textLabel.Position = new Vector2(0, atY);
            textLabel.HorizontalAlignment = HorizontalAlignment.Center;
            panel.Components.Add(textLabel);
            return atY + sectionSpacing;
        }

        float AddAddonInfo(Panel panel, string text, float atY)
        {
            TextLabel textLabel = new TextLabel();
            textLabel.Text = text;
            textLabel.Position = new Vector2(0, atY);
            textLabel.HorizontalAlignment = HorizontalAlignment.Left;
            textLabel.ShadowColor = Color.clear;
            textLabel.TextColor = itemColor;
            textLabel.TextScale = itemTextScale;
            textLabel.MaxWidth = (int)panel.Size.x;
            textLabel.WrapText = true;
            // Reason: without this a line breaks inside a word and can drop a letter ("under / ll settings")
            textLabel.WrapWords = true;
            panel.Components.Add(textLabel);
            // Reason: wrapped blurbs need more vertical space than a single item row
            return atY + itemSpacing * 3;
        }

        void SaveAdditionalsSettings()
        {
            if (addonCustomClassLibraryEnabled != null)
                DaggerfallUnity.Settings.CustomClassLibrary = addonCustomClassLibraryEnabled.IsChecked;

            if (addonStatRollHelperEnabled != null)
                DaggerfallUnity.Settings.StatRollHelper = addonStatRollHelperEnabled.IsChecked;

            if (addonDreamEnabled != null)
                DaggerfallUnity.Settings.DreamGraphics = addonDreamEnabled.IsChecked;

            if (addonStatRollTargetBelowMax != null)
            {
                StatRollStore.Settings.TargetBelowMax = addonStatRollTargetBelowMax.Value;
                StatRollStore.SaveSettings();
            }

            // Reason: before the VR block, whose Save() also writes the sky's distant-land choice
            SaveLiveSkySettings();
            SaveHotkeyBarSettings();

            if (addonVrEnabled != null)
            {
                VRConfig vr = VRSession.Config;
                vr.EnabledChoice = addonVrEnabled.IsChecked;
                vr.ShowBody = addonVrShowBody.IsChecked;
                vr.WeaponCollision = addonVrWeaponCollision.IsChecked;
                vr.BodyCollision = addonVrBodyCollision.IsChecked;
                vr.RenderScale = addonVrRenderScale.Value / 100f;
                vr.Save();
            }

            SaveNpcAddonSettings();
        }
    }
}
