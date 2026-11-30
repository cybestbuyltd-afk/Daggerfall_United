// Reason: line helpers of the settings window. Each makes one of the game's own controls (which SaveSettings
// reads, exactly as before the redesign) and a line on the page being filled that shows and changes it.
using System;
using UnityEngine;
using DaggerfallWorkshop.Game.UserInterface;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    public partial class AdvancedSettingsWindow
    {
        /// <summary>Starts a page; the Add* helpers fill it until the next call.</summary>
        UnitedPage BeginPage(string group, string titleKey, string headerKey, string icon)
        {
            string hintKey = titleKey + "Info";
            string hint = TextManager.Instance.HasText(textTable, hintKey) ? GetText(hintKey) : null;
            page = shell.AddPage(group, GetText(titleKey), GetText(headerKey), icon, hint);
            return page;
        }

        UnitedRow AddRow(UnitedRow row, string help)
        {
            row.Help = help;
            return shell.Add(page, row);
        }

        void AddSectionTitle(string titleKey)
        {
            shell.Add(page, UnitedRow.Section(GetText(titleKey), UnitedShell.ListWidth));
        }

        /// <summary>A line that only tells something.</summary>
        UnitedRow AddInfo(string text, string description, Func<string> state = null)
        {
            return AddRow(UnitedRow.Info(text, state, UnitedShell.ListWidth), description);
        }

        /// <summary>A note of several lines (what an add-on is).</summary>
        void AddNote(string text)
        {
            shell.Add(page, UnitedRow.Note(text, UnitedShell.ListWidth));
        }

        /// <summary>An on/off option.</summary>
        Checkbox AddCheckbox(string key, bool isChecked, string table = textTable)
        {
            return AddCheckbox(GetText(key, table), GetInfo(key, table), isChecked);
        }

        Checkbox AddCheckbox(string text, string help, bool isChecked)
        {
            // Reason: the box is never drawn; it holds the value and raises OnToggleState as it always did
            Checkbox checkbox = new Checkbox();
            checkbox.IsChecked = isChecked;
            UnitedRow row = UnitedRow.Toggle(text, checkbox, UnitedShell.ListWidth);
            row.SetToggleWords(GetText("unitedOn"), GetText("unitedOff"));
            AddRow(row, help);
            return checkbox;
        }

        /// <summary>A whole number.</summary>
        HorizontalSlider AddSlider(string key, int minValue, int maxValue, int startValue, int step = 1)
        {
            return AddSlider(key, textTable, step, (x) => x.SetIndicator(minValue, maxValue, startValue));
        }

        /// <summary>A number with one decimal.</summary>
        HorizontalSlider AddSlider(string key, float minValue, float maxValue, float startValue, int step = 1)
        {
            // Reason: such a number counts in tenths, so a step of 10 moves it by one whole
            return AddSlider(key, textTable, step, (x) => x.SetIndicator(minValue, maxValue, startValue));
        }

        /// <summary>Opens a folder in the file manager; says so in the footer when it is not there.</summary>
        void OpenFolder(string path)
        {
            try
            {
                if (System.IO.Directory.Exists(path))
                {
                    System.Diagnostics.Process.Start(path);
                    return;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("Settings: could not open folder " + path + ": " + e.Message);
            }
            shell.Note(GetText("unitedNoFolder"));
        }

        /// <summary>One of several named choices.</summary>
        HorizontalSlider AddSlider(string key, int selected, params string[] choices)
        {
            return AddChoice(key, textTable, selected, choices);
        }

        HorizontalSlider AddChoice(string key, string table, int selected, string[] choices)
        {
            LocalizeOptions(choices);
            // Reason: a value saved by another build can be out of range; the first choice is shown then
            int safe = Mathf.Clamp(selected, 0, Mathf.Max(0, choices.Length - 1));
            return AddSlider(key, table, 1, (x) => x.SetIndicator(choices, safe));
        }

        HorizontalSlider AddSlider(string key, string table, int step, Action<HorizontalSlider> setIndicator)
        {
            // Reason: never drawn, like the boxes; it holds the value and raises OnScroll when the line changes it
            HorizontalSlider slider = new HorizontalSlider();
            slider.DisplayUnits = 20;
            setIndicator(slider);
            UnitedRow row = UnitedRow.Choice(GetText(key, table), slider, UnitedShell.ListWidth);
            row.Step = step;
            AddRow(row, GetInfo(key, table));
            return slider;
        }

        TextBox AddTextbox(string key, string text)
        {
            TextBox textBox = new TextBox();
            textBox.FixedSize = true;
            textBox.Size = new Vector2(34, 7);
            textBox.MaxCharacters = 5;
            textBox.Cursor.Enabled = false;
            textBox.DefaultText = text;
            textBox.DefaultTextColor = UnitedTheme.Gold;
            textBox.UseFocus = true;
            AddRow(UnitedRow.Control(GetText(key), textBox, UnitedShell.ListWidth), GetInfo(key));
            return textBox;
        }

        Button AddColorPicker(string key, Color color)
        {
            Button colorPicker = DaggerfallUI.AddColorPicker(Vector2.zero, color, uiManager, this);
            colorPicker.Size = new Vector2(40, 8);
            AddRow(UnitedRow.Control(GetText(key), colorPicker, UnitedShell.ListWidth), GetInfo(key));
            return colorPicker;
        }

        /// <summary>A line that does something when clicked, with a word for what ("Open &gt;").</summary>
        UnitedRow AddLink(string text, string help, string verbKey, Action onClick, Func<string> state = null)
        {
            return AddRow(UnitedRow.Link(text, GetText(verbKey), onClick, UnitedShell.ListWidth, state), help);
        }

        private static string GetText(string key, string table = textTable)
        {
            return TextManager.Instance.GetText(table, key);
        }

        private static string GetInfo(string key, string table = textTable)
        {
            string infoKey = string.Format("{0}Info", key);
            return TextManager.Instance.HasText(table, infoKey) ? GetText(infoKey, table) : null;
        }

        private static void LocalizeOptions(string[] options)
        {
            // Use a safe approach for slider options, at least for the moment.
            // Many are based on enums and can be changed at any time.
            for (int i = 0; i < options.Length; i++)
            {
                if (TextManager.Instance.HasText(textTable, options[i]))
                    options[i] = TextManager.Instance.GetText(textTable, options[i]);
            }
        }
    }
}
