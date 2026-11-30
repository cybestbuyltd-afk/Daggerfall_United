using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace Assets.Scripts.Game.MacadaynuMods.HotkeyBar
{
	public class HotkeySettings
	{
		public int MaxSlots;

		public int MaxRows;

		public int PanelSize;

		public int XAxis;

		public int YAxis;

		public int Spacing;

		public bool DisplayHotkeys;

		public bool InvertScrollDirection;

		public bool UseEquipDelayTimes;

		public bool UseCustomPanels;

		public HotkeySettings(int maxSlots, int maxRows, int panelSize, int xAxis, int yAxis, int spacing, bool displayHotkeys, bool invertScrollDirection, bool useEquipDelayTimes, bool useCustomPanels)
		{
			MaxSlots = maxSlots;
			MaxRows = maxRows;
			PanelSize = panelSize;
			XAxis = xAxis;
			YAxis = yAxis;
			Spacing = spacing;
			DisplayHotkeys = displayHotkeys;
			InvertScrollDirection = invertScrollDirection;
			UseEquipDelayTimes = useEquipDelayTimes;
			UseCustomPanels = useCustomPanels;
		}

		// Reason: the same file the mod reads when a game starts, so the Additionals page and the in-game window agree
		public static string FilePath()
		{
			return Path.Combine(Application.persistentDataPath, "Mods", "GameData", "b394f751-069e-4bab-9627-9bc6934fc533", "Data", "HotkeySettingsData.json");
		}

		public static HotkeySettings Default()
		{
			return new HotkeySettings(9, 1, 16, 50, 183, 24, true, true, false, false);
		}

		public static HotkeySettings ReadFile()
		{
			try
			{
				string path = FilePath();
				if (File.Exists(path))
				{
					HotkeySettings settings = JsonConvert.DeserializeObject<HotkeySettings>(File.ReadAllText(path));
					if (settings != null)
						return settings;
				}
			}
			catch (System.Exception ex)
			{
				Debug.LogWarning("Hotkey Bar settings: " + ex.Message);
			}
			return Default();
		}

		public static void WriteFile(HotkeySettings settings)
		{
			string path = FilePath();
			Directory.CreateDirectory(Path.GetDirectoryName(path));
			File.WriteAllText(path, JsonConvert.SerializeObject(settings));
			if (HotkeysMod.instance != null)
				HotkeySettingsGUI.LoadHotkeySettings(settings);
		}
	}
}
