// Project:         Daggerfall Unity VR
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Equip and use items outside the inventory window (holsters and the bag), following the same
//                  rules as DaggerfallInventoryWindow.EquipItem / UseItem: broken and forbidden equipment is
//                  refused with Daggerfall's own messages, potions are drunk, books and the spellbook open.
//                  Items those rules don't cover here say to use the inventory instead.
//

using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using UnityEngine;

namespace DaggerfallWorkshop.Game.VR
{
    public static class VRItemActions
    {
        const int itemBrokenTextId = 29;
        const int forbiddenEquipmentTextId = 1068;
        const int noSpellsTextId = 12;

        static PlayerEntity Player { get { return GameManager.Instance.PlayerEntity; } }

        public static bool CanEquip(DaggerfallUnityItem item)
        {
            return item != null && Player.ItemEquipTable.GetEquipSlot(item) != EquipSlots.None &&
                   !(item.ItemGroup == ItemGroups.Weapons && item.TemplateIndex == (int)Weapons.Arrow);
        }

        public static bool IsHolsterable(DaggerfallUnityItem item)
        {
            return item != null && item.ItemGroup == ItemGroups.Weapons && item.TemplateIndex != (int)Weapons.Arrow;
        }

        /// <summary>Equips like the inventory does; a weapon is also drawn and becomes the weapon in use.</summary>
        public static bool Equip(DaggerfallUnityItem item)
        {
            if (!CanEquip(item))
                return false;
            PlayerEntity player = Player;
            if (item.currentCondition < 1)
            {
                DaggerfallUI.MessageBox(itemBrokenTextId, item);
                return false;
            }
            if (IsForbidden(item, player))
            {
                DaggerfallUI.MessageBox(forbiddenEquipmentTextId);
                return false;
            }

            System.Collections.Generic.List<DaggerfallUnityItem> unequipped = player.ItemEquipTable.EquipItem(item);
            if (unequipped == null)
                return false;
            foreach (DaggerfallUnityItem old in unequipped)
                player.UpdateEquippedArmorValues(old, false);
            player.UpdateEquippedArmorValues(item, true);

            if (item.ItemGroup == ItemGroups.Weapons)
            {
                WeaponManager weapons = GameManager.Instance.WeaponManager;
                // Reason: a one-handed weapon goes to the left hand when the right is taken (and bows can be left-handed);
                // the hand it went to becomes the hand in use, so the new weapon is the one drawn
                weapons.UsingRightHand = !DaggerfallUnityItem.CompareItems(player.ItemEquipTable.GetItem(EquipSlots.LeftHand), item);
                weapons.Sheathed = false;
            }
            return true;
        }

        /// <summary>Takes an equipped item off; it stays in the inventory.</summary>
        public static void Unequip(DaggerfallUnityItem item)
        {
            PlayerEntity player = Player;
            if (item == null || !item.IsEquipped)
                return;
            if (player.ItemEquipTable.UnequipItem(item.EquipSlot) != null)
                player.UpdateEquippedArmorValues(item, false);
        }

        /// <summary>Uses an item from the player's inventory. Returns false when it has to be used from the inventory window.</summary>
        public static bool Use(DaggerfallUnityItem item)
        {
            PlayerEntity player = Player;
            ItemCollection items = player.Items;
            if (item.UseItem(items))
                return true;

            ItemHelper.ItemUseHandler handler;
            if (DaggerfallUnity.Instance.ItemHelper.GetItemUseHandler(item.TemplateIndex, out handler) && handler(item, items))
                return true;

            if (item.IsQuestItem)
                return false;
            if (item.IsPotion)
            {
                GameManager.Instance.PlayerEffectManager.DrinkPotion(item);
                items.RemoveOne(item);
                return true;
            }
            if (item.ItemGroup == ItemGroups.Books && !item.IsArtifact)
            {
                DaggerfallUI.Instance.BookReaderWindow.OpenBook(item);
                if (DaggerfallUI.Instance.BookReaderWindow.IsBookOpen)
                    DaggerfallUI.PostMessage(DaggerfallUIMessages.dfuiOpenBookReaderWindow);
                else
                    DaggerfallUI.MessageBox(TextManager.Instance.GetLocalizedText("bookUnavailable"));
                return true;
            }
            if (item.TemplateIndex == (int)MiscItems.Spellbook)
            {
                if (player.SpellbookCount() == 0)
                    DaggerfallUI.MessageBox(noSpellsTextId);
                else
                    DaggerfallUI.UIManager.PostMessage(DaggerfallUIMessages.dfuiOpenSpellBookWindow);
                return true;
            }
            if (item.ItemGroup == ItemGroups.Drugs)
            {
                // Drug poison IDs are 136 through 139, template indexes 78 through 81
                FormulaHelper.InflictPoison(player, player, (Poisons)item.TemplateIndex + 66, true);
                items.RemoveItem(item);
                return true;
            }
            if (item.IsLightSource)
            {
                string key = item.currentCondition <= 0 ? "lightEmpty" : player.LightSource == item ? "lightDouse" : "lightLight";
                if (item.currentCondition > 0)
                    player.LightSource = player.LightSource == item ? null : item;
                DaggerfallUI.MessageBox(TextManager.Instance.GetLocalizedText(key), false, item);
                return true;
            }
            return false;
        }

        static bool IsForbidden(DaggerfallUnityItem item, PlayerEntity player)
        {
            if (item.ItemGroup == ItemGroups.Armor)
            {
                if (item.IsShield)
                    return ((1 << (item.TemplateIndex - (int)Armor.Buckler)) & (int)player.Career.ForbiddenShields) != 0;
                if (((1 << (item.NativeMaterialValue >> 8)) & (int)player.Career.ForbiddenArmors) != 0)
                    return true;
                return (item.NativeMaterialValue >> 8) == 2 &&
                       ((1 << (item.NativeMaterialValue & 0xFF)) & (int)player.Career.ForbiddenMaterials) != 0;
            }
            if (item.ItemGroup == ItemGroups.Weapons)
            {
                if ((item.GetWeaponSkillUsed() & (int)player.Career.ForbiddenProficiencies) != 0)
                    return true;
                return ((1 << item.NativeMaterialValue) & (int)player.Career.ForbiddenMaterials) != 0;
            }
            return false;
        }

        /// <summary>Short message near the hands (Daggerfall's HUD text line).</summary>
        public static void Say(string text)
        {
            DaggerfallUI.AddHUDText(text);
            Debug.Log("DaggerfallVR: " + text);
        }
    }
}
