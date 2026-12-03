using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Assets.Scripts.Game.MacadaynuMods.HotkeyBar;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using UnityEngine;

namespace Assets.Scripts.MyMods
{
	public class HotkeysPanel : Panel
	{
		private class IconsPositioning
		{
			public readonly Vector2 iconSize;

			public readonly Vector2 origin;

			public readonly Vector2 columnStep;

			public readonly Vector2 rowStep;

			public readonly int iconColumns;

			public IconsPositioning(Vector2 iconSize, Vector2 origin, Vector2 columnStep, Vector2 rowStep, int iconColumns)
			{
				this.iconSize = iconSize;
				this.origin = origin;
				this.columnStep = columnStep;
				this.rowStep = rowStep;
				this.iconColumns = iconColumns;
			}
		}

		public struct ActiveHotkey
		{
			public int iconIndex;

			public SpellIcon? icon;

			public string displayName;

			public bool isItem;

			public int poolIndex;

			public ImageData imageData;

			public DaggerfallUnityItem item;

			public KeyCode keyCode;
		}

		public int panelSize = 16;

		public int panelXAxis;

		public int panelYAxis = 183;

		public int columnStep = 24;

		public bool displayHotkeyBar = true;

		private IconsPositioning selfIconsPositioning;

		private Panel[] iconPool;

		private List<ActiveHotkey> activeSelfList = new List<ActiveHotkey>();

		private ToolTip defaultToolTip;

		private bool lastLargeHUD;

		// New Classic look: whether it was on at the last look, and the slot used last (-1 for none)
		private bool lastRetro;

		private int selectedSlot = -1;

		// Where the framed bar was drawn last, for clicks on its slots
		private Rect barFrame;

		private float barSlotWidth = 1f;

		// Measures of the framed bar in pixels of the design picture
		const float retroSlot = 90f, retroHeight = 84f, retroBorder = 10f, retroIcon = 56f, retroIconWide = 78f, retroBottom = 16f;

		/// <summary>The framed New Classic bar is drawn (not while the large HUD strip takes the bottom of the screen).</summary>
		static bool Retro
		{
			get { return RetroUI.Hud && !DaggerfallUnity.Settings.LargeHUD; }
		}

		// Left edge and top of the framed bar in design pixels, for the number of slots in use
		float RetroLeft
		{
			get { return RetroUI.RefWidth * 0.5f - (iconPool.Length * retroSlot + retroBorder * 2) * 0.5f; }
		}

		static float RetroTop
		{
			get { return RetroUI.RefHeight - retroBottom - retroHeight; }
		}

		// A place given in design pixels as a place on this panel (which is the game's 320 wide screen, centred)
		static Vector2 RetroToPanel(float x, float y)
		{
			return new Vector2(160f + (x - RetroUI.RefWidth * 0.5f) * RetroUI.Unit, y * RetroUI.Unit);
		}

		public HotkeysPanel()
		{
			iconPool = (Panel[])(object)new Panel[HotkeysMod.instance.MaxHotkeyBarSize];
			((BaseScreenComponent)this).AutoSize = (AutoSizeModes)0;
			DaggerfallUI.Instance.UserInterfaceManager.OnWindowChange += UpdateIconsHandler;
			HotkeysMod.instance.OnHotkeyPressed += UpdateIconsHandler;
			panelXAxis = GetDefaultXAxis(HotkeysMod.instance.MaxHotkeyBarSize);
			InitIcons();
		}

		public void UpdateIconsHandler(object o, EventArgs e)
		{
			// Reason: the framed bar marks the slot used last
			HotkeysMod.HotkeyEventArgs pressed = e as HotkeysMod.HotkeyEventArgs;
			if (pressed != null && (int)pressed.HotKeyCode >= 49 && (int)pressed.HotKeyCode <= 57)
				selectedSlot = (int)pressed.HotKeyCode - 49;
			// Reason: the window stack is empty on the HUD, and TopWindow is null there
			if (DaggerfallUI.Instance.UserInterfaceManager.TopWindow == null)
			{
				UpdateIcons();
				return;
			}
			Type type = DaggerfallUI.Instance.UserInterfaceManager.TopWindow.GetType();
			if (!(type == typeof(DaggerfallInventoryWindow)) && !(type == typeof(DaggerfallSpellBookWindow)))
			{
				bool num;
				if ((object)type == null)
				{
					if ((object)type == null)
					{
						goto IL_006e;
					}
					num = type.IsSubclassOf(typeof(DaggerfallInventoryWindow));
				}
				else
				{
					num = type.IsSubclassOf(typeof(DaggerfallSpellBookWindow));
				}
				if (!num)
				{
					goto IL_006e;
				}
			}
			UpdateIcons();
			return;
			IL_006e:
			// Reason: a window change can arrive with no sender
			if (o != null && o.GetType() == typeof(HotkeysMod))
			{
				HotkeysMod.HotkeyEventArgs e2 = (HotkeysMod.HotkeyEventArgs)e;
				UpdateIcons((int)e2.HotKeyCode == 48);
				if ((int)e2.HotKeyCode != 45 && (int)e2.HotKeyCode != 61)
				{
					FlashIcon(e2.HotKeyCode);
				}
			}
		}

		private async Task FlashIcon(KeyCode keyCode)
		{
			// Reason: an empty slot has no icon, and First throws
			int found = activeSelfList.FindIndex((ActiveHotkey x) => x.keyCode == keyCode);
			if (found < 0)
				return;
			ActiveHotkey activeHotkey = activeSelfList[found];
			Panel panel = iconPool[activeHotkey.poolIndex];
			await FlashHotkey(panel);
		}

		private async Task FlashHotkey(Panel panel)
		{
			await Fade(panel, 0f, Color.white);
			if (!HotkeySettingsGUI.useCustomPanels && !Retro)
			{
				await Fade(panel, 0.5f, new Color(0f, 0f, 0f, 0.5f));
			}
			else
			{
				await Fade(panel, 0f, new Color(0f, 0f, 0f, 0f));
			}
		}

		private async Task Fade(Panel panel, float alpha, Color targetColor)
		{
			Color initialColor = ((BaseScreenComponent)panel).BackgroundColor;
			float elapsedTime = 0f;
			float fadeDuration = 0.1f;
			while (elapsedTime < fadeDuration)
			{
				elapsedTime += Time.deltaTime;
				Color backgroundColor = Color.Lerp(initialColor, targetColor, elapsedTime / fadeDuration);
				((BaseScreenComponent)panel).BackgroundColor = backgroundColor;
				await Task.Yield();
			}
		}

		public override void Update()
		{
			base.Update();
			if (DaggerfallUI.Instance.DaggerfallHUD != null && ((BaseScreenComponent)DaggerfallUI.Instance.DaggerfallHUD.LargeHUD).Enabled != lastLargeHUD)
			{
				lastLargeHUD = ((BaseScreenComponent)DaggerfallUI.Instance.DaggerfallHUD.LargeHUD).Enabled;
				UpdateIcons();
			}
			// Reason: the look can be switched in the settings while a game runs
			if (Retro != lastRetro)
			{
				lastRetro = Retro;
				InitIcons();
				UpdateIcons();
			}
			// Reason: with the pointer freed (F12) a click on a slot uses it, as its number key does
			if (Retro && displayHotkeyBar && RetroHud.InPlay && Input.GetMouseButtonDown(0) && RetroHudInput.CursorFree && barFrame.Contains(RetroHudInput.Mouse))
			{
				int slot = Mathf.Clamp((int)((RetroHudInput.Mouse.x - barFrame.x - retroBorder * RetroUI.Unit * LocalScale.y) / barSlotWidth), 0, iconPool.Length - 1);
				HotkeysMod.instance.UseSlot(slot);
			}
		}

		public override void Draw()
		{
			// Reason: the HUD window can be in front before a game runs (start-up, title, loading); quick slots belong to play only
			if (!RetroHud.InPlay)
				return;
			if (Retro && displayHotkeyBar && Enabled)
				DrawRetroBar();
			base.Draw();
			if ((GameManager.IsGamePaused || GameManager.Instance.PlayerMouseLook.cursorActive) && defaultToolTip != null)
			{
				((BaseScreenComponent)defaultToolTip).Draw();
			}
		}

		public void ResizeHotkeyBar()
		{
			((Panel)this).Components.Clear();
		}

		public int GetDefaultXAxis(int maxHotkeyBarSize)
		{
			switch (maxHotkeyBarSize)
			{
			case 1:
				return panelXAxis = 150;
			case 2:
				return panelXAxis = 140;
			case 3:
				return panelXAxis = 130;
			case 4:
				return panelXAxis = 115;
			case 5:
				return panelXAxis = 100;
			case 6:
				return panelXAxis = 90;
			case 7:
				return panelXAxis = 80;
			case 8:
				return panelXAxis = 70;
			case 9:
				return panelXAxis = 50;
			default:
				return panelXAxis = 50;
			}
		}

		public bool LoadPNG(string filePath, out Texture2D tex)
		{
			if (File.Exists(filePath))
			{
				byte[] array = File.ReadAllBytes(filePath);
				tex = new Texture2D(2, 2);
				ImageConversion.LoadImage(tex, array);
				return true;
			}
			tex = null;
			return false;
		}

		public void InitIcons()
		{
			((Panel)this).Components.Clear();
			iconPool = (Panel[])(object)new Panel[HotkeysMod.instance.MaxHotkeyBarSize];
			selfIconsPositioning = new IconsPositioning(new Vector2((float)panelSize, (float)panelSize), new Vector2((float)panelXAxis, (float)panelYAxis), new Vector2((float)columnStep, 0f), new Vector2(0f, 24f), HotkeysMod.instance.MaxHotkeyBarSize);
			if (HotkeySettingsGUI.useCustomPanels && !Retro)
			{
				if (!LoadPNG(Path.Combine(Application.streamingAssetsPath, "Textures", "HotkeyPanel.png"), out var tex))
				{
					tex = HotkeysMod.mod.GetAsset<Texture2D>("HotkeyPanel", false);
				}
				Vector2 val = selfIconsPositioning.origin;
				Vector2 val2 = val;
				int num = 0;
				for (int i = 0; i < iconPool.Length; i++)
				{
					Panel val3 = new Panel
					{
						AutoSize = (AutoSizeModes)0,
						Enabled = displayHotkeyBar,
						BackgroundTexture = tex,
						BackgroundTextureLayout = (BackgroundLayout)1,
						Size = selfIconsPositioning.iconSize,
						Position = val2
					};
					if (++num == selfIconsPositioning.iconColumns)
					{
						val += selfIconsPositioning.rowStep;
						val2 = val;
						num = 0;
					}
					else
					{
						val2 += selfIconsPositioning.columnStep;
					}
					((Panel)this).Components.Add((BaseScreenComponent)(object)val3);
				}
			}
			for (int j = 0; j < iconPool.Length; j++)
			{
				iconPool[j] = new Panel
				{
					AutoSize = (AutoSizeModes)0,
					Enabled = true
				};
				if (!HotkeySettingsGUI.useCustomPanels && !Retro)
				{
					((BaseScreenComponent)iconPool[j]).BackgroundColor = new Color(0f, 0f, 0f, 0.5f);
				}
				((Panel)this).Components.Add((BaseScreenComponent)(object)iconPool[j]);
			}
		}

		private void ClearIcons()
		{
			for (int i = 0; i < iconPool.Length; i++)
			{
				((BaseScreenComponent)iconPool[i]).BackgroundTexture = null;
				((BaseScreenComponent)iconPool[i]).Enabled = false;
			}
			activeSelfList.Clear();
		}

		public void UpdateIcons(bool toggleDisplay = false)
		{
			if (toggleDisplay)
			{
				displayHotkeyBar = !displayHotkeyBar;
				// Reason: the picture frames are extra children, not the icon pool, so they hide with the bar
				for (int i = 0; i < Components.Count; i++)
					Components[i].Enabled = displayHotkeyBar;
				return;
			}
			ClearIcons();
			Dictionary<KeyCode, Hotkey> hotkeys = HotkeysMod.instance.hotkeys;
			int num = 0;
			for (int j = 0; j < hotkeys.Count; j++)
			{
				KeyValuePair<KeyCode, Hotkey> keyValuePair = hotkeys.ElementAt(j);
				ActiveHotkey activeHotkey = default(ActiveHotkey);
				if (keyValuePair.Value != null)
				{
					switch (keyValuePair.Value.Type)
					{
					case HotkeyType.Spell:
						activeHotkey.icon = keyValuePair.Value.Spell.Icon;
						activeHotkey.iconIndex = keyValuePair.Value.Spell.IconIndex;
						activeHotkey.displayName = keyValuePair.Value.Spell.Name;
						break;
					case HotkeyType.CampingEquipment:
						activeHotkey = AddItemInfoToPanel((ItemGroups)9, 530, activeHotkey);
						break;
					case HotkeyType.Meat:
						activeHotkey = AddItemInfoToPanel((ItemGroups)9, 537, activeHotkey);
						break;
					case HotkeyType.LightSource:
						activeHotkey = AddItemInfoToPanel((ItemGroups)9, keyValuePair.Value.TemplateId, activeHotkey);
						break;
					default:
					{
						DaggerfallUnityItem item = ((DaggerfallEntity)GameManager.Instance.PlayerEntity).Items.GetItem((ulong)keyValuePair.Value.Id);
						if (item != null)
						{
							ImageData itemImage = DaggerfallUnity.Instance.ItemHelper.GetItemImage(item, false, false, false);
							activeHotkey.iconIndex = itemImage.record;
							activeHotkey.imageData = itemImage;
							activeHotkey.item = item;
							activeHotkey.displayName = item.LongName;
						}
						break;
					}
					}
				}
				activeHotkey.poolIndex = num++;
				activeHotkey.keyCode = keyValuePair.Key;
				activeSelfList.Add(activeHotkey);
			}
			AlignIcons(activeSelfList, selfIconsPositioning);
		}

		private ActiveHotkey AddItemInfoToPanel(ItemGroups itemGroup, int? templateId, ActiveHotkey hotkey)
		{
			if (templateId.HasValue)
			{
				DaggerfallUnityItem val = ItemBuilder.CreateItem(itemGroup, templateId.Value);
				if (val != null)
				{
					ImageData itemImage = DaggerfallUnity.Instance.ItemHelper.GetItemImage(val, false, false, false);
					hotkey.iconIndex = itemImage.record;
					hotkey.imageData = itemImage;
					hotkey.item = val;
					hotkey.displayName = val.LongName;
				}
			}
			return hotkey;
		}

		private void AlignIcons(List<ActiveHotkey> icons, IconsPositioning iconsPositioning)
		{
			Vector2 val = iconsPositioning.origin;
			Vector2 val2 = val;
			int num = 0;
			foreach (ActiveHotkey icon in icons)
			{
				Panel val3 = iconPool[icon.poolIndex];
				val3.Components.Clear();
				TextLabel val4 = DaggerfallUI.AddTextLabel(DaggerfallUI.Instance.Font4, Vector2.zero, (icon.poolIndex + 1).ToString(), (Panel)null, 1);
				((BaseScreenComponent)val4).HorizontalAlignment = (HorizontalAlignment)1;
				((BaseScreenComponent)val4).VerticalAlignment = (VerticalAlignment)1;
				val4.ShadowPosition = Vector2.zero;
				val4.TextScale = 0.75f;
				val4.TextColor = DaggerfallUI.DaggerfallDefaultInputTextColor;
				// Reason: the framed bar writes the slot numbers itself, in its own lettering
				if (!Retro)
					val3.Components.Add((BaseScreenComponent)(object)val4);
				((BaseScreenComponent)val3).BackgroundTextureLayout = (BackgroundLayout)2;
				if (icon.poolIndex == 0 && HotkeysMod.instance.MaxHotkeyBanks > 1)
				{
					TextLabel val5 = DaggerfallUI.AddTextLabel(DaggerfallUI.Instance.Font4, Vector2.zero, HotkeysMod.instance.CurrentHotkeyBank.ToString(), (Panel)null, 1);
					((BaseScreenComponent)val5).HorizontalAlignment = (HorizontalAlignment)1;
					((BaseScreenComponent)val5).VerticalAlignment = (VerticalAlignment)3;
					val5.ShadowPosition = Vector2.zero;
					val5.TextScale = 0.75f;
					val5.TextColor = DaggerfallUI.DaggerfallUnityDefaultToolTipTextColor;
					val3.Components.Add((BaseScreenComponent)(object)val5);
					((BaseScreenComponent)val3).BackgroundTextureLayout = (BackgroundLayout)2;
				}
				if (icon.item != null)
				{
					((BaseScreenComponent)val3).BackgroundTexture = DaggerfallUnity.Instance.ItemHelper.GetInventoryImage(icon.item).texture;
					if (icon.item.stackCount > 1)
					{
						TextLabel val6 = DaggerfallUI.AddTextLabel(DaggerfallUI.Instance.Font4, Vector2.zero, icon.item.stackCount.ToString(), (Panel)null, 1);
						((BaseScreenComponent)val6).HorizontalAlignment = (HorizontalAlignment)3;
						((BaseScreenComponent)val6).VerticalAlignment = (VerticalAlignment)3;
						val6.ShadowPosition = Vector2.zero;
						val6.TextScale = 0.75f;
						val6.TextColor = DaggerfallUI.DaggerfallUnityDefaultToolTipTextColor;
						val3.Components.Add((BaseScreenComponent)(object)val6);
					}
				}
				else if (icon.icon.HasValue)
				{
					((BaseScreenComponent)val3).BackgroundTexture = DaggerfallUI.Instance.SpellIconCollection.GetSpellIcon(icon.icon.Value);
				}
				((BaseScreenComponent)val3).ToolTipText = icon.displayName;
				((BaseScreenComponent)val3).Enabled = displayHotkeyBar;
				((BaseScreenComponent)val3).Position = val2;
				AdjustIconPositionForLargeHUD(val3);
				((BaseScreenComponent)val3).Size = iconsPositioning.iconSize;
				if (Retro)
				{
					// The picture sits in its slot of the framed bar, a little right of and below the number
					float slotX = RetroLeft + retroBorder + icon.poolIndex * retroSlot;
					// Reason: on the design a thing nearly fills its slot, wider than it is tall
					((BaseScreenComponent)val3).Position = RetroToPanel(slotX + (retroSlot - retroIconWide) * 0.5f + 3f, RetroTop + (retroHeight - retroIcon) * 0.5f + 3f);
					((BaseScreenComponent)val3).Size = new Vector2(retroIconWide * RetroUI.Unit, retroIcon * RetroUI.Unit);
				}
				if (++num == iconsPositioning.iconColumns)
				{
					val += iconsPositioning.rowStep;
					val2 = val;
					num = 0;
				}
				else
				{
					val2 += iconsPositioning.columnStep;
				}
			}
		}

		// The New Classic bar: one long frame, a thin brass line between slots, a number in each, and the slot
		// used last filled burgundy with a small pointer under it.
		private void DrawRetroBar()
		{
			Rect area = Rectangle;
			float scale = LocalScale.y;
			float unit = RetroUI.Unit * scale;
			float pixel = RetroUI.Pixel(scale);
			Vector2 corner = RetroToPanel(RetroLeft, RetroTop);
			Rect frame = new Rect(Mathf.Round(area.x + corner.x * scale), Mathf.Round(area.y + corner.y * scale),
				Mathf.Round((iconPool.Length * retroSlot + retroBorder * 2) * unit), Mathf.Round(retroHeight * unit));
			RetroUI.Draw9(frame, RetroUI.Tex("ButtonNormal"), pixel);
			RetroHudInput.Claim("quickslots", frame);

			float inset = 6 * pixel;
			float slotWidth = (frame.width - retroBorder * 2 * unit) / iconPool.Length;
			barFrame = frame;
			barSlotWidth = slotWidth;
			for (int i = 0; i < iconPool.Length; i++)
			{
				Rect slot = new Rect(Mathf.Round(frame.x + retroBorder * unit + i * slotWidth), frame.y + inset, Mathf.Round(slotWidth), frame.height - inset * 2);
				if (RetroHudInput.CursorFree && slot.Contains(RetroHudInput.Mouse))
					RetroUI.Fill(slot, new Color(1f, 0.85f, 0.55f, 0.12f));
				if (i == selectedSlot)
				{
					RetroUI.Fill(slot, RetroUI.Burgundy);
					Texture2D pointer = RetroUI.Tex("ArrowUp");
					if (pointer != null)
					{
						float side = pointer.width * pixel;
						DaggerfallUI.DrawTexture(new Rect(Mathf.Round(slot.center.x - side * 0.5f), frame.yMax - side * 0.75f, side, side), pointer, ScaleMode.StretchToFill, true);
					}
				}
				if (i > 0)
					RetroUI.Fill(new Rect(slot.x - pixel, slot.y, pixel * 2, slot.height), new Color32(0x9A, 0x74, 0x36, 255));
				RetroUI.Text(new Rect(slot.x + 8 * unit, slot.y + 2 * unit, slot.width, 30 * unit), (i + 1).ToString(), 24 * unit, RetroUI.Ivory, TextAnchor.UpperLeft);
			}
		}

		private void AdjustIconPositionForLargeHUD(Panel icon)
		{
			if (DaggerfallUI.Instance.DaggerfallHUD != null && ((BaseScreenComponent)DaggerfallUI.Instance.DaggerfallHUD.LargeHUD).Enabled)
			{
				float y = ((BaseScreenComponent)icon).Position.y;
				int height = Screen.height;
				Rect rectangle = ((BaseScreenComponent)DaggerfallUI.Instance.DaggerfallHUD.LargeHUD).Rectangle;
				float num = (height - rectangle.height) / ((BaseScreenComponent)this).LocalScale.y - 18f;
				if (num < y)
				{
					((BaseScreenComponent)icon).Position = new Vector2(((BaseScreenComponent)icon).Position.x, (float)(int)num);
				}
			}
		}
	}
}
