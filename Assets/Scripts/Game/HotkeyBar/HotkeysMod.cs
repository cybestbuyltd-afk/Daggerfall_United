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

public partial class HotkeysMod : MonoBehaviour, IHasModSaveData
{
	[fsObject("v1", new Type[] { })]
	public class HotkeysSaveData
	{
		public List<Dictionary<KeyCode, Hotkey>> HotKeyBanksSerialized;

		public HotkeySettings HotKeySettings;
	}

	public class HotkeyEventArgs : EventArgs
	{
		public KeyCode HotKeyCode { get; set; }

		public HotkeyEventArgs(KeyCode hotKeyCode)
		{
			HotKeyCode = hotKeyCode;
		}
	}

	private GameObject console;

	private ConsoleController consoleController;

	public static Mod mod;

	public static HotkeysMod instance;

	public DaggerfallUnityItem hoveredItem;

	public int? selectionId;

	public Dictionary<KeyCode, Hotkey> hotkeys;

	public EntityEffectBundle spellToRearm;

	public int MaxHotkeyBarSize = 9;

	public int MaxHotkeyBanks = 1;

	public bool InvertScrollOrder;

	public List<Dictionary<KeyCode, Hotkey>> hotkeyBanks;

	public int CurrentHotkeyBank = 1;

	public HotkeysPanel panel;

	public GameObject panelController;

	private bool checkingForPause;

	bool uiReady;

	public Type SaveDataType => typeof(HotkeysSaveData);

	public event EventHandler OnHotkeyPressed;

	public event EventHandler OnCloseSettings;

	[Invoke(StateManager.StateTypes.Start)]
	public static void Init(InitParams initParams)
	{
		instance = new GameObject("HotkeysMod").AddComponent<HotkeysMod>();
		mod = initParams.Mod;
		mod.SaveDataInterface = (IHasModSaveData)(object)instance;
		mod.MessageReceiver = new DFModMessageReceiver(DFModMessageReceiver);
		mod.IsReady = true;
	}

	private void Start()
	{
		console = GameObject.Find("Console");
		if (console != null)
			consoleController = console.GetComponent<ConsoleController>();
		if (hotkeyBanks == null)
			hotkeyBanks = GetBlankHotkeyBanks();
		hotkeys = hotkeyBanks.ElementAt(CurrentHotkeyBank - 1);
		UIWindowFactory.RegisterCustomUIWindow(UIWindowType.SpellBook, typeof(HotkeysSpellBookWindow));
		StartGameBehaviour.OnStartGame = (EventHandler)Delegate.Combine(StartGameBehaviour.OnStartGame, new EventHandler(StartGameBehaviour_OnStartGame));
		if (!Directory.Exists(mod.PersistentDataDirectory))
			Directory.CreateDirectory(mod.PersistentDataDirectory);
		TryHookUi();
	}

	// Reason: the mod is started with the game, before a save is in and sometimes before the HUD exists
	void TryHookUi()
	{
		if (uiReady || !DaggerfallUI.HasInstance || DaggerfallUI.Instance.DaggerfallHUD == null)
			return;
		if (!GameManager.HasInstance || GameManager.Instance.PlayerEffectManager == null)
			return;
		gameObject.AddComponent<HotkeySettingsGUI>();
		HotkeysPanel hotkeysPanel = new HotkeysPanel();
		hotkeysPanel.Size = DaggerfallUI.Instance.DaggerfallHUD.NativePanel.Size;
		hotkeysPanel.HorizontalAlignment = HorizontalAlignment.Center;
		hotkeysPanel.Enabled = true;
		panel = hotkeysPanel;
		DaggerfallUI.Instance.DaggerfallHUD.NativePanel.Components.Add(panel);
		DaggerfallUI.Instance.OnInstantiatePersistentWindowInstances += OnInstantiatePersistentWindowInstances_ItemHoverHandler;
		DaggerfallUI.Instance.OnInstantiatePersistentWindowInstances += OnInstantiatePersistentWindowInstances_OnInventoryClose;
		GameManager.Instance.PlayerEffectManager.OnCastReadySpell += OnCastReadySpell;
		uiReady = true;
		Debug.Log("Hotkey Bar ready. Keys 1-9 use a slot, 0 opens its settings.");
	}

	private void Update()
	{
		if (!uiReady)
		{
			TryHookUi();
			return;
		}
		if (checkingForPause && GameManager.IsGamePaused && DaggerfallUI.UIManager.WindowCount > 0)
		{
			DaggerfallUI.UIManager.PopWindow();
			checkingForPause = false;
			InputManager.Instance.AddAction(InputManager.Actions.ActivateCursor);
		}
		bool consoleOpen = consoleController != null && consoleController.ui.isConsoleOpen;
		if (GameManager.Instance.PlayerSpellCasting.IsPlayingAnim || consoleOpen || SaveLoadManager.Instance.LoadInProgress)
		{
			return;
		}
		if (!GameManager.IsGamePaused && DaggerfallUI.UIManager.WindowCount == 0)
		{
			if (Input.GetKeyDown((KeyCode)27) && HotkeySettingsGUI.hotkeySettingsEnabled)
			{
				checkingForPause = true;
				HotkeySettingsGUI.hotkeySettingsEnabled = false;
			}
			if (Input.GetKeyDown((KeyCode)48))
			{
				InputManager.Instance.AddAction(InputManager.Actions.ActivateCursor);
				panel.InitIcons();
				panel.UpdateIcons();
				HotkeySettingsGUI.hotkeySettingsEnabled = !HotkeySettingsGUI.hotkeySettingsEnabled;
			}
			if (MaxHotkeyBanks > 1)
			{
				float axis = Input.GetAxis("Mouse ScrollWheel");
				if (Input.GetKeyDown((KeyCode)45) || axis < 0f)
				{
					if (InvertScrollOrder)
					{
						IncrementHotkeyBank();
					}
					else
					{
						DecrementHotKeyBank();
					}
					hotkeys = hotkeyBanks.ElementAt(CurrentHotkeyBank - 1);
					if (this.OnHotkeyPressed != null)
					{
						this.OnHotkeyPressed(this, new HotkeyEventArgs((KeyCode)45));
					}
				}
				if (Input.GetKeyDown((KeyCode)61) || axis > 0f)
				{
					if (InvertScrollOrder)
					{
						DecrementHotKeyBank();
					}
					else
					{
						IncrementHotkeyBank();
					}
					hotkeys = hotkeyBanks.ElementAt(CurrentHotkeyBank - 1);
					if (this.OnHotkeyPressed != null)
					{
						this.OnHotkeyPressed(this, new HotkeyEventArgs((KeyCode)61));
					}
				}
			}
		}
		for (int i = 0; i < 9; i++)
		{
			if (MaxHotkeyBarSize > i && Input.GetKeyDown((KeyCode)(49 + i)))
			{
				HandleInput((KeyCode)(49 + i), Input.GetKey((KeyCode)304) || Input.GetKey((KeyCode)303));
			}
		}
		if (spellToRearm != null)
		{
			EntityEffectManager playerEffectManager = GameManager.Instance.PlayerEffectManager;
			if (playerEffectManager != null && !playerEffectManager.HasReadySpell)
			{
				playerEffectManager.SetReadySpell(spellToRearm, false);
				spellToRearm = null;
			}
		}
	}

	/// <summary>Uses a quick slot (0 is the first) as its number key would; a click on the bar comes here.</summary>
	public void UseSlot(int slot)
	{
		if (slot < 0 || slot >= MaxHotkeyBarSize || slot > 8)
			return;
		HandleInput((KeyCode)(49 + slot), Input.GetKey((KeyCode)304) || Input.GetKey((KeyCode)303));
	}

	private void HandleInput(KeyCode keyCode, bool leftHandEquip)
	{
		HotkeyType? hotkeyType = null;
		// Reason: with no window open TopWindow is null, and GetType on it crashed the game on keys 1-9
		if (DaggerfallUI.UIManager.TopWindow is DaggerfallInputMessageBox)
		{
			return;
		}
		bool flag = HotkeySettingsGUI.useEquipDelayTimes && (GameManager.Instance.WeaponManager.EquipCountdownRightHand > 0f || GameManager.Instance.WeaponManager.EquipCountdownLeftHand > 0f);
		if (!GameManager.IsGamePaused && DaggerfallUI.UIManager.WindowCount == 0 && !flag)
		{
			HotkeyActivator.ActivateHotKey(keyCode);
		}
		else if (selectionId.HasValue && DaggerfallUI.UIManager.TopWindow != null)
		{
			string text = null;
			Type type = DaggerfallUI.UIManager.TopWindow.GetType();
			// Reason: the New Classic spellbook is built on this window and takes the same keys
			if (type == typeof(HotkeysSpellBookWindow) || type.IsSubclassOf(typeof(HotkeysSpellBookWindow)))
			{
				hotkeyType = HotkeyType.Spell;
			}
			else if (hoveredItem != null && (type == typeof(DaggerfallInventoryWindow) || type.IsSubclassOf(typeof(DaggerfallInventoryWindow))))
			{
				if (leftHandEquip)
				{
					ItemHands itemHands = ItemEquipTable.GetItemHands(hoveredItem);
					if (hotkeys[keyCode] != null && ((int)itemHands == 3 || (int)itemHands == 1))
					{
						DaggerfallUnityItem item = ((DaggerfallEntity)GameManager.Instance.PlayerEntity).Items.GetItem((ulong)hotkeys[keyCode].Id);
						if (item != null && item.UID == hoveredItem.UID)
						{
							text = hoveredItem.LongName + " has already been mapped to the Right Hand of this Hotkey";
						}
						else if (item != null && (int)ItemEquipTable.GetItemHands(item) == 2)
						{
							text = hoveredItem.LongName + " cannot be mapped as " + item.LongName + " requires both hands for this Hotkey";
						}
						else if ((int)itemHands == 4)
						{
							text = hoveredItem.LongName + " is right handed only";
						}
						else if ((int)hoveredItem.ItemGroup == 2 && ((int)itemHands == 3 || (int)itemHands == 1))
						{
							hotkeyType = HotkeyType.Armor;
						}
						else if ((int)hoveredItem.ItemGroup == 3 && hoveredItem.GroupIndex != 18 && ((int)itemHands == 3 || (int)itemHands == 1))
						{
							hotkeyType = HotkeyType.Weapon;
						}
					}
				}
				else if (hoveredItem.UID == hotkeys[keyCode]?.LeftHandItemId)
				{
					text = hoveredItem.LongName + " has already been mapped to the Left Hand of this Hotkey";
				}
				else if ((int)hoveredItem.ItemGroup == 3)
				{
					if (hoveredItem.GroupIndex != 18)
					{
						hotkeyType = HotkeyType.Weapon;
					}
				}
				else if ((int)hoveredItem.ItemGroup == 2 && (int)ItemEquipTable.GetItemHands(hoveredItem) == 3)
				{
					hotkeyType = null;
				}
				else if ((int)hoveredItem.ItemGroup == 7 && !hoveredItem.IsArtifact)
				{
					hotkeyType = HotkeyType.Book;
				}
				else if (hoveredItem.TemplateIndex == 132)
				{
					hotkeyType = HotkeyType.Spellbook;
				}
				else if ((int)hoveredItem.ItemGroup == 0)
				{
					hotkeyType = HotkeyType.Drug;
				}
				else if (hoveredItem.IsPotion)
				{
					hotkeyType = HotkeyType.Potion;
				}
				else if ((int)hoveredItem.ItemGroup != 23)
				{
					hotkeyType = (hoveredItem.IsLightSource ? new HotkeyType?(HotkeyType.LightSource) : (hoveredItem.IsEnchanted ? new HotkeyType?(HotkeyType.EnchantedItem) : (((int)hoveredItem.ItemGroup == 9 && hoveredItem.GroupIndex == 530) ? new HotkeyType?(HotkeyType.CampingEquipment) : (((int)hoveredItem.ItemGroup != 9 || hoveredItem.GroupIndex != 537) ? new HotkeyType?(HotkeyType.GenericItem) : new HotkeyType?(HotkeyType.Meat)))));
				}
				else
				{
					if (hoveredItem.ItemName == "Horse")
					{
						hotkeyType = HotkeyType.Horse;
					}
					if (hoveredItem.ItemName == "Small Cart")
					{
						hotkeyType = HotkeyType.Cart;
					}
				}
			}
			if (hotkeyType.HasValue)
			{
				int value = selectionId.Value;
				HotkeyType value2 = hotkeyType.Value;
				DaggerfallUnityItem obj = hoveredItem;
				AssignHotkey(keyCode, value, value2, leftHandEquip, (obj != null) ? new int?(obj.TemplateIndex) : ((int?)null));
			}
			else
			{
				if (leftHandEquip && hotkeys[keyCode] == null)
				{
					text = "You must first map a Right Handed weapon to this Hotkey";
				}
				else if (string.IsNullOrWhiteSpace(text))
				{
					// Reason: a spell slot has no hovered item, and the message must not read its name
					text = hoveredItem == null
						? "You cannot map that"
						: "You cannot map the " + hoveredItem.LongName + (leftHandEquip ? " to your Left Hand" : "");
				}
				TextFile.Token[] source = DaggerfallUnity.Instance.TextProvider.CreateTokens(TextFile.Formatting.JustifyCenter, new string[1] { text });
				DaggerfallMessageBox val = new DaggerfallMessageBox(DaggerfallUI.UIManager, DaggerfallMessageBox.CommonMessageBoxButtons.Nothing, source.ToArray(), (IUserInterfaceWindow)(object)DaggerfallUI.Instance.InventoryWindow, (IMacroContextProvider)null);
				val.ClickAnywhereToClose = true;
				((DaggerfallPopupWindow)val).AllowCancel = false;
				((BaseScreenComponent)((UserInterfaceWindow)val).ParentPanel).BackgroundColor = Color.clear;
				DaggerfallUI.UIManager.PushWindow((IUserInterfaceWindow)(object)val);
			}
		}
		if (this.OnHotkeyPressed != null && !flag)
		{
			this.OnHotkeyPressed(this, new HotkeyEventArgs(keyCode));
		}
	}
}
