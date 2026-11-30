// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           The panel over the VR bag: the inventory's four tabs (weapons and armour, magic items,
//                  clothing and misc, ingredients) filtered exactly like DaggerfallInventoryWindow, a grid of item
//                  pictures with stack counts, page arrows and the name of the item under the finger or laser.
//                  Equipped items are left out, as in the inventory list. Hit testing is in panel space (metres).
//

using System.Collections.Generic;
using DaggerfallWorkshop.Game.Items;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public class VRBagPanel
    {
        public const int None = -1;
        public const int FirstTab = 0;
        public const int FirstCell = 10;
        public const int PreviousPage = 30;
        public const int NextPage = 31;

        const int columns = 5;
        const int gridRows = 3;
        const int cellCount = columns * gridRows;
        const float cellSize = 0.058f;
        const float cellSpacing = 0.064f;
        const float refreshInterval = 0.25f;
        static readonly string[] tabNames = { "Weapons", "Magic", "Clothes", "Ingred." };
        static readonly Vector2 tabSize = new Vector2(0.078f, 0.024f);
        static readonly Vector2 arrowSize = new Vector2(0.05f, 0.022f);
        static readonly Vector2 panelSize = new Vector2(0.35f, 0.3f);
        static readonly float[] rowY = { 0.072f, 0.008f, -0.056f };
        const float tabY = 0.122f, nameY = -0.097f, pageY = -0.125f, arrowX = 0.13f;

        // Tints multiply the leather textures from VRBagLook
        static readonly Color buttonColor = new Color(0.42f, 0.31f, 0.17f, 1f);
        static readonly Color activeColor = new Color(0.8f, 0.6f, 0.26f, 1f);
        static readonly Color hoverColor = new Color(0.64f, 0.48f, 0.24f, 1f);
        static readonly Color cellColor = new Color(0.75f, 0.75f, 0.75f, 1f);
        // Reason: above 1 so the slot lights up gold; if a GPU clamps it, it is still brighter than cellColor
        static readonly Color cellHoverColor = new Color(1.6f, 1.3f, 0.75f, 1f);
        static readonly Color textColor = new Color(0.95f, 0.88f, 0.7f, 1f);

        class Cell
        {
            public Material Background;
            public Material IconMaterial;
            public Transform Icon;
            public VRHudText Count;
            public DaggerfallUnityItem Item;
        }

        public Transform Root { get; private set; }

        readonly Material[] tabMaterials = new Material[tabNames.Length];
        readonly VRHudText[] tabTexts = new VRHudText[tabNames.Length];
        readonly Cell[] cells = new Cell[cellCount];
        readonly Material[] arrowMaterials = new Material[2];
        readonly VRHudText[] arrowTexts = new VRHudText[2];
        readonly VRHudText nameText;
        readonly VRHudText pageText;
        readonly List<DaggerfallUnityItem> filtered = new List<DaggerfallUnityItem>();
        int tab;
        int page;
        int hover = None;
        string message;
        float messageUntil;
        float nextRefresh;

        public VRBagPanel(Transform parent)
        {
            Root = new GameObject("VR Bag Panel").transform;
            Root.SetParent(parent, false);
            GameObject background = VRMaterials.CreateQuad("Panel", Root, VRMaterials.CreateOverlay(Color.white, VRBagLook.PanelTexture(), 10));
            background.transform.localPosition = new Vector3(0f, 0f, 0.002f);
            background.transform.localScale = new Vector3(panelSize.x, panelSize.y, 1f);

            for (int i = 0; i < tabNames.Length; i++)
                tabMaterials[i] = MakeButton("Tab " + tabNames[i], TabCentre(i), tabSize, out tabTexts[i]);
            for (int i = 0; i < cellCount; i++)
                cells[i] = MakeCell(i);
            arrowMaterials[0] = MakeButton("Previous", new Vector2(-arrowX, pageY), arrowSize, out arrowTexts[0]);
            arrowMaterials[1] = MakeButton("Next", new Vector2(arrowX, pageY), arrowSize, out arrowTexts[1]);
            nameText = new VRHudText("Bag Item Name", Root, 0.012f, VRHudText.Align.Center, 14);
            nameText.Transform.localPosition = new Vector3(0f, nameY, 0f);
            pageText = new VRHudText("Bag Page", Root, 0.011f, VRHudText.Align.Center, 14);
            pageText.Transform.localPosition = new Vector3(0f, pageY, 0f);
        }

        Material MakeButton(string name, Vector2 centre, Vector2 size, out VRHudText text)
        {
            Material material = VRMaterials.CreateOverlay(buttonColor, VRBagLook.ButtonTexture(), 11);
            GameObject quad = VRMaterials.CreateQuad(name, Root, material);
            quad.transform.localPosition = new Vector3(centre.x, centre.y, 0.001f);
            quad.transform.localScale = new Vector3(size.x, size.y, 1f);
            text = new VRHudText("Label " + name, Root, 0.011f, VRHudText.Align.Center, 14);
            text.Transform.localPosition = new Vector3(centre.x, centre.y, 0f);
            return material;
        }

        Cell MakeCell(int index)
        {
            Vector2 centre = CellCentre(index);
            Cell cell = new Cell { Background = VRMaterials.CreateOverlay(cellColor, VRBagLook.SlotTexture(), 11) };
            GameObject back = VRMaterials.CreateQuad("Cell " + index, Root, cell.Background);
            back.transform.localPosition = new Vector3(centre.x, centre.y, 0.001f);
            back.transform.localScale = new Vector3(cellSize, cellSize, 1f);
            cell.IconMaterial = VRMaterials.CreateOverlay(Color.white, null, 12);
            cell.Icon = VRMaterials.CreateQuad("Icon " + index, Root, cell.IconMaterial).transform;
            cell.Icon.localPosition = new Vector3(centre.x, centre.y, 0.0005f);
            // Reason: RefreshItems only touches slots whose item changed, so an empty slot must start hidden,
            // or its untextured 1 m quad covers the whole panel in white
            cell.Icon.gameObject.SetActive(false);
            cell.Count = new VRHudText("Count " + index, Root, 0.009f, VRHudText.Align.Right, 14);
            cell.Count.Transform.localPosition = new Vector3(centre.x + cellSize * 0.45f, centre.y - cellSize * 0.36f, 0f);
            return cell;
        }

        static Vector2 TabCentre(int i)
        {
            return new Vector2((i - (tabNames.Length - 1) * 0.5f) * (tabSize.x + 0.004f), tabY);
        }

        static Vector2 CellCentre(int i)
        {
            return new Vector2((i % columns - (columns - 1) * 0.5f) * cellSpacing, rowY[i / columns]);
        }

        public void SetActive(bool active)
        {
            if (Root.gameObject.activeSelf != active)
                Root.gameObject.SetActive(active);
            if (active)
                nextRefresh = 0f;
        }

        /// <summary>What is at a point on the panel: a tab, a cell, a page arrow, or None.</summary>
        public int HitTest(Vector3 local)
        {
            for (int i = 0; i < tabNames.Length; i++)
            {
                if (Inside(local, TabCentre(i), tabSize))
                    return FirstTab + i;
            }
            for (int i = 0; i < cellCount; i++)
            {
                if (Inside(local, CellCentre(i), new Vector2(cellSpacing, cellSpacing)))
                    return FirstCell + i;
            }
            if (Inside(local, new Vector2(-arrowX, pageY), arrowSize))
                return PreviousPage;
            if (Inside(local, new Vector2(arrowX, pageY), arrowSize))
                return NextPage;
            return None;
        }

        /// <summary>Whether a point in panel space lies on the panel's background.</summary>
        public static bool Contains(Vector3 local)
        {
            return Inside(local, Vector2.zero, panelSize);
        }

        static bool Inside(Vector3 local, Vector2 centre, Vector2 size)
        {
            return Mathf.Abs(local.x - centre.x) < size.x * 0.5f && Mathf.Abs(local.y - centre.y) < size.y * 0.5f;
        }

        public static bool IsButton(int id)
        {
            return id >= FirstTab && id < FirstTab + tabNames.Length || id == PreviousPage || id == NextPage;
        }

        public DaggerfallUnityItem ItemAt(int id)
        {
            int index = id - FirstCell;
            return index >= 0 && index < cellCount ? cells[index].Item : null;
        }

        /// <summary>Tabs and page arrows.</summary>
        public void Press(int id)
        {
            if (id >= FirstTab && id < FirstTab + tabNames.Length)
            {
                tab = id - FirstTab;
                page = 0;
            }
            else if (id == PreviousPage)
                page--;
            else if (id == NextPage)
                page++;
            nextRefresh = 0f;
        }

        public void SetHover(int id)
        {
            hover = id;
        }

        public void ShowMessage(string text)
        {
            message = text;
            messageUntil = Time.unscaledTime + 2.5f;
        }

        /// <summary>Refreshes the item list a few times a second (items change while open) and redraws labels every frame.</summary>
        public void Update()
        {
            if (Time.unscaledTime >= nextRefresh)
            {
                nextRefresh = Time.unscaledTime + refreshInterval;
                RefreshItems();
            }
            Redraw();
        }

        /// <summary>Button colours and labels; needs no game state, so the editor preview can call it too.</summary>
        public void Redraw()
        {
            for (int i = 0; i < tabNames.Length; i++)
            {
                tabMaterials[i].color = i == tab ? activeColor : hover == FirstTab + i ? hoverColor : buttonColor;
                // Reason: Set redraws only when the shared font atlas was rebuilt; without it labels turn into stray glyphs
                tabTexts[i].Set(tabNames[i], textColor);
            }
            for (int i = 0; i < 2; i++)
            {
                arrowMaterials[i].color = hover == PreviousPage + i ? hoverColor : buttonColor;
                arrowTexts[i].Set(i == 0 ? "<" : ">", textColor);
            }
            for (int i = 0; i < cellCount; i++)
            {
                Cell cell = cells[i];
                cell.Background.color = cell.Item != null && hover == FirstCell + i ? cellHoverColor : cellColor;
                cell.Count.Set(cell.Item != null && cell.Item.stackCount > 1 ? cell.Item.stackCount.ToString() : string.Empty, textColor);
            }

            DaggerfallUnityItem hovered = ItemAt(hover);
            string name = Time.unscaledTime < messageUntil ? message : hovered != null ? hovered.LongName : string.Empty;
            nameText.Set(name, textColor);
            int pages = Mathf.Max(1, (filtered.Count + cellCount - 1) / cellCount);
            pageText.Set(string.Format("{0} / {1}", page + 1, pages), textColor);
        }

        void RefreshItems()
        {
            filtered.Clear();
            ItemCollection items = GameManager.Instance.PlayerEntity.Items;
            for (int i = 0; i < items.Count; i++)
            {
                DaggerfallUnityItem item = items.GetItem(i);
                if (item != null && !item.IsEquipped && InTab(item, tab))
                    filtered.Add(item);
            }
            int pages = Mathf.Max(1, (filtered.Count + cellCount - 1) / cellCount);
            page = (page % pages + pages) % pages;

            ItemHelper helper = DaggerfallUnity.Instance.ItemHelper;
            for (int i = 0; i < cellCount; i++)
            {
                int index = page * cellCount + i;
                DaggerfallUnityItem item = index < filtered.Count ? filtered[index] : null;
                Cell cell = cells[i];
                if (item == cell.Item)
                    continue;
                cell.Item = item;
                ImageData image = item != null ? helper.GetInventoryImage(item) : default(ImageData);
                bool hasIcon = item != null && image.texture;
                cell.Icon.gameObject.SetActive(hasIcon);
                if (!hasIcon)
                    continue;
                image.texture.filterMode = FilterMode.Point;
                cell.IconMaterial.mainTexture = image.texture;
                // Reason: item pictures have all kinds of sizes; fit the longer side to the cell, keeping the shape
                float aspect = image.height > 0 ? (float)image.width / image.height : 1f;
                float fit = cellSize * 0.9f;
                cell.Icon.localScale = aspect >= 1f ? new Vector3(fit, fit / aspect, 1f) : new Vector3(fit * aspect, fit, 1f);
            }
        }

        /// <summary>Same split as DaggerfallInventoryWindow.AddLocalItem.</summary>
        static bool InTab(DaggerfallUnityItem item, int tab)
        {
            bool weaponOrArmour = item.ItemGroup == ItemGroups.Weapons || item.ItemGroup == ItemGroups.Armor;
            bool spellbook = item.IsOfTemplate((int)MiscItems.Spellbook);
            switch (tab)
            {
                case 0: return weaponOrArmour && !item.IsEnchanted;
                case 1: return item.IsEnchanted || spellbook;
                case 2: return !weaponOrArmour && !item.IsEnchanted && !item.IsIngredient && !spellbook;
                default: return item.IsIngredient && !item.IsEnchanted;
            }
        }
    }
}
