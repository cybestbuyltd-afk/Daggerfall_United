// Project:         Daggerfall United
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           The Daggerfall United start menu: logo and a column of entries on the left of the backdrop.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace DaggerfallWorkshop.Game.UserInterface
{
    /// <summary>
    /// Start menu shown by the setup window once the game files are found.
    /// It only lays out and selects entries; what an entry does is given by the caller.
    /// </summary>
    public class UnitedTitlePanel : Panel
    {
        const float entryX = 10, entryY = 62, entryWidth = 164, entryHeight = 18, entryPitch = 24;

        readonly UnitedBox box;
        readonly List<UnitedButton> entries = new List<UnitedButton>();
        int selected;

        public UnitedTitlePanel(string versionText, string hintText)
        {
            // Reason: same 16:9 design space as the settings window, scaled to fit and centred on any screen
            Size = new Vector2(UnitedTheme.Width, UnitedTheme.Height);
            AutoSize = AutoSizeModes.ScaleToFit;
            HorizontalAlignment = HorizontalAlignment.Center;
            VerticalAlignment = VerticalAlignment.Middle;

            box = new UnitedBox(UnitedTheme.Frames.Window, 15, 8, 184, 271);
            Components.Add(box);

            Panel logo = new Panel();
            logo.Position = new Vector2(11, 9);
            logo.Size = new Vector2(162, 41.5f);
            logo.BackgroundTexture = UnitedTheme.Logo;
            logo.BackgroundTextureLayout = BackgroundLayout.StretchToFill;
            box.Components.Add(logo);

            UnitedTheme.Line(box, 10, 232, 164, UnitedTheme.GoldLine);
            UnitedTheme.Label(box, versionText, 11, 238, UnitedTheme.Grey, 0.8f);
            UnitedTheme.Label(box, hintText, 11, 251, UnitedTheme.Grey, 0.8f);
        }

        /// <summary>Adds an entry under the ones already there.</summary>
        public UnitedButton AddEntry(string text, string icon, Action onClick)
        {
            UnitedButton entry = new UnitedButton(text, icon, entryX, entryY + entries.Count * entryPitch, entryWidth, entryHeight);
            int index = entries.Count;
            entry.OnMouseEnter += sender => Select(index);
            entry.OnMouseClick += (sender, position) =>
            {
                Select(index);
                onClick();
            };
            entries.Add(entry);
            box.Components.Add(entry);
            if (entries.Count == 1)
                Select(0);
            return entry;
        }

        void Select(int index)
        {
            if (entries.Count == 0)
                return;
            selected = (index + entries.Count) % entries.Count;
            for (int i = 0; i < entries.Count; i++)
                entries[i].Selected = i == selected;
        }

        public override void Update()
        {
            base.Update();
            if (!Enabled || entries.Count == 0)
                return;
            if (DaggerfallUI.Instance.HotkeySequenceProcessed != HotkeySequence.HotkeySequenceProcessStatus.NotFound)
                return;

            if (Input.GetKeyDown(KeyCode.DownArrow))
                Select(selected + 1);
            else if (Input.GetKeyDown(KeyCode.UpArrow))
                Select(selected - 1);
            else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                entries[selected].TriggerMouseClick();
        }
    }
}
