// NPC Minds - reading in game: a book reader that shows the WHOLE text, wrapped, page by page (click to turn the
// page), and a menu window where every row does one thing. The journal, story book and help are built from both.
using System.Collections.Generic;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace NpcMinds
{
    public static class NpcReader
    {
        const int LinesPerPage = 16, Width = 52;

        /// <summary>
        /// Paragraphs: "- text" is a bullet (wrapped lines are indented), "== text ==" a heading, "" a blank line.
        /// </summary>
        public static void Show(IUserInterfaceManager ui, IUserInterfaceWindow previous, string title, List<string> paragraphs)
        {
            var lines = new List<string>();
            foreach (string para in paragraphs)
                foreach (string part in (para ?? "").Replace("\r", "").Split('\n'))
                {
                    string t = part.Trim();
                    if (t.Length == 0)
                    {
                        if (lines.Count > 0 && lines[lines.Count - 1] != "")
                            lines.Add("");
                        continue;
                    }
                    if (t.StartsWith("==") && lines.Count > 0 && lines[lines.Count - 1] != "")
                        lines.Add("");
                    string indent = t.StartsWith("- ") ? "  " : "";
                    List<string> wrapped = QuestForge.Wrap(t, Width - indent.Length);
                    for (int i = 0; i < wrapped.Count; i++)
                        lines.Add((i == 0 ? "" : indent) + wrapped[i]);
                }
            while (lines.Count > 0 && lines[lines.Count - 1] == "")
                lines.RemoveAt(lines.Count - 1);
            if (lines.Count == 0)
                lines.Add("(nothing written here yet)");
            Page(ui, previous, title, lines, 0);
        }

        static void Page(IUserInterfaceManager ui, IUserInterfaceWindow previous, string title, List<string> lines, int page)
        {
            int pages = System.Math.Max(1, (lines.Count + LinesPerPage - 1) / LinesPerPage);
            var text = new List<string> { title + (pages > 1 ? "   (page " + (page + 1) + " of " + pages + ")" : ""), "" };
            int from = page * LinesPerPage;
            text.AddRange(lines.GetRange(from, System.Math.Min(LinesPerPage, lines.Count - from)));
            text.Add(page + 1 < pages ? "                    (click for the next page)" : "                            (click to close)");
            var box = new DaggerfallMessageBox(ui, previous, true);
            box.SetText(text.ToArray());
            box.ClickAnywhereToClose = true;
            if (page + 1 < pages)
            {
                // Reason: Escape cancels before the close, so it leaves the book instead of turning the page.
                bool cancelled = false;
                box.OnCancel += sender => cancelled = true;
                box.OnClose += () => { if (!cancelled) Page(ui, previous, title, lines, page + 1); };
            }
            box.Show();
        }
    }

    /// <summary>A list window where each row has its own action (null = a heading that does nothing).</summary>
    public abstract class NpcMenuWindow : DaggerfallListPickerWindow
    {
        const int RowChars = 34;
        readonly List<System.Action> actions = new List<System.Action>();

        /// <summary>The row as wide as the list really is (measured in the font), cut with ".." only when it does not fit.</summary>
        string Fit(string text)
        {
            float width = listBox != null && listBox.Size.x > 20f ? listBox.Size.x - 6f : 0f;
            if (width <= 0f)
                return text.Length <= RowChars ? text : text.Substring(0, RowChars - 2) + "..";
            List<string> rows = NpcHud.Wrap(text, width - 8f);
            return rows.Count <= 1 ? text : rows[0].TrimEnd() + "..";
        }

        protected NpcMenuWindow(IUserInterfaceManager uiManager, IUserInterfaceWindow previous) : base(uiManager, previous)
        {
        }

        protected override void Setup()
        {
            base.Setup();
            Build();
            OnItemPicked += (index, item) =>
            {
                if (index >= 0 && index < actions.Count && actions[index] != null)
                    actions[index]();
            };
        }

        protected abstract void Build();

        protected void Row(string text, System.Action action)
        {
            listBox.AddItem(Fit(text));
            actions.Add(action);
        }

        protected void Row(string text, System.Action action, UnityEngine.Color color)
        {
            ListBox.ListItem item;
            listBox.AddItem(Fit(text), out item);
            item.textColor = color;
            actions.Add(action);
        }

        /// <summary>A section title; picking it explains the section.</summary>
        protected void Heading(string text, string explanation)
        {
            Row("-- " + text + " --", explanation == null ? null : (System.Action)(() => Read(text, new List<string> { explanation })));
        }

        protected void Read(string title, List<string> paragraphs)
        {
            NpcReader.Show(uiManager, this, title, paragraphs);
        }
    }
}
