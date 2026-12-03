// Project:         Daggerfall United
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           The spellbook in the New Classic look: an open grimoire on a slate desk.

using UnityEngine;
using Assets.Scripts.MyMods;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.UserInterface;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// The spellbook as an open book: the spells listed on the left page, which turns by pages when there are
    /// more than fit, the chosen spell on the right page (name and spell points on a plaque, its three pictures,
    /// one engraving shared by every spell, what it does), and Delete, Up, Sort, Down, Exit along the bottom.
    /// With a spell seller the first button buys and the middle ones show the price and the player's gold.
    /// Reason: built on the game's own spellbook (with its quick-bar keys), which keeps doing all the work:
    /// this class only makes the things that window expects and puts them where the design has them.
    /// All positions are pixels of the design picture (1672 x 941).
    /// </summary>
    public class RetroSpellBookWindow : HotkeysSpellBookWindow
    {
        const int rows = 10;

        RetroLabel nameText, pointsText, costText, goldText, pageLabel;
        readonly RetroLabel[] effectTexts = new RetroLabel[3];
        RetroImage engraving;
        RetroButton listUp, listDown;

        public RetroSpellBookWindow(IUserInterfaceManager uiManager, DaggerfallBaseWindow previous = null, bool buyMode = false)
            : base(uiManager, previous, buyMode)
        {
            NativePanel.Size = new Vector2(RetroUI.NativeWidth, RetroUI.NativeHeight);
        }

        protected override void LoadTextures()
        {
            // Reason: the stone picture of the old book is not shown here
        }

        protected override void SetupMain()
        {
            ParentPanel.BackgroundColor = Color.black;
            mainPanel = DaggerfallUI.AddPanel(RetroUI.R(0, 0, RetroUI.RefWidth, RetroUI.RefHeight), NativePanel);
            mainPanel.Components.Add(new RetroImage("GrimoireDesk", RetroUI.R(0, 0, RetroUI.RefWidth, RetroUI.RefHeight)));

            // The game's list keeps the spells, the choice and the keys; it stands off the screen and
            // RetroSpellList shows what it holds
            spellsListBox = new ListBox();
            spellsListBox.Position = new Vector2(-4000, -4000);
            spellsListBox.Size = new Vector2(110, 130);
            spellsListBox.RowsDisplayed = rows;
            spellsListBox.OnSelectItem += SpellsListBox_OnSelectItem;
            if (!buyMode)
                spellsListBox.OnUseSelectedItem += SpellsListBox_OnUseSelectedItem;
            spellsListBox.AlwaysAcceptKeyboardInput = true;
            mainPanel.Components.Add(spellsListBox);

            RetroSpellList list = new RetroSpellList(spellsListBox, RetroUI.R(312, 156, 474, rows * RetroSpellList.Pitch), rows);
            if (buyMode)
                list.OnMouseDoubleClick += BuyButton_OnMouseClick;
            else
                list.OnMouseDoubleClick += (sender, position) => SpellsListBox_OnUseSelectedItem();
            mainPanel.Components.Add(list);

            // Reason: the old window's scroll bar is still told about every change, so it has to be there
            spellsListScrollBar = new VerticalScrollBar();
            spellsListScrollBar.OnScroll += SpellsListScrollBar_OnScroll;

            // Reason: one engraving for every spell. A picture for each spell, or even each element, cannot be drawn for a whole book.
            engraving = new RetroImage("EngravingMagic", RetroUI.R(872, 280, 658, 270));
            engraving.Enabled = false;
            mainPanel.Components.Add(engraving);

            spellEffectPanels = new Panel[3];
            for (int i = 0; i < 3; i++)
            {
                spellEffectPanels[i] = DaggerfallUI.AddPanel(RetroUI.R(990, 578 + i * 30, 440, 30), mainPanel);
                spellEffectPanels[i].Name = "effect" + (i + 1) + "Panel";
                spellEffectPanels[i].OnMouseClick += SpellEffectPanelClick;
                effectTexts[i] = new RetroLabel("", RetroUI.R(990, 578 + i * 30, 440, 30), 30, TextAnchor.MiddleCenter);
                effectTexts[i].Color = RetroUI.Ink;
                effectTexts[i].Shadow = false;
                effectTexts[i].Wrap = true;
                mainPanel.Components.Add(effectTexts[i]);
            }
        }

        protected override void SetupButtons()
        {
            if (!buyMode)
            {
                deleteButton = Cell("retroDelete", 110, 285, DaggerfallShortcut.Buttons.SpellbookDelete);
                deleteButton.OnMouseClick += DeleteButton_OnMouseClick;
                upButton = Cell("retroUp", 473, 201, DaggerfallShortcut.Buttons.SpellbookUp);
                upButton.OnMouseClick += SwapButton_OnMouseClick;
                sortButton = Cell("retroSort", 733, 205, DaggerfallShortcut.Buttons.SpellbookSort);
                sortButton.OnMouseClick += SortButton_OnMouseClick;
                downButton = Cell("retroDown", 1000, 208, DaggerfallShortcut.Buttons.SpellbookDown);
                downButton.OnMouseClick += SwapButton_OnMouseClick;
            }
            else
            {
                buyButton = Cell("retroBuy", 110, 285, DaggerfallShortcut.Buttons.SpellbookBuy);
                buyButton.OnMouseClick += BuyButton_OnMouseClick;
                costText = new RetroLabel("", RetroUI.R(473, 853, 465, 59), 32, TextAnchor.MiddleCenter);
                mainPanel.Components.Add(costText);
                goldText = new RetroLabel("", RetroUI.R(1000, 853, 208, 59), 32, TextAnchor.MiddleCenter);
                mainPanel.Components.Add(goldText);
            }
            exitButton = Cell("retroExitSmall", 1279, 282, DaggerfallShortcut.Buttons.SpellbookExit);
            exitButton.OnMouseClick += ExitButton_OnMouseClick;
            exitButton.OnKeyboardEvent += ExitButton_OnKeyboardEvent;

            // Turning the list when it is longer than the page
            upArrowButton = listUp = Arrow("ArrowUp", 754, 112);
            upArrowButton.OnMouseClick += UpArrowButton_OnMouseClick;
            downArrowButton = listDown = Arrow("ArrowDown", 754, 676);
            downArrowButton.OnMouseClick += DownArrowButton_OnMouseClick;

            // The page number sits in the blank of the left page, above the flowers
            pageLabel = new RetroLabel("", RetroUI.R(360, 742, 360, 36), 28, TextAnchor.MiddleCenter);
            pageLabel.Color = RetroUI.Ink;
            pageLabel.Heavy = false;
            pageLabel.Shadow = false;
            mainPanel.Components.Add(pageLabel);
        }

        protected override void SetupIcons()
        {
            spellIconPanel = Picture(962, 106);
            spellIconPanel.ToolTipText = TextManager.Instance.GetLocalizedText("selectIcon");
            spellIconPanel.OnMouseClick += SpellIconPanel_OnMouseClick;
            spellTargetIconPanel = Picture(1143, 119);
            spellElementIconPanel = Picture(1335, 107);
        }

        protected override void SetupLabels()
        {
            // Reason: the game's window writes into these; they are read every frame and shown in the new lettering
            spellNameLabel = new TextLabel();
            spellPointsLabel = new TextLabel();
            spellCostLabel = new TextLabel();
            goldLabel = new TextLabel();
            spellEffectLabels = new TextLabel[6];
            for (int i = 0; i < spellEffectLabels.Length; i++)
                spellEffectLabels[i] = new TextLabel();
            if (buyMode)
                UpdateGold();

            nameText = new RetroLabel("", RetroUI.R(918, 70, 420, 50), 42);
            mainPanel.Components.Add(nameText);
            pointsText = new RetroLabel("", RetroUI.R(1230, 70, 256, 50), 42, TextAnchor.MiddleRight);
            mainPanel.Components.Add(pointsText);
            if (!buyMode)
            {
                RetroButton rename = new RetroButton("Button", "", RetroUI.R(903, 70, 420, 50));
                rename.Frameless = true;
                rename.OnMouseClick += SpellNameLabel_OnMouseClick;
                mainPanel.Components.Add(rename);
            }
        }

        public override void Update()
        {
            base.Update();
            if (!IsSetup || nameText == null)
                return;

            FitSpellName(spellNameLabel.Text);
            pointsText.Text = buyMode ? "" : spellPointsLabel.Text;
            if (buyMode)
            {
                costText.Text = string.Format(RetroUI.T("retroCost"), spellCostLabel.Text);
                goldText.Text = string.Format(RetroUI.T("retroGoldHave"), goldLabel.Text);
            }
            int pages = Mathf.Max(1, (spellsListBox.Count + rows - 1) / rows);
            int page = spellsListBox.Count == 0 ? 0 : Mathf.Clamp(spellsListBox.ScrollIndex / rows, 0, pages - 1);
            pageLabel.Text = string.Format(RetroUI.T("retroSpellPage"), page + 1, pages);
            pageLabel.Enabled = spellsListBox.Count > 0;
            listUp.Enabled = listDown.Enabled = true;
            listUp.Disabled = page <= 0;
            listDown.Disabled = page >= pages - 1;

            // One effect is written large on two lines, as in the design; two or three get a line each
            int count = 0;
            for (int i = 0; i < 3; i++)
                if (!string.IsNullOrEmpty(spellEffectLabels[i * 2].Text))
                    count++;
            for (int i = 0; i < 3; i++)
            {
                string group = spellEffectLabels[i * 2].Text, kind = spellEffectLabels[i * 2 + 1].Text;
                bool has = !string.IsNullOrEmpty(group);
                effectTexts[i].Enabled = spellEffectPanels[i].Enabled = has;
                if (!has)
                    continue;
                bool alone = count == 1;
                float height = alone ? 90 : 90f / count;
                Rect rect = RetroUI.R(990, 578 + (alone ? 0 : i * height), 440, height);
                effectTexts[i].Position = spellEffectPanels[i].Position = rect.position;
                effectTexts[i].Size = spellEffectPanels[i].Size = rect.size;
                effectTexts[i].FontSize = alone ? 38 : count == 2 ? 32 : 27;
                effectTexts[i].Text = string.IsNullOrEmpty(kind) ? group : alone ? group + "\n" + kind : group + " \u2013 " + kind;
            }

            engraving.Enabled = spellsListBox.SelectedIndex >= 0 && spellIconPanel.Enabled;
        }

        // A long spell name wraps under itself, and stops short of the spell-point numbers on the same plaque
        void FitSpellName(string text)
        {
            const float wide = 290f;
            nameText.Text = text;
            bool two = !string.IsNullOrEmpty(text) && RetroUI.TextWidth(text, 42f, true) > wide;
            float font = two ? 28f : 42f;
            if (two && RetroUI.TextHeight(text, 28f, wide, true) > 80f)
                font = 22f;
            nameText.Wrap = two;
            nameText.FontSize = font;
            nameText.Anchor = two ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft;
            Rect rect = RetroUI.R(918, two ? 64 : 70, wide, two ? 86 : 50);
            nameText.Position = rect.position;
            nameText.Size = rect.size;
        }

        protected override void UpdateSelection()
        {
            // Reason: the old scroll bar clamps the list and would pull the last page back over the one before it
            int sel = spellsListBox.SelectedIndex;
            int pageScroll = sel >= 0 ? (sel / rows) * rows : (spellsListBox.ScrollIndex / rows) * rows;
            base.UpdateSelection();
            spellsListBox.ScrollIndex = pageScroll;
        }

        protected override void UpArrowButton_OnMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            TurnPage(-1);
        }

        protected override void DownArrowButton_OnMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            TurnPage(1);
        }

        void TurnPage(int step)
        {
            int count = spellsListBox.Count;
            int pages = Mathf.Max(1, (count + rows - 1) / rows);
            int page = Mathf.Clamp(spellsListBox.ScrollIndex / rows + step, 0, pages - 1);
            int index = page * rows;
            if (index == spellsListBox.ScrollIndex)
                return;
            spellsListBox.ScrollIndex = index;
            DaggerfallUI.Instance.PlayOneShot(SoundClips.PageTurn);
        }

        /// <summary>The page numbers written on the left page (picture tests).</summary>
        public string PageText
        {
            get { return pageLabel == null ? "" : pageLabel.Text; }
        }

        /// <summary>Turns the left page (picture tests). Returns how many pages the book has.</summary>
        public int ShowPage(int page)
        {
            int pages = Mathf.Max(1, (spellsListBox.Count + rows - 1) / rows);
            page = Mathf.Clamp(page, 0, pages - 1);
            spellsListBox.ScrollIndex = page * rows;
            return pages;
        }

        /// <summary>
        /// Adds copies of the first spell so a picture run can turn a page. Nothing is written to the save.
        /// Returns how many spells the book then holds.
        /// </summary>
        public int AddPictureSpells(int extra)
        {
            EffectBundleSettings[] owned = GameManager.Instance.PlayerEntity.GetSpells();
            if (owned == null || owned.Length == 0)
                return spellsListBox.Count;
            for (int n = 0; n < extra; n++)
            {
                EffectBundleSettings copy = owned[0];
                copy.Name = "The Long Spell of Page Turning " + (n + 1);
                GameManager.Instance.PlayerEntity.AddSpell(copy);
            }
            RefreshSpellsList(false);
            spellsListBox.ScrollIndex = 0;
            if (spellsListBox.Count > 0)
                spellsListBox.SelectedIndex = 0;
            UpdateSelection();
            return spellsListBox.Count;
        }

        /// <summary>Turns the book to a spell of the list by its place (picture tests).</summary>
        public void ChooseSpell(int index)
        {
            if (index >= 0 && index < spellsListBox.Count)
                spellsListBox.SelectIndex(index);
        }

        // A button of the bottom row: its frame is part of the desk picture, so only the word and the light under the pointer are drawn
        RetroButton Cell(string textKey, float x, float width, DaggerfallShortcut.Buttons key)
        {
            RetroButton button = new RetroButton("Button", RetroUI.T(textKey), RetroUI.R(x + 6, 859, width - 12, 47), 36);
            button.Frameless = true;
            button.Hotkey = DaggerfallShortcut.GetBinding(key);
            mainPanel.Components.Add(button);
            return button;
        }

        RetroButton Arrow(string picture, float x, float y)
        {
            RetroButton button = new RetroButton("Slot", "", RetroUI.R(x, y, 34, 34));
            button.Icon = RetroUI.Tex(picture);
            mainPanel.Components.Add(button);
            return button;
        }

        // One of the three framed pictures of the chosen spell (the frames are part of the desk picture)
        Panel Picture(float x, float width)
        {
            Panel panel = DaggerfallUI.AddPanel(RetroUI.R(x, 165, width, 97), mainPanel);
            panel.BackgroundTextureLayout = BackgroundLayout.StretchToFill;
            panel.ToolTip = defaultToolTip;
            return panel;
        }
    }
}
