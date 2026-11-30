using System.IO;
using Assets.Scripts.MyMods;
using UnityEngine;

namespace Assets.Scripts.Game.MacadaynuMods.HotkeyBar
{
	public class HotkeySettingsGUI : MonoBehaviour
	{
		public static HotkeysPanel panel;

		private GUIStyle style;

		private GUIStyle toggleStyle;

		private Texture2D scrollImage;

		public Rect hotkeySettingsControlsRect = new Rect(20f, 20f, 120f, 50f);

		private int labelY = 35;

		private int sliderY = 40;

		private int valueY = 33;

		private int ySpacing = 35;

		private static int maxSlots;

		private static int previousmaxSlots;

		private static int maxRows;

		private static int previousMaxRows;

		private static int panelSize;

		private static int previousPanelSize;

		private static int xAxis;

		private static int previousXAxis;

		private static int yAxis;

		private static int previousYAxis;

		private static int spacing;

		private static int previousSpacing;

		private static bool displayHotkeys;

		private static bool previousDisplayHotkeys;

		private static bool invertScrollDirection;

		private static bool previousInvertScrollDirection;

		public static bool useEquipDelayTimes;

		private bool updateHotkeys;

		public static bool hotkeySettingsEnabled;

		public static bool useCustomPanels;

		static bool fromOutside;

		public static HotkeySettings GetHotkeySettings()
		{
			return new HotkeySettings(maxSlots, maxRows, panelSize, xAxis, yAxis, spacing, displayHotkeys, invertScrollDirection, useEquipDelayTimes, useCustomPanels);
		}

		public static void LoadHotkeySettings(HotkeySettings settings)
		{
			fromOutside = true;
			maxSlots = settings.MaxSlots;
			maxRows = settings.MaxRows;
			panelSize = settings.PanelSize;
			xAxis = settings.XAxis;
			yAxis = settings.YAxis;
			spacing = settings.Spacing;
			displayHotkeys = settings.DisplayHotkeys;
			invertScrollDirection = settings.InvertScrollDirection;
			useEquipDelayTimes = settings.UseEquipDelayTimes;
			useCustomPanels = settings.UseCustomPanels;
			UpdateHotkeysUI();
		}

		public static void LoadDefaultHotkeySettings(int maxSlotsData, int maxRowsData)
		{
			maxSlots = maxSlotsData;
			maxRows = maxRowsData;
			panelSize = 16;
			panel.panelSize = panelSize;
			xAxis = panel.GetDefaultXAxis(maxSlots);
			panel.panelXAxis = xAxis;
			yAxis = 183;
			panel.panelYAxis = yAxis;
			spacing = 24;
			panel.columnStep = spacing;
			displayHotkeys = true;
			panel.displayHotkeyBar = displayHotkeys;
			invertScrollDirection = true;
			HotkeysMod.instance.InvertScrollOrder = invertScrollDirection;
			useEquipDelayTimes = false;
			useCustomPanels = false;
		}

		private void Start()
		{
			panel = HotkeysMod.instance.panel;
			// Reason: the picture ships with the game; asking the mod bundle for it only warns, there is no bundle
		string scrollPath = Path.Combine(Application.streamingAssetsPath, "Textures", "ScrollCleaned.png");
		if (File.Exists(scrollPath))
		{
			scrollImage = new Texture2D(2, 2);
			scrollImage.LoadImage(File.ReadAllBytes(scrollPath));
		}
			if (fromOutside)
			{
				UpdateHotkeysUI();
				return;
			}
			maxSlots = HotkeysMod.instance.MaxHotkeyBarSize;
			previousmaxSlots = maxSlots;
			maxRows = HotkeysMod.instance.MaxHotkeyBanks;
			previousMaxRows = maxRows;
			panelSize = panel.panelSize;
			previousPanelSize = panelSize;
			xAxis = panel.panelXAxis;
			previousXAxis = xAxis;
			yAxis = panel.panelYAxis;
			previousYAxis = yAxis;
			spacing = panel.columnStep;
			previousSpacing = spacing;
			displayHotkeys = panel.displayHotkeyBar;
			previousDisplayHotkeys = displayHotkeys;
			invertScrollDirection = HotkeysMod.instance.InvertScrollOrder;
			previousInvertScrollDirection = invertScrollDirection;
		}

		private void OnGUI()
		{
			if (hotkeySettingsEnabled)
			{
				GUI.contentColor = Color.black;
				if (style == null)
				{
					style = new GUIStyle(GUI.skin.box);
					style.normal.background = scrollImage;
					style.normal.textColor = Color.black;
					style.fontStyle = (FontStyle)1;
					style.fontSize = 14;
				}
				hotkeySettingsControlsRect = GUI.Window(0, new Rect((float)Screen.width * 0.4f, (float)Screen.height * 0.25f, 270f, 400f), new GUI.WindowFunction(HotkeySettingsControls), string.Empty, style);
			}
		}

		private void HotkeySettingsControls(int windowID)
		{
			GUI.Label(new Rect(0f, 5f, 270f, 25f), "Hotkey Bar Settings", style);
			labelY = 35;
			sliderY = 40;
			valueY = 33;
			maxSlots = RenderSlider("Slots", 1, 9, ref maxSlots);
			maxRows = RenderSlider("Rows", 1, 5, ref maxRows);
			panelSize = RenderSlider("Size", 5, 25, ref panelSize);
			xAxis = RenderSlider("XAxis", -20, 300, ref xAxis);
			yAxis = RenderSlider("YAxis", -20, 200, ref yAxis);
			spacing = RenderSlider("Space", 10, 35, ref spacing);
			if (GUI.Button(new Rect(55f, (float)labelY, 150f, 25f), "Reset Size/Position", style))
			{
				panelSize = 16;
				xAxis = panel.GetDefaultXAxis(maxSlots);
				yAxis = 183;
				spacing = 24;
			}
			GUI.contentColor = Color.black;
			if (toggleStyle == null)
			{
				toggleStyle = new GUIStyle(GUI.skin.toggle);
				toggleStyle.normal.textColor = Color.black;
				toggleStyle.fontSize = 14;
				toggleStyle.fontStyle = (FontStyle)1;
			}
			invertScrollDirection = GUI.Toggle(new Rect(10f, (float)(labelY + ySpacing), 200f, 25f), invertScrollDirection, "Invert Scroll Direction", toggleStyle);
			displayHotkeys = GUI.Toggle(new Rect(10f, (float)(labelY + (ySpacing + 20)), 200f, 25f), displayHotkeys, "Display Hotkey Bar", toggleStyle);
			useEquipDelayTimes = GUI.Toggle(new Rect(10f, (float)(labelY + (ySpacing + 40)), 200f, 25f), useEquipDelayTimes, "Use Equip Delay Times", toggleStyle);
			useCustomPanels = GUI.Toggle(new Rect(10f, (float)(labelY + (ySpacing + 60)), 200f, 25f), useCustomPanels, "Use Custom Panels", toggleStyle);
			updateHotkeys = previousmaxSlots != maxSlots || previousMaxRows != maxRows || previousPanelSize != panelSize || previousXAxis != xAxis || previousYAxis != yAxis || previousSpacing != spacing || previousDisplayHotkeys != displayHotkeys || previousInvertScrollDirection != invertScrollDirection;
			if (updateHotkeys)
			{
				UpdateHotkeysUI();
			}
		}

		private static void UpdateHotkeysUI()
		{
			if (HotkeysMod.instance == null)
				return;
			previousInvertScrollDirection = invertScrollDirection;
			HotkeysMod.instance.InvertScrollOrder = invertScrollDirection;
			previousmaxSlots = maxSlots;
			HotkeysMod.instance.MaxHotkeyBarSize = maxSlots;
			HotkeysMod.instance.MaxHotkeyBanks = maxRows;
			HotkeysMod.instance.ResizeHotkeyBar();
			previousMaxRows = maxRows;
			if (panel == null)
				return;
			previousPanelSize = panelSize;
			panel.panelSize = panelSize;
			previousXAxis = xAxis;
			panel.panelXAxis = xAxis;
			previousYAxis = yAxis;
			panel.panelYAxis = yAxis;
			previousSpacing = spacing;
			panel.columnStep = spacing;
			previousDisplayHotkeys = displayHotkeys;
			panel.displayHotkeyBar = displayHotkeys;
			panel.InitIcons();
			panel.UpdateIcons();
		}

		private int RenderSlider(string name, int minValue, int maxValue, ref int valueToUpdate)
		{
			GUI.Label(new Rect(10f, (float)labelY, 50f, 25f), name, style);
			int result = Mathf.RoundToInt(GUI.HorizontalSlider(new Rect(60f, (float)sliderY, 145f, 25f), (float)valueToUpdate, (float)minValue, (float)maxValue));
			GUI.Label(new Rect(205f, (float)valueY, 55f, 25f), result.ToString(), style);
			labelY += ySpacing;
			sliderY += ySpacing;
			valueY += ySpacing;
			return result;
		}
	}
}
