using System.Collections.Generic;
using System.IO;
using System.Linq;
using Assets.MacadaynuMods.HotkeyBar;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using Newtonsoft.Json;

namespace Assets.Scripts.MyMods
{
	public class HotkeysSpellBookWindow : DaggerfallSpellBookWindow
	{
		public HotkeysSpellBookWindow(IUserInterfaceManager uiManager, DaggerfallBaseWindow previous = null, bool buyMode = false)
			: base(uiManager, previous, buyMode)
		{
		}

		public override void OnPush()
		{
			base.OnPush();
			// Reason: the quick bar can be switched off, and then there is nobody to tell
			if (HotkeysMod.instance != null)
				HotkeysMod.instance.selectionId = 0;
		}

		public override void OnPop()
		{
			base.OnPop();
			if (HotkeysMod.instance != null)
				HotkeysMod.instance.selectionId = null;
		}

		protected override void UpdateSelection()
		{
			base.UpdateSelection();
			if (!base.buyMode && HotkeysMod.instance != null)
			{
				HotkeysMod.instance.selectionId = base.spellsListBox.SelectedIndex;
			}
		}

		protected override void LoadSpellsForSale()
		{
			base.LoadSpellsForSale();
			if (HotkeysMod.mod == null)
				return;
			List<SpellIconData> list = null;
			if (Directory.GetFiles(HotkeysMod.mod.PersistentDataDirectory, "SpellIconData.json").FirstOrDefault() != null)
			{
				list = JsonConvert.DeserializeObject<List<SpellIconData>>(File.ReadAllText(Path.Combine(HotkeysMod.mod.PersistentDataDirectory, "SpellIconData.json")));
			}
			EffectBundleSettings[] spellsArray = base.offeredSpells.ToArray();
			if (list != null)
			{
				int i;
				for (i = 0; i < spellsArray.Length; i++)
				{
					SpellIconData spellIconData = list.FirstOrDefault((SpellIconData x) => x.StandardSpellIndex.HasValue && x.StandardSpellIndex == spellsArray[i].StandardSpellIndex);
					if (spellIconData != null)
					{
						spellsArray[i].Icon = spellIconData.SpellIcon;
					}
				}
			}
			base.offeredSpells = spellsArray.ToList();
		}
	}
}
