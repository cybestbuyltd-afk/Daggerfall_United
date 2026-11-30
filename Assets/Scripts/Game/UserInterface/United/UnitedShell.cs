// Project:         Daggerfall United
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Frame of the Daggerfall United settings window: header, page list, page content, footer.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace DaggerfallWorkshop.Game.UserInterface
{
    /// <summary>One page of the settings window: an entry in the list on the left and its lines on the right.</summary>
    public class UnitedPage
    {
        public string Title;
        /// <summary>Window title while this page is open ("Audio &amp; video").</summary>
        public string Header;
        /// <summary>Name of the list the page belongs to; only one list is shown at a time.</summary>
        public string Group;
        /// <summary>Explanation shown while the mouse is on the page's entry.</summary>
        public string Hint;
        /// <summary>When set, the entry does this instead of opening a page (a jump to another list).</summary>
        public Action Jump;
        public readonly List<UnitedRow> Rows = new List<UnitedRow>();
        public int Scroll;
        public UnitedButton Entry;
    }

    /// <summary>
    /// Builds the settings window's frame on a 512x288 panel and shows one <see cref="UnitedPage"/> at a time.
    /// Reason: kept apart from the settings themselves so the layout can be changed (or reused by another
    /// window) without touching the code that reads and saves options.
    /// </summary>
    public class UnitedShell
    {
        public const float ListWidth = 300;
        const float listX = 177, listY = 97, listHeight = 137;
        const float entryX = 22, entryY = 70, entryWidth = 137, entryHeight = 16, entryPitch = 19.4f;

        readonly Panel root;
        readonly Panel list = new Panel();
        readonly Panel track = new Panel();
        readonly Panel thumb = new Panel();
        readonly TextLabel title, heading, pageTitle, help;
        readonly List<UnitedPage> pages = new List<UnitedPage>();
        readonly Dictionary<string, string> headings = new Dictionary<string, string>();
        string note;
        float noteUntil;

        public UnitedButton BackButton { get; private set; }
        public UnitedButton SaveButton { get; private set; }
        public UnitedPage Current { get; private set; }
        public IList<UnitedPage> Pages { get { return pages; } }

        /// <summary>Raised after another page is shown.</summary>
        public event Action OnPageChanged;

        public UnitedShell(Panel native, string backText, string saveText)
        {
            root = new UnitedBox(UnitedTheme.Frames.Window, 12, 8, 488, 270);
            native.Components.Add(root);

            // Header: logo, window title, rule
            Panel logo = new Panel();
            logo.Position = new Vector2(10, 6);
            logo.Size = new Vector2(94, 24);
            logo.BackgroundTexture = UnitedTheme.Logo;
            logo.BackgroundTextureLayout = BackgroundLayout.StretchToFill;
            root.Components.Add(logo);
            title = UnitedTheme.Label(root, string.Empty, 120, 11, UnitedTheme.Gold, 2f);
            UnitedTheme.Line(root, 10, 38, 468, UnitedTheme.GoldLine);

            heading = UnitedTheme.Label(root, string.Empty, 11, 47, UnitedTheme.Grey, 0.9f);

            // Page content
            Panel content = new UnitedBox(UnitedTheme.Frames.Content, 155, 61, 322, 170);
            root.Components.Add(content);
            content.OnMouseScrollUp += sender => ScrollBy(-2);
            content.OnMouseScrollDown += sender => ScrollBy(2);
            pageTitle = UnitedTheme.Label(content, string.Empty, 11, 9, UnitedTheme.Gold, 1.35f);
            UnitedTheme.Line(content, 10, 25, ListWidth + 2, UnitedTheme.GoldLine);

            list.Position = new Vector2(listX - 167, listY - 69);
            list.Size = new Vector2(ListWidth, listHeight);
            content.Components.Add(list);

            track.Position = new Vector2(list.Position.x + ListWidth + 2.5f, list.Position.y);
            track.Size = new Vector2(2, listHeight);
            track.BackgroundColor = new Color32(0x2b, 0x28, 0x30, 255);
            track.OnMouseClick += Track_OnMouseClick;
            content.Components.Add(track);
            thumb.Size = new Vector2(2, 10);
            thumb.BackgroundColor = UnitedTheme.GoldLine;
            track.Components.Add(thumb);

            // Footer: rule, Back, help text, Save
            UnitedTheme.Line(root, 10, 238.5f, 468, UnitedTheme.GoldLine);
            BackButton = new UnitedButton(backText, null, 10, 246, 63, 17);
            root.Components.Add(BackButton);
            SaveButton = new UnitedButton(saveText, null, 383, 246, 94, 17);
            SaveButton.NormalFrame = UnitedTheme.Frames.ButtonSave;
            SaveButton.Label.TextColor = UnitedTheme.Gold;
            root.Components.Add(SaveButton);

            help = UnitedTheme.Label(root, string.Empty, 80, 244, UnitedTheme.Grey, 0.8f);
            help.MaxWidth = (int)(296 / (0.8f * UnitedTheme.TextSize));
            help.WrapText = true;
            help.WrapWords = true;
        }

        /// <summary>Names a list of pages; the heading is shown above the list ("ADD-ON LIST").</summary>
        public void AddGroup(string group, string headingText)
        {
            headings[group] = headingText;
        }

        public UnitedPage AddPage(string group, string titleText, string header, string icon, string hint = null)
        {
            UnitedPage page = new UnitedPage();
            page.Group = group;
            page.Title = titleText;
            page.Header = header;
            page.Hint = hint;

            int index = 0;
            foreach (UnitedPage other in pages)
                if (other.Group == group)
                    index++;
            page.Entry = new UnitedButton(titleText, icon ?? "", entryX - 12, entryY - 8 + index * entryPitch, entryWidth, entryHeight);
            page.Entry.Enabled = false;
            page.Entry.OnMouseClick += (sender, position) => Show(page);
            root.Components.Add(page.Entry);
            pages.Add(page);
            return page;
        }

        /// <summary>Adds a line to a page and returns it.</summary>
        public UnitedRow Add(UnitedPage page, UnitedRow row)
        {
            row.Enabled = false;
            page.Rows.Add(row);
            list.Components.Add(row);
            return row;
        }

        /// <summary>Opens a page (and the list it belongs to).</summary>
        public void Show(UnitedPage page)
        {
            if (page == null)
                return;
            if (page.Jump != null)
            {
                page.Jump();
                return;
            }
            Current = page;
            foreach (UnitedPage other in pages)
            {
                other.Entry.Enabled = other.Group == page.Group;
                other.Entry.Selected = other == page;
            }
            FitEntries(page.Group);
            title.Text = page.Header;
            pageTitle.Text = page.Title;
            string text;
            heading.Text = headings.TryGetValue(page.Group, out text) ? text : string.Empty;
            Layout();
            if (OnPageChanged != null)
                OnPageChanged();
        }

        // Reason: the list has room for eight entries of full height; a longer list gets lower entries, closer
        // together, so it still ends above the footer
        void FitEntries(string group)
        {
            int count = 0;
            foreach (UnitedPage other in pages)
                if (other.Group == group)
                    count++;
            const float room = 169f, tightGap = 2.4f;
            float pitch = count <= 8 ? entryPitch : (room + tightGap) / count;
            float height = count <= 8 ? entryHeight : pitch - tightGap;
            int index = 0;
            foreach (UnitedPage other in pages)
            {
                if (other.Group != group)
                    continue;
                other.Entry.Position = new Vector2(entryX - 12, entryY - 8 + index * pitch);
                other.Entry.SetHeight(height);
                index++;
            }
        }

        /// <summary>Opens the next page of the list on show (Tab key).
        public void ShowNext()
        {
            if (Current == null)
                return;
            int at = pages.IndexOf(Current);
            for (int i = 1; i <= pages.Count; i++)
            {
                UnitedPage page = pages[(at + i) % pages.Count];
                if (page.Group == Current.Group && page.Jump == null)
                {
                    Show(page);
                    return;
                }
            }
        }

        /// <summary>Shows a short message in the footer for a few seconds ("Changes saved").</summary>
        public void Note(string text)
        {
            note = text;
            noteUntil = Time.realtimeSinceStartup + 3f;
        }

        /// <summary>Called every frame by the window: footer help and scroll keys.</summary>
        public void Update()
        {
            if (Current == null)
                return;

            if (Input.GetKeyDown(KeyCode.PageDown))
                ScrollBy(8);
            else if (Input.GetKeyDown(KeyCode.PageUp))
                ScrollBy(-8);

            string text = null;
            foreach (UnitedRow row in Current.Rows)
                if (row.Enabled && row.MouseOverComponent && !string.IsNullOrEmpty(row.Help))
                    text = row.Help;
            if (text == null)
            {
                foreach (UnitedPage page in pages)
                    if (page.Entry.Enabled && page.Entry.MouseOverComponent)
                        text = page.Hint;
            }
            if (text == null && note != null && Time.realtimeSinceStartup < noteUntil)
                text = note;
            // Reason: the game's tooltip texts mark line breaks with \r; here the label wraps by itself
            text = text == null ? string.Empty : text.Replace("\\r", " ").Replace("\r", " ");
            if (help.Text != text)
                help.Text = text;
        }

        /// <summary>Moves the open page up (negative) or down by a number of lines.</summary>
        public void ScrollBy(int rows)
        {
            if (Current == null)
                return;
            Current.Scroll += rows;
            Layout();
        }

        void Track_OnMouseClick(BaseScreenComponent sender, Vector2 position)
        {
            if (Current == null)
                return;
            Current.Scroll = Mathf.RoundToInt(MaxScroll(Current) * Mathf.Clamp01(position.y / listHeight));
            Layout();
        }

        // First line from which the rest of the page fits on show
        int MaxScroll(UnitedPage page)
        {
            float height = 0;
            for (int i = page.Rows.Count - 1; i >= 0; i--)
            {
                height += page.Rows[i].Size.y;
                if (height > listHeight)
                    return i + 1;
            }
            return 0;
        }

        // Places the lines of the open page from its scroll position down; hides every other line
        void Layout()
        {
            foreach (UnitedPage page in pages)
                if (page != Current)
                    foreach (UnitedRow row in page.Rows)
                        row.Enabled = false;

            int max = MaxScroll(Current);
            Current.Scroll = Mathf.Clamp(Current.Scroll, 0, max);
            float y = 0;
            int shown = 0;
            for (int i = 0; i < Current.Rows.Count; i++)
            {
                UnitedRow row = Current.Rows[i];
                bool fits = i >= Current.Scroll && y + row.Size.y <= listHeight + 0.01f;
                // Reason: once a line does not fit nothing after it is shown, or a short line could jump the queue
                if (i >= Current.Scroll && !fits)
                    y = listHeight + 1;
                row.Enabled = fits;
                if (!fits)
                    continue;
                row.Position = new Vector2(0, y);
                y += row.Size.y;
                shown++;
            }

            track.Enabled = max > 0;
            if (max > 0)
            {
                float size = Mathf.Max(10f, listHeight * shown / Current.Rows.Count);
                thumb.Size = new Vector2(2, size);
                thumb.Position = new Vector2(0, (listHeight - size) * Current.Scroll / max);
            }
        }
    }
}
