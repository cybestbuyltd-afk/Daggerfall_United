using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Assets.MacadaynuMods.HotkeyBar;
using Assets.Scripts.Game.MacadaynuMods.HotkeyBar;
using Assets.Scripts.MyMods;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;
using FullSerializer;
using Newtonsoft.Json;
using UnityEngine;
using Wenzil.Console;

public partial class HotkeysMod
{
	private void AssignHotkey(KeyCode keyCode, int selectionId, HotkeyType hotkeyType, bool leftHandEquip = false, int? templateId = null)
	{
		EffectBundleSettings val = default(EffectBundleSettings);
		if (hotkeyType == HotkeyType.Spell)
		{
			if (!((DaggerfallEntity)GameManager.Instance.PlayerEntity).GetSpell(selectionId, out val))
			{
				Debug.Log((object)$"Unable to find spell with index: {selectionId}");
				return;
			}
			TextFile.Token[] array = DaggerfallUnity.Instance.TextProvider.CreateTokens(TextFile.Formatting.JustifyCenter, new string[1] { $"{val.Name} has been assigned to Hotkey: {HotkeyKeyName(keyCode)}" });
			DaggerfallMessageBox val2 = new DaggerfallMessageBox(DaggerfallUI.UIManager, DaggerfallMessageBox.CommonMessageBoxButtons.Nothing, array, DaggerfallUI.UIManager.TopWindow, (IMacroContextProvider)null);
			val2.ClickAnywhereToClose = true;
			((DaggerfallPopupWindow)val2).AllowCancel = false;
			((BaseScreenComponent)((UserInterfaceWindow)val2).ParentPanel).BackgroundColor = Color.clear;
			DaggerfallUI.UIManager.PushWindow((IUserInterfaceWindow)(object)val2);
		}
		else
		{
			DaggerfallUnityItem val3 = null;
			DaggerfallUnityItem val4 = null;
			if (hotkeys[keyCode] != null)
			{
				val3 = (leftHandEquip ? ((DaggerfallEntity)GameManager.Instance.PlayerEntity).Items.GetItem((ulong)hotkeys[keyCode].Id) : hoveredItem);
				if (hotkeys[keyCode].LeftHandItemId.HasValue)
				{
					if (val3 != null && (int)ItemEquipTable.GetItemHands(val3) == 2)
					{
						val4 = null;
						hotkeys[keyCode].LeftHandItemId = null;
					}
					else
					{
						val4 = ((DaggerfallEntity)GameManager.Instance.PlayerEntity).Items.GetItem(hotkeys[keyCode].LeftHandItemId.Value);
						if (leftHandEquip && val4.UID == hoveredItem.UID)
						{
							val4 = null;
							hotkeys[keyCode].LeftHandItemId = null;
						}
					}
				}
			}
			List<string> list;
			if ((hotkeys[keyCode] == null && (int)ItemEquipTable.GetItemHands(hoveredItem) == 2) || (val3 != null && (int)ItemEquipTable.GetItemHands(val3) == 2))
			{
				list = new List<string>
				{
					$"Hotkey {HotkeyKeyName(keyCode)} has the following mapping:",
					string.Empty,
					"Both Hands: " + (leftHandEquip ? (hoveredItem.LongName ?? "") : (hoveredItem.LongName ?? ""))
				};
			}
			else if (hotkeyType == HotkeyType.Armor || hotkeyType == HotkeyType.Weapon)
			{
				List<string> obj = new List<string>
				{
					$"Hotkey {HotkeyKeyName(keyCode)} has the following mapping:",
					string.Empty
				};
				object obj2;
				if (!leftHandEquip)
				{
					obj2 = hoveredItem.LongName ?? "";
				}
				else
				{
					obj2 = ((val3 != null) ? val3.LongName : null) ?? "Empty";
					if (obj2 == null)
					{
						obj2 = "";
					}
				}
				obj.Add("Right Hand: " + (string)obj2);
				object obj3;
				if (!leftHandEquip)
				{
					obj3 = ((val4 != null) ? val4.LongName : null) ?? "Empty";
					if (obj3 == null)
					{
						obj3 = "";
					}
				}
				else
				{
					obj3 = hoveredItem.LongName ?? "";
				}
				obj.Add("Left Hand: " + (string)obj3);
				list = obj;
			}
			else
			{
				list = new List<string> { $"{hoveredItem.LongName} has been assigned to Hotkey {HotkeyKeyName(keyCode)}" };
			}
			TextFile.Token[] source = DaggerfallUnity.Instance.TextProvider.CreateTokens(TextFile.Formatting.JustifyCenter, list.ToArray());
			DaggerfallMessageBox val5 = new DaggerfallMessageBox(DaggerfallUI.UIManager, DaggerfallMessageBox.CommonMessageBoxButtons.Nothing, source.ToArray(), DaggerfallUI.UIManager.TopWindow, (IMacroContextProvider)null);
			val5.ClickAnywhereToClose = true;
			((DaggerfallPopupWindow)val5).AllowCancel = false;
			((BaseScreenComponent)((UserInterfaceWindow)val5).ParentPanel).BackgroundColor = Color.clear;
			DaggerfallUI.UIManager.PushWindow((IUserInterfaceWindow)(object)val5);
		}
		if (leftHandEquip)
		{
			hotkeys[keyCode].LeftHandItemId = (ulong)selectionId;
			return;
		}
		KeyValuePair<KeyCode, Hotkey> keyValuePair = hotkeys.FirstOrDefault(delegate(KeyValuePair<KeyCode, Hotkey> x)
		{
			Hotkey value = x.Value;
			if (value != null && value.Id == selectionId)
			{
				Hotkey value2 = x.Value;
				if (value2 != null && value2.Type == hotkeyType)
				{
					Hotkey value3 = x.Value;
					if (value3 == null)
					{
						return true;
					}
					return !value3.LeftHandItemId.HasValue;
				}
			}
			return false;
		});
		if (keyValuePair.Value != null)
		{
			hotkeys[keyValuePair.Key] = null;
		}
		hotkeys[keyCode] = new Hotkey
		{
			Id = selectionId,
			Spell = val,
			Type = hotkeyType,
			TemplateId = templateId,
			LeftHandItemId = hotkeys[keyCode]?.LeftHandItemId
		};
	}

	public void ResizeHotkeyBar()
	{
		if (hotkeyBanks.Count < MaxHotkeyBanks)
		{
			int num = MaxHotkeyBanks - hotkeyBanks.Count;
			for (int i = 0; i < num; i++)
			{
				hotkeyBanks.Add(GetBlankHotkeys());
			}
		}
		for (int j = 0; j < hotkeyBanks.Count; j++)
		{
			hotkeyBanks[j] = hotkeyBanks[j].Take(MaxHotkeyBarSize).ToDictionary((KeyValuePair<KeyCode, Hotkey> x) => x.Key, (KeyValuePair<KeyCode, Hotkey> x) => x.Value);
			if (MaxHotkeyBarSize > hotkeyBanks[j].Count)
			{
				hotkeyBanks[j] = (from kvp in GetBlankHotkeys().Concat(hotkeyBanks[j])
					group kvp.Value by kvp.Key).ToDictionary((IGrouping<KeyCode, Hotkey> g) => g.Key, (IGrouping<KeyCode, Hotkey> g) => g.Last());
			}
		}
		CurrentHotkeyBank = 1;
		hotkeys = hotkeyBanks.First();
	}

	private List<Dictionary<KeyCode, Hotkey>> GetBlankHotkeyBanks()
	{
		List<Dictionary<KeyCode, Hotkey>> list = new List<Dictionary<KeyCode, Hotkey>>();
		for (int i = 0; i < MaxHotkeyBanks; i++)
		{
			list.Add(GetBlankHotkeys());
		}
		return list;
	}

	private Dictionary<KeyCode, Hotkey> GetBlankHotkeys()
	{
		return new Dictionary<KeyCode, Hotkey>
		{
			{
				(KeyCode)49,
				null
			},
			{
				(KeyCode)50,
				null
			},
			{
				(KeyCode)51,
				null
			},
			{
				(KeyCode)52,
				null
			},
			{
				(KeyCode)53,
				null
			},
			{
				(KeyCode)54,
				null
			},
			{
				(KeyCode)55,
				null
			},
			{
				(KeyCode)56,
				null
			},
			{
				(KeyCode)57,
				null
			}
		}.Take(MaxHotkeyBarSize).ToDictionary((KeyValuePair<KeyCode, Hotkey> x) => x.Key, (KeyValuePair<KeyCode, Hotkey> x) => x.Value);
	}

	private void IncrementHotkeyBank()
	{
		if (CurrentHotkeyBank == MaxHotkeyBanks)
		{
			CurrentHotkeyBank = 1;
		}
		else
		{
			CurrentHotkeyBank++;
		}
	}

	private void DecrementHotKeyBank()
	{
		if (CurrentHotkeyBank == 1)
		{
			CurrentHotkeyBank = MaxHotkeyBanks;
		}
		else
		{
			CurrentHotkeyBank--;
		}
	}

	private void OnInstantiatePersistentWindowInstances_ItemHoverHandler()
	{
		DaggerfallUI.Instance.InventoryWindow.OnItemHover += new DaggerfallInventoryWindow.OnItemHoverHandler(ItemHoverHandler);
	}

	private void ItemHoverHandler(DaggerfallUnityItem item, DaggerfallInventoryWindow.ItemHoverLocation loc)
	{
		if ((int)loc == 2 || (int)loc == 1)
		{
			selectionId = (int)item.UID;
			hoveredItem = item;
		}
		else
		{
			selectionId = null;
			hoveredItem = null;
		}
	}

	private void OnInstantiatePersistentWindowInstances_OnInventoryClose()
	{
		((UserInterfaceWindow)DaggerfallUI.Instance.InventoryWindow).OnClose += new UserInterfaceWindow.OnCloseHandler(OnInventoryClose);
	}

	public void OnInventoryClose()
	{
		selectionId = null;
		hoveredItem = null;
	}

	private void OnCastReadySpell(EntityEffectBundle spell)
	{
		if (spellToRearm == null && (int)spell.Settings.TargetType != 0 && (int)spell.Settings.TargetType != 1 && spell.CastByItem == null)
		{
			spellToRearm = spell;
		}
	}

	public void StartGameBehaviour_OnStartGame(object sender, EventArgs e)
	{
		HotkeySettings hotkeySettings = null;
		if (Directory.GetFiles(mod.PersistentDataDirectory, "HotkeySettingsData.json").FirstOrDefault() != null)
		{
			hotkeySettings = JsonConvert.DeserializeObject<HotkeySettings>(File.ReadAllText(Path.Combine(mod.PersistentDataDirectory, "HotkeySettingsData.json")));
		}
		if (hotkeySettings != null)
		{
			HotkeySettingsGUI.LoadHotkeySettings(hotkeySettings);
		}
		List<SpellIconData> list = null;
		if (Directory.GetFiles(mod.PersistentDataDirectory, "SpellIconData.json").FirstOrDefault() != null)
		{
			list = JsonConvert.DeserializeObject<List<SpellIconData>>(File.ReadAllText(Path.Combine(mod.PersistentDataDirectory, "SpellIconData.json")));
		}
		if (list != null)
		{
			EffectBundleSettings[] spells = ((DaggerfallEntity)GameManager.Instance.PlayerEntity).GetSpells();
			int i;
			for (i = 0; i < spells.Length; i++)
			{
				SpellIconData spellIconData = list.FirstOrDefault((SpellIconData x) => (x.StandardSpellIndex.HasValue && x.StandardSpellIndex == spells[i].StandardSpellIndex) || (!x.StandardSpellIndex.HasValue && x.SpellName == spells[i].Name));
				if (spellIconData != null)
				{
					spells[i].Icon = spellIconData.SpellIcon;
					((DaggerfallEntity)GameManager.Instance.PlayerEntity).SetSpell(i, spells[i]);
				}
			}
		}
		panel.InitIcons();
		panel.UpdateIcons();
	}

	private static void DFModMessageReceiver(string message, object data, DFModMessageCallback callBack)
	{
		if (!(message == "RegisterHotkey"))
		{
			if (message == "GetMaxHotkeyBarSize")
			{
				if (callBack != null)
				{
					callBack.Invoke(message, (object)instance.MaxHotkeyBarSize);
				}
			}
			else if (callBack != null)
			{
				callBack.Invoke(message, (object)"Unknown message");
			}
			return;
		}
		if (!(data is Tuple<KeyCode, int, string> value))
		{
			if (callBack != null)
			{
				callBack.Invoke(message, (object)"Invalid arguments, expected Tuple<KeyCode, int, string>");
			}
			return;
		}
		var (keyCode, num, text) = value.ToValueTuple();
		if (!Enum.TryParse<HotkeyType>(text, out var result))
		{
			if (callBack != null)
			{
				callBack.Invoke(message, (object)("Invalid hotkey type '" + text + "'"));
			}
			return;
		}
		instance.AssignHotkey(keyCode, num, result);
		if (callBack != null)
		{
			callBack.Invoke(message, (object)null);
		}
	}

	public object NewSaveData()
	{
		List<Dictionary<KeyCode, Hotkey>> list = new List<Dictionary<KeyCode, Hotkey>>();
		for (int i = 0; i < MaxHotkeyBanks; i++)
		{
			list.Add(GetBlankHotkeys());
		}
		return new HotkeysSaveData
		{
			HotKeyBanksSerialized = list,
			HotKeySettings = HotkeySettingsGUI.GetHotkeySettings()
		};
	}

	public object GetSaveData()
	{
		string path = Path.Combine(mod.PersistentDataDirectory, "HotkeySettingsData.json");
		string contents = JsonConvert.SerializeObject((object)HotkeySettingsGUI.GetHotkeySettings());
		File.WriteAllText(path, contents);
		List<SpellIconData> list = new List<SpellIconData>();
		if (Directory.GetFiles(mod.PersistentDataDirectory, "SpellIconData.json").FirstOrDefault() != null)
		{
			list = JsonConvert.DeserializeObject<List<SpellIconData>>(File.ReadAllText(Path.Combine(mod.PersistentDataDirectory, "SpellIconData.json")));
		}
		foreach (SpellIconData spellBookSpell in GetSpellbookIconData())
		{
			if (spellBookSpell.StandardSpellIndex.HasValue)
			{
				if (list.FirstOrDefault((SpellIconData x) => x.StandardSpellIndex == spellBookSpell.StandardSpellIndex) != null)
				{
					list.FirstOrDefault((SpellIconData x) => x.StandardSpellIndex == spellBookSpell.StandardSpellIndex).SpellIcon = spellBookSpell.SpellIcon;
				}
				else
				{
					list.Add(spellBookSpell);
				}
			}
			else if (list.FirstOrDefault((SpellIconData x) => x.SpellName == spellBookSpell.SpellName) != null)
			{
				list.FirstOrDefault((SpellIconData x) => x.SpellName == spellBookSpell.SpellName).SpellIcon = spellBookSpell.SpellIcon;
			}
			else
			{
				list.Add(spellBookSpell);
			}
		}
		File.WriteAllText(Path.Combine(mod.PersistentDataDirectory, "SpellIconData.json"), JsonConvert.SerializeObject((object)list));
		return new HotkeysSaveData
		{
			HotKeyBanksSerialized = hotkeyBanks,
			HotKeySettings = HotkeySettingsGUI.GetHotkeySettings()
		};
	}

	public void RestoreSaveData(object saveData)
	{
		HotkeysSaveData hotkeysSaveData = (HotkeysSaveData)saveData;
		if (hotkeysSaveData.HotKeyBanksSerialized != null)
		{
			MaxHotkeyBanks = hotkeysSaveData.HotKeyBanksSerialized.Count;
			MaxHotkeyBarSize = hotkeysSaveData.HotKeyBanksSerialized.First().Count;
			hotkeyBanks = hotkeysSaveData.HotKeyBanksSerialized.Take(MaxHotkeyBanks).ToList();
			if (hotkeysSaveData.HotKeySettings != null)
			{
				HotkeySettingsGUI.LoadHotkeySettings(hotkeysSaveData.HotKeySettings);
				return;
			}
			HotkeySettingsGUI.LoadDefaultHotkeySettings(MaxHotkeyBarSize, MaxHotkeyBanks);
			ResizeHotkeyBar();
			panel.InitIcons();
			panel.UpdateIcons();
		}
		else
		{
			hotkeyBanks = GetBlankHotkeyBanks();
			hotkeys = GetBlankHotkeys();
		}
	}

	public List<SpellIconData> GetSpellbookIconData()
	{
		List<SpellIconData> list = new List<SpellIconData>();
		EffectBundleSettings[] spells = ((DaggerfallEntity)GameManager.Instance.PlayerEntity).GetSpells();
		foreach (EffectBundleSettings val in spells)
		{
			list.Add(new SpellIconData
			{
				StandardSpellIndex = val.StandardSpellIndex,
				IconIndex = val.IconIndex,
				SpellIcon = val.Icon,
				SpellName = val.Name
			});
		}
		return list;
	}

	// Reason: KeyCode.Alpha1.ToString() is "Alpha1"; the message only wants the digit
	static string HotkeyKeyName(KeyCode keyCode)
	{
		string name = keyCode.ToString();
		return name.Substring(name.Length - 1);
	}
}
