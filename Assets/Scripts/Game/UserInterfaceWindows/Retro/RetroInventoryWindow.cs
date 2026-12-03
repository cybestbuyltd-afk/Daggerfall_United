// Project:         Daggerfall United
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           The inventory in the New Classic look.

using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Utility;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.UserInterface;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// The inventory laid out as in the design picture: four tabs along the top, the worn trinkets on the left,
    /// the figure in the snowy town, the pack as a grid of two by six, the six action buttons, what lies on the
    /// ground (or in the wagon or a chest) on the right, and a panel that tells about the thing under the pointer.
    /// Reason: built on the game's own inventory, which keeps doing all the work (equipping, dropping, wagon,
    /// loot, quick-bar keys); this class puts its controls where the design has them and paints the new look
    /// under them. All positions are pixels of the design picture (1672 x 941).
    /// </summary>
    public class RetroInventoryWindow : DaggerfallInventoryWindow
    {
        static readonly float[] rowTops = { 0, 81, 165, 246, 328, 406 };
        static readonly float[] rowHeights = { 73, 76, 73, 74, 70, 60 };

        readonly RetroButton[] tabLooks = new RetroButton[4];
        readonly RetroButton[] actionLooks = new RetroButton[6];
        RetroLabel weightText, infoTitle, infoBody;
        Panel infoPicture, figureBox;
        Texture2D heap;

        public RetroInventoryWindow(IUserInterfaceManager uiManager, DaggerfallBaseWindow previous = null)
            : base(uiManager, previous)
        {
            NativePanel.Size = new Vector2(RetroUI.NativeWidth, RetroUI.NativeHeight);

            // Reason: the game's window places its controls by these; given in design pixels they land on the new layout
            weaponsAndArmorRect = RetroUI.R(35, 8, 465, 50);
            magicItemsRect = RetroUI.R(510, 8, 368, 50);
            clothingAndMiscRect = RetroUI.R(886, 8, 410, 50);
            ingredientsRect = RetroUI.R(1303, 8, 336, 50);
            wagonButtonRect = RetroUI.R(1115, 100, 170, 60);
            infoButtonRect = RetroUI.R(1115, 180, 170, 60);
            equipButtonRect = RetroUI.R(1115, 268, 170, 66);
            removeButtonRect = RetroUI.R(1115, 362, 170, 59);
            useButtonRect = RetroUI.R(1115, 445, 170, 58);
            goldButtonRect = RetroUI.R(1115, 528, 170, 60);
            localTargetIconRect = RetroUI.R(820, 96, 250, 150);
            remoteTargetIconRect = RetroUI.R(1335, 88, 290, 158);
            itemInfoPanelRect = new Rect(-4000, -4000, 37, 32);
            exitButtonRect = RetroUI.R(1430, 782, 206, 88);
        }

        // Reason: this is the first thing the game's window does when it is built, so what is added here lies under all its controls
        protected override void LoadTextures()
        {
            // The two moving pictures the game's window shows on things (coins on stolen goods, sparkle on magic ones)
            coinsAnimation = ImageReader.GetImageData(coinsAnimTextureName, 6, 0, true, false, true);
            magicAnimation = ImageReader.GetImageData(magicAnimTextureName, 5, 0, true, false, true);
            heap = RetroUI.Tex("GroundPile");

            ParentPanel.BackgroundColor = Color.black;
            NativePanel.Components.Add(new RetroImage("InventoryDesk", RetroUI.R(0, 0, RetroUI.RefWidth, RetroUI.RefHeight)));

            Rect[] tabs = { weaponsAndArmorRect, magicItemsRect, clothingAndMiscRect, ingredientsRect };
            string[] tabWords = { "retroWeapons", "retroMagic", "retroClothing", "retroIngredients" };
            for (int i = 0; i < 4; i++)
                tabLooks[i] = Look("Tab", tabWords[i], tabs[i], 31);

            Rect[] actions = { wagonButtonRect, infoButtonRect, equipButtonRect, removeButtonRect, useButtonRect, goldButtonRect };
            string[] actionWords = { "retroWagon", "retroInfo", "retroEquip", "retroRemove", "retroUse", "retroGoldButton" };
            for (int i = 0; i < 6; i++)
                actionLooks[i] = Look("Button", actionWords[i], actions[i], 29);

            weightText = new RetroLabel("", RetroUI.R(752, 80, 300, 36), 28);
            NativePanel.Components.Add(weightText);
            infoPicture = DaggerfallUI.AddPanel(RetroUI.R(752, 760, 150, 120), NativePanel);
            infoPicture.BackgroundTextureLayout = BackgroundLayout.ScaleToFit;
            infoTitle = new RetroLabel("", RetroUI.R(934, 754, 470, 36), 31);
            NativePanel.Components.Add(infoTitle);
            infoBody = new RetroLabel("", RetroUI.R(943, 791, 460, 100), 22, TextAnchor.UpperLeft);
            infoBody.Heavy = false;
            NativePanel.Components.Add(infoBody);
        }

        protected override void Setup()
        {
            base.Setup();
            NativePanel.BackgroundTexture = null;

            // The figure: no backdrop of its own (the town is part of the desk picture), fitted into the frame, feet on the snow.
            // Reason: a component can only be made smaller by fitting it into a box that is measured in screen
            // pixels, so the figure moves into such a box; PlaceFigure keeps the box on the frame of the picture.
            paperDoll.ShowBackground = false;
            NativePanel.Components.Remove(paperDoll);
            figureBox = new Panel();
            ParentPanel.Components.Add(figureBox);
            figureBox.Components.Add(paperDoll);
            paperDoll.Position = Vector2.zero;
            paperDoll.AutoSize = AutoSizeModes.ScaleToFit;
            paperDoll.HorizontalAlignment = HorizontalAlignment.Center;
            paperDoll.VerticalAlignment = VerticalAlignment.Bottom;
            PlaceFigure();

            // The twelve trinket slots, two to a row under their headings
            float[] tops = { 139, 278, 414, 547, 671, 801 };
            for (int i = 0; i < accessoryButtons.Length; i++)
            {
                if (accessoryButtons[i] == null)
                    continue;
                Rect rect = RetroUI.R(i % 2 == 0 ? 50 : 151, tops[i / 2], 80, 70);
                accessoryButtons[i].Position = rect.position;
                accessoryButtons[i].Size = rect.size;
            }

            // Reason: the pack is the leather satchel of the desk picture; only the weight is written, in the new lettering
            localTargetIconLabel.Enabled = false;
            UpdateLocalTargetIcon();
            UpdateRemoteTargetIcon();
            SelectTabPage(selectedTabPage);
            SelectActionMode(selectedActionMode);

            // Reason: the game's window only tells about the thing under the pointer when its own small panel is switched on
            if (itemInfoPanelLabel == null)
            {
                localItemListScroller.OnItemHover += UpdateItemInfoPanel;
                remoteItemListScroller.OnItemHover += UpdateItemInfoPanel;
            }
        }

        protected override void SetupItemListScrollers()
        {
            localItemListScroller = Grid(725, 50, 310, new float[] { 0, 158 }, new float[] { 149, 151 });
            localItemListScroller.OnItemClick += LocalItemListScroller_OnItemLeftClick;
            localItemListScroller.OnItemRightClick += LocalItemListScroller_OnItemRightClick;
            localItemListScroller.OnItemMiddleClick += LocalItemListScroller_OnItemMiddleClick;
            remoteItemListScroller = Grid(1303, 51, 294, new float[] { 0, 142 }, new float[] { 132, 151 });
            remoteItemListScroller.OnItemClick += RemoteItemListScroller_OnItemLeftClick;
            remoteItemListScroller.OnItemRightClick += RemoteItemListScroller_OnItemRightClick;
            remoteItemListScroller.OnItemMiddleClick += RemoteItemListScroller_OnItemMiddleClick;
            SetRemoteItemsAnimation();
            if (itemInfoPanelLabel != null)
            {
                localItemListScroller.OnItemHover += LocalItemListScroller_OnHover;
                remoteItemListScroller.OnItemHover += RemoteItemListScroller_OnHover;
            }
        }

        /// <summary>Turns to a tab by its place, as a click on it does (picture tests).</summary>
        public void ShowTab(int tab)
        {
            SelectTabPage((TabPages)tab);
        }

        /// <summary>
        /// Does to a thing of the pack what a click on it does in the mode the window is in (picture tests).
        /// Returns what was clicked, or null when the list is shorter.
        /// </summary>
        public string ClickListed(int index)
        {
            List<DaggerfallUnityItem> items = localItemListScroller.Items;
            if (items == null || index < 0 || index >= items.Count)
                return null;
            string name = items[index].LongName;
            LocalItemListScroller_OnItemLeftClick(items[index]);
            return name;
        }

        void PlaceFigure()
        {
            if (figureBox == null)
                return;
            Rect native = NativePanel.Rectangle;
            float unit = NativePanel.LocalScale.y * RetroUI.Unit;
            figureBox.Position = new Vector2(Mathf.Round(native.x + 266 * unit), Mathf.Round(native.y + 84 * unit));
            figureBox.Size = new Vector2(Mathf.Round(439 * unit), Mathf.Round(785 * unit));
        }

        // A list of things as a grid of two by six that turns with the arrows on its left
        ItemListScroller Grid(float x, float listX, float listWidth, float[] columns, float[] widths)
        {
            Rect[] cells = new Rect[12];
            for (int i = 0; i < 12; i++)
                cells[i] = RetroUI.R(columns[i % 2], rowTops[i / 2], widths[i % 2], rowHeights[i / 2]);
            TextLabel template = new TextLabel();
            template.HorizontalAlignment = HorizontalAlignment.Left;
            template.VerticalAlignment = VerticalAlignment.Top;
            template.TextScale = 0.75f;
            ItemListScroller list = new ItemListScroller(6, 2, RetroUI.R(listX, 0, listWidth, 467), cells, template, defaultToolTip, 1, 0.75f);
            list.Position = RetroUI.R(x, 253, 0, 0).position;
            list.Size = RetroUI.R(0, 0, listX + listWidth, 467).size;
            list.BackgroundColourHandler = ItemBackgroundColourHandler;
            list.ForegroundAnimationHandler = MagicItemForegroundAnimationHander;
            list.ForegroundAnimationDelay = magicAnimationDelay;
            // Reason: the arrows are part of the desk picture; the list's own would be drawn over them
            list.HideArrowPictures();
            NativePanel.Components.Add(list);
            return list;
        }

        public override void Update()
        {
            base.Update();
            PlaceFigure();
            if (actionLooks[0] != null)
                actionLooks[0].Selected = usingWagon;
        }

        protected override void SelectTabPage(TabPages tabPage)
        {
            base.SelectTabPage(tabPage);
            for (int i = 0; i < 4; i++)
                if (tabLooks[i] != null)
                    tabLooks[i].Selected = i == (int)tabPage;
            ShowInfo(null, null);
        }

        protected override void SelectActionMode(ActionModes mode)
        {
            base.SelectActionMode(mode);
            if (actionLooks[1] == null)
                return;
            actionLooks[1].Selected = mode == ActionModes.Info;
            actionLooks[2].Selected = mode == ActionModes.Equip;
            actionLooks[3].Selected = mode == ActionModes.Remove;
            actionLooks[4].Selected = mode == ActionModes.Use;
        }

        protected override void UpdateLocalTargetIcon()
        {
            base.UpdateLocalTargetIcon();
            localTargetIconPanel.BackgroundTexture = null;
            if (weightText != null)
                weightText.Text = localTargetIconLabel.Text;
        }

        protected override void UpdateRemoteTargetIcon()
        {
            base.UpdateRemoteTargetIcon();
            // Reason: bare ground is the heap of the design; a wagon, a chest or a chosen marker keeps the game's own picture
            Texture2D ground = DaggerfallUnity.ItemHelper.GetContainerImage(InventoryContainerImages.Ground).texture;
            if (heap != null && remoteTargetType == RemoteTargetTypes.Dropped && remoteTargetIconPanel.BackgroundTexture == ground)
                remoteTargetIconPanel.BackgroundTexture = heap;
        }

        protected override void UpdateItemInfoPanel(DaggerfallUnityItem item)
        {
            Texture2D picture = item != null ? DaggerfallUnity.Instance.ItemHelper.GetInventoryImage(item).texture : null;
            if (infoPicture != null)
                infoPicture.BackgroundTexture = picture;
            base.UpdateItemInfoPanel(item);
        }

        protected override void UpdateItemInfoPanel(TextFile.Token[] tokens)
        {
            // What the game says about the thing, line by line: the first line is its name
            List<string> lines = new List<string>();
            string line = "";
            foreach (TextFile.Token token in tokens)
            {
                if (!string.IsNullOrEmpty(token.text))
                    line += token.text.Replace(kgSrc, kgRep).Replace(damSrc, damRep).Replace(arSrc, arRep);
                else if (line.Length > 0)
                {
                    lines.Add(line.Trim());
                    line = "";
                }
            }
            if (line.Trim().Length > 0)
                lines.Add(line.Trim());
            string title = lines.Count > 0 ? lines[0] : null;
            if (lines.Count > 0)
                lines.RemoveAt(0);
            ShowInfo(title, string.Join("\n", lines.ToArray()));

            if (itemInfoPanelLabel != null)
                base.UpdateItemInfoPanel(tokens);
        }

        /// <summary>Writes the panel under the pack (picture tests).</summary>
        public void ShowNamed(string title, string body)
        {
            ShowInfo(title, body);
        }

        void ShowInfo(string title, string body)
        {
            if (infoTitle == null)
                return;
            infoTitle.Text = title;
            infoBody.Text = body;
            // Reason: a long name, such as a book and who wrote it, takes a second line, and the worth and weight move down under it
            bool two = !string.IsNullOrEmpty(title) && RetroUI.TextWidth(title, 31f, true) > 470f;
            float font = 31f;
            if (two && RetroUI.TextHeight(title, 31f, 470f, true) > 68f)
                font = 24f;
            infoTitle.FontSize = font;
            infoTitle.Wrap = two;
            infoTitle.Anchor = two ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft;
            Rect titleRect = RetroUI.R(934, two ? 748 : 754, 470, two ? 68 : 36);
            infoTitle.Position = titleRect.position;
            infoTitle.Size = titleRect.size;
            Rect bodyRect = RetroUI.R(943, two ? 818 : 791, 460, 80);
            infoBody.Position = bodyRect.position;
            infoBody.Size = bodyRect.size;
            if (title == null)
                infoPicture.BackgroundTexture = null;
        }

        // The picture of a tab or button; the game's own unseen button lies over it and takes the click
        RetroButton Look(string kind, string textKey, Rect rect, float fontSize)
        {
            RetroButton look = new RetroButton(kind, RetroUI.T(textKey), rect, fontSize);
            NativePanel.Components.Add(look);
            return look;
        }
    }
}
