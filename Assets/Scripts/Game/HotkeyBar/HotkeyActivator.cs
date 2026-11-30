using System.Collections.Generic;
using System.Linq;
using Assets.Scripts.Game.MacadaynuMods.HotkeyBar;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Formulas;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Utility;
using UnityEngine;

namespace Assets.MacadaynuMods.HotkeyBar
{
	public static class HotkeyActivator
	{
		public static void ActivateHotKey(KeyCode keyCode)
		{
			Hotkey hotkey = HotkeysMod.instance.hotkeys[keyCode];
			if (hotkey != null)
			{
				switch (hotkey.Type)
				{
				case HotkeyType.Weapon:
					EquipWeapon((ulong)hotkey.Id, hotkey.LeftHandItemId);
					break;
				case HotkeyType.Potion:
					UsePotion((ulong)hotkey.Id);
					break;
				case HotkeyType.Spell:
					SetSpellReady(hotkey.Spell);
					break;
				case HotkeyType.Horse:
				case HotkeyType.Cart:
					ToggleMount(hotkey.Type);
					break;
				case HotkeyType.EnchantedItem:
					UseEnchantedItem((ulong)hotkey.Id);
					break;
				case HotkeyType.LightSource:
					UseLightSource(hotkey.TemplateId);
					break;
				case HotkeyType.Book:
					UseBook((ulong)hotkey.Id);
					break;
				case HotkeyType.Spellbook:
					UseSpellbook((ulong)hotkey.Id);
					break;
				case HotkeyType.Drug:
					UseDrug((ulong)hotkey.Id);
					break;
				case HotkeyType.CampingEquipment:
					UseItemByTemplateIndex((ItemGroups)9, 530, useBestConditionFirst: false);
					break;
				case HotkeyType.Meat:
					UseItemByTemplateIndex((ItemGroups)9, 537, useBestConditionFirst: true);
					break;
				case HotkeyType.GenericItem:
					UseItem((ulong)hotkey.Id);
					break;
				case HotkeyType.UsableUselessItem2:
				case HotkeyType.Map:
				case HotkeyType.Oil:
					break;
				}
			}
		}

		private static void EquipWeapon(ulong itemId, ulong? leftHandItemId)
		{
			HotkeysMod.instance.spellToRearm = null;
			DaggerfallUnityItem item = ((DaggerfallEntity)GameManager.Instance.PlayerEntity).Items.GetItem(itemId);
			if (item == null || item.currentCondition <= 0)
			{
				return;
			}
			bool flag = false;
			if ((item.GetWeaponSkillUsed() & (int)((DaggerfallEntity)GameManager.Instance.PlayerEntity).Career.ForbiddenProficiencies) != 0)
			{
				flag = true;
			}
			else if (((1 << item.NativeMaterialValue) & (int)((DaggerfallEntity)GameManager.Instance.PlayerEntity).Career.ForbiddenMaterials) != 0)
			{
				flag = true;
			}
			if (flag)
			{
				DaggerfallUI.MessageBox("Your class prohibits you from equipping this weapon.", false, (IMacroContextProvider)null);
				return;
			}
			bool hasReadySpell = GameManager.Instance.PlayerEffectManager.HasReadySpell;
			GameManager.Instance.PlayerEffectManager.AbortReadySpell();
			DaggerfallUnityItem val = null;
			if (leftHandItemId.HasValue)
			{
				val = ((DaggerfallEntity)GameManager.Instance.PlayerEntity).Items.GetItem(leftHandItemId.Value);
			}
			if (((DaggerfallEntity)GameManager.Instance.PlayerEntity).ItemEquipTable.IsEquipped(item) && (val == null || (int)ItemEquipTable.GetItemHands(item) == 2 || ((DaggerfallEntity)GameManager.Instance.PlayerEntity).ItemEquipTable.IsEquipped(val)))
			{
				if (hasReadySpell)
				{
					if (GameManager.Instance.WeaponManager.Sheathed)
					{
						GameManager.Instance.WeaponManager.ToggleSheath();
					}
				}
				else
				{
					GameManager.Instance.WeaponManager.ToggleSheath();
				}
				return;
			}
			if (HotkeySettingsGUI.useEquipDelayTimes)
			{
				SetEquipDelayTime(item, val);
			}
			DaggerfallUnityItem val2 = ((DaggerfallEntity)GameManager.Instance.PlayerEntity).ItemEquipTable.UnequipItem((EquipSlots)19);
			if (val2 != null)
			{
				((DaggerfallEntity)GameManager.Instance.PlayerEntity).UpdateEquippedArmorValues(val2, false);
			}
			DaggerfallUnityItem val3 = ((DaggerfallEntity)GameManager.Instance.PlayerEntity).ItemEquipTable.UnequipItem((EquipSlots)21);
			if (val3 != null)
			{
				((DaggerfallEntity)GameManager.Instance.PlayerEntity).UpdateEquippedArmorValues(val3, false);
			}
			EquipItem(item);
			if (val != null)
			{
				EquipItem(val);
			}
			if (GameManager.Instance.WeaponManager.Sheathed)
			{
				GameManager.Instance.WeaponManager.ToggleSheath();
			}
		}

		private static void EquipItem(DaggerfallUnityItem item)
		{
			List<DaggerfallUnityItem> list = ((DaggerfallEntity)GameManager.Instance.PlayerEntity).ItemEquipTable.EquipItem(item, true, true);
			if (list == null)
			{
				return;
			}
			foreach (DaggerfallUnityItem item2 in list)
			{
				((DaggerfallEntity)GameManager.Instance.PlayerEntity).UpdateEquippedArmorValues(item2, false);
			}
			((DaggerfallEntity)GameManager.Instance.PlayerEntity).UpdateEquippedArmorValues(item, true);
		}

		private static void SetEquipDelayTime(DaggerfallUnityItem newRightHandItem, DaggerfallUnityItem newLeftHandItem)
		{
			int num = 0;
			int num2 = 0;
			PlayerEntity playerEntity = GameManager.Instance.PlayerEntity;
			DaggerfallUnityItem item = ((DaggerfallEntity)playerEntity).ItemEquipTable.GetItem((EquipSlots)19);
			DaggerfallUnityItem item2 = ((DaggerfallEntity)playerEntity).ItemEquipTable.GetItem((EquipSlots)21);
			if (item != newRightHandItem)
			{
				if (item != null)
				{
					num = WeaponManager.EquipDelayTimes[item.GroupIndex];
				}
				if (newRightHandItem != null)
				{
					num += WeaponManager.EquipDelayTimes[newRightHandItem.GroupIndex];
					string localizedText = TextManager.Instance.GetLocalizedText("equippingWeapon", (TextCollections)0, false);
					localizedText = localizedText.Replace("%s", newRightHandItem.ItemTemplate.name);
					DaggerfallUI.Instance.PopupMessage(localizedText);
				}
			}
			if (item2 != newLeftHandItem)
			{
				if (item2 != null)
				{
					num2 = WeaponManager.EquipDelayTimes[item2.GroupIndex];
				}
				if (newLeftHandItem != null)
				{
					num2 += WeaponManager.EquipDelayTimes[newLeftHandItem.GroupIndex];
				}
			}
			WeaponManager weaponManager = GameManager.Instance.WeaponManager;
			weaponManager.EquipCountdownRightHand += (float)num;
			WeaponManager weaponManager2 = GameManager.Instance.WeaponManager;
			weaponManager2.EquipCountdownLeftHand += (float)num2;
		}

		private static void UsePotion(ulong itemId)
		{
			DaggerfallUnityItem item = ((DaggerfallEntity)GameManager.Instance.PlayerEntity).Items.GetItem(itemId);
			if (item != null)
			{
				GameManager.Instance.PlayerEffectManager.DrinkPotion(item);
				((DaggerfallEntity)GameManager.Instance.PlayerEntity).Items.RemoveOne(item);
			}
		}

		private static void UseEnchantedItem(ulong itemId)
		{
			DaggerfallUnityItem item = ((DaggerfallEntity)GameManager.Instance.PlayerEntity).Items.GetItem(itemId);
			if (item != null && item.currentCondition > 0)
			{
				GameManager.Instance.PlayerEffectManager.DoItemEnchantmentPayloads((EnchantmentPayloadFlags)2, item, ((DaggerfallEntity)GameManager.Instance.PlayerEntity).Items, (DaggerfallEntityBehaviour)null, 0);
			}
		}

		private static void UseBook(ulong itemId)
		{
			DaggerfallUnityItem item = ((DaggerfallEntity)GameManager.Instance.PlayerEntity).Items.GetItem(itemId);
			if (item != null)
			{
				DaggerfallUI.Instance.BookReaderWindow.OpenBook(item);
				if (DaggerfallUI.Instance.BookReaderWindow.IsBookOpen)
				{
					DaggerfallUI.PostMessage("dfuiOpenBookReaderWindow");
					return;
				}
				DaggerfallMessageBox val = new DaggerfallMessageBox(DaggerfallUI.UIManager, (IUserInterfaceWindow)null, false, -1);
				val.SetText(TextManager.Instance.GetLocalizedText("bookUnavailable", (TextCollections)0, false), (IMacroContextProvider)null);
				val.ClickAnywhereToClose = true;
				DaggerfallUI.UIManager.PushWindow((IUserInterfaceWindow)(object)val);
			}
		}

		private static void UseSpellbook(ulong itemId)
		{
			if (((DaggerfallEntity)GameManager.Instance.PlayerEntity).Items.GetItem(itemId) != null)
			{
				if (((DaggerfallEntity)GameManager.Instance.PlayerEntity).SpellbookCount() == 0)
				{
					TextFile.Token[] rSCTokens = DaggerfallUnity.Instance.TextProvider.GetRSCTokens(12);
					DaggerfallMessageBox val = new DaggerfallMessageBox(DaggerfallUI.UIManager, (IUserInterfaceWindow)null, false, -1);
					val.SetTextTokens(rSCTokens, (IMacroContextProvider)null, true);
					val.ClickAnywhereToClose = true;
					val.Show();
				}
				else
				{
					DaggerfallUI.UIManager.PostMessage("dfuiOpenSpellBookWindow");
				}
			}
		}

		private static void UseDrug(ulong itemId)
		{
			DaggerfallUnityItem item = ((DaggerfallEntity)GameManager.Instance.PlayerEntity).Items.GetItem(itemId);
			if (item != null && item.currentCondition > 0)
			{
				FormulaHelper.InflictPoison((DaggerfallEntity)(object)GameManager.Instance.PlayerEntity, (DaggerfallEntity)(object)GameManager.Instance.PlayerEntity, (Poisons)(item.TemplateIndex + 66), true);
				((DaggerfallEntity)GameManager.Instance.PlayerEntity).Items.RemoveItem(item);
			}
		}

		private static void UseLightSource(int? templateId)
		{
			if (!templateId.HasValue)
			{
				return;
			}
			List<DaggerfallUnityItem> source = ((DaggerfallEntity)GameManager.Instance.PlayerEntity).Items.SearchItems((ItemGroups)9, templateId.Value);
			if (source.Any())
			{
				DaggerfallUnityItem val = source.OrderBy((DaggerfallUnityItem x) => x.ConditionPercentage).First();
				if (val == null)
				{
					return;
				}
				if (val.currentCondition > 0)
				{
					PlayerEntity playerEntity = GameManager.Instance.PlayerEntity;
					if (playerEntity.LightSource == val)
					{
						playerEntity.LightSource = null;
					}
					else
					{
						playerEntity.LightSource = val;
					}
				}
				else
				{
					DaggerfallUI.MessageBox(TextManager.Instance.GetLocalizedText("lightEmpty", (TextCollections)0, false), false, (IMacroContextProvider)(object)val);
				}
			}
			else
			{
				DaggerfallUI.MessageBox("You have none left in your inventory", false, (IMacroContextProvider)null);
			}
		}

		private static void UseItem(ulong itemId)
		{
			DaggerfallUnityItem item = ((DaggerfallEntity)GameManager.Instance.PlayerEntity).Items.GetItem(itemId);
			if (item != null && item.currentCondition > 0)
			{
				ItemHelper.ItemUseHandler val;
				if ((!DaggerfallUnity.Instance.ItemHelper.GetItemUseHandler(item.TemplateIndex, out val) || !val.Invoke(item, ((DaggerfallEntity)GameManager.Instance.PlayerEntity).Items)) && !item.UseItem(((DaggerfallEntity)GameManager.Instance.PlayerEntity).Items))
				{
					DaggerfallUI.MessageBox("You cannot use the " + item.LongName, false, (IMacroContextProvider)null);
				}
			}
			else
			{
				DaggerfallUI.MessageBox("You have none left in your inventory", false, (IMacroContextProvider)null);
			}
		}

		private static void UseItemByTemplateIndex(ItemGroups itemGroup, int templateIndex, bool useBestConditionFirst)
		{
			DaggerfallUnityItem itemByTemplateIndex = GetItemByTemplateIndex(itemGroup, templateIndex, useBestConditionFirst);
			if (itemByTemplateIndex != null)
			{
				UseItem(itemByTemplateIndex.UID);
			}
			else
			{
				DaggerfallUI.MessageBox("You have none left in your inventory", false, (IMacroContextProvider)null);
			}
		}

		private static void SetSpellReady(EffectBundleSettings spellSettings)
		{
			if (GameManager.Instance.PlayerEffectManager.HasReadySpell && ((object)GameManager.Instance.PlayerEffectManager.ReadySpell.Settings/*cast due to .constrained prefix*/).Equals((object)spellSettings))
			{
				GameManager.Instance.PlayerEffectManager.AbortReadySpell();
				return;
			}
			EntityEffectManager playerEffectManager = GameManager.Instance.PlayerEffectManager;
			if (playerEffectManager != null)
			{
				playerEffectManager.SetReadySpell(new EntityEffectBundle(spellSettings, GameManager.Instance.PlayerEntityBehaviour), false);
			}
		}

		private static void ToggleMount(HotkeyType hotkeyType)
		{
			if (GameManager.Instance.IsPlayerInside)
			{
				DaggerfallUI.MessageBox(TextManager.Instance.GetLocalizedText("cannotChangeTransportationIndoors", (TextCollections)0, false), false, (IMacroContextProvider)null);
				return;
			}
			TransportModes transportMode = GameManager.Instance.TransportManager.TransportMode;
			if (hotkeyType == HotkeyType.Horse)
			{
				if ((int)transportMode == 1)
				{
					GameManager.Instance.TransportManager.TransportMode = (TransportModes)0;
				}
				else
				{
					GameManager.Instance.TransportManager.TransportMode = (TransportModes)1;
				}
			}
			if (hotkeyType == HotkeyType.Cart)
			{
				if ((int)transportMode == 2)
				{
					GameManager.Instance.TransportManager.TransportMode = (TransportModes)0;
				}
				else
				{
					GameManager.Instance.TransportManager.TransportMode = (TransportModes)2;
				}
			}
		}

		private static DaggerfallUnityItem GetItemByTemplateIndex(ItemGroups itemGroup, int templateIndex, bool useBestConditionFirst)
		{
			List<DaggerfallUnityItem> source = ((DaggerfallEntity)GameManager.Instance.PlayerEntity).Items.SearchItems(itemGroup, templateIndex);
			if (source.Any())
			{
				IOrderedEnumerable<DaggerfallUnityItem> source2 = source.OrderByDescending((DaggerfallUnityItem x) => x.currentCondition);
				if (useBestConditionFirst)
				{
					return source2.First();
				}
				return source2.Last();
			}
			Debug.Log((object)"None found in your inventory");
			return null;
		}
	}
}
