// NPC Minds - reading the story book: today so far (live), the whole book from the start, or one chapter.
// Every page shows the whole text, page by page (click to turn the page).
using System.Collections.Generic;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterface;

namespace NpcMinds
{
    public class NpcStoryBookWindow : NpcMenuWindow
    {
        public NpcStoryBookWindow(IUserInterfaceManager uiManager, IUserInterfaceWindow previous) : base(uiManager, previous)
        {
        }

        protected override void Build()
        {
            int today = NpcProfileStore.CurrentDay();
            List<BookChapter> book = NpcStoryBook.Chapters;
            Heading("YOUR STORY BOOK", NpcHelpText.StoryBookIntro);
            Row("Today so far (" + NpcStoryLog.For(today).Count + " things)", () => Read("Today so far - " + NpcDays.Full(today), NpcStoryLog.TodayPages(today)));
            if (book.Count > 0)
                Row("Read the whole book", () => Read(NpcProfileStore.PlayerName() + "'s story", Whole(book)));
            Row(NpcStoryBook.Busy ? "(the chronicler is writing...)" : "Write today's pages now", () =>
            {
                NpcStoryBook.Queue(today);
                NpcHud.Say(NpcStoryBook.Busy ? "The chronicler is writing today's pages..." : "Nothing new has happened today yet.", 4f);
                CloseWindow();
            });
            Row("Export the story to a text file", () =>
            {
                string path = NpcStoryExport.Export();
                Read("Story exported", path == null
                    ? new List<string> { "The file could not be written. See the game log for the reason." }
                    : new List<string> { "Your story so far was saved as a text file. Open it with any text editor (Notepad):", "", path, "",
                                         "Every export replaces this file with the newest story." });
            });
            if (book.Count > 0)
                Heading("Chapters", null);
            for (int i = book.Count - 1; i >= 0; i--)
            {
                BookChapter c = book[i];
                Row(NpcDays.Label(c.Day) + " (" + NpcTownJournal.Date(c.Day, false) + ") - " + NpcDays.Title(c), () => Read(NpcDays.Title(c), Chapter(c)));
            }
            if (book.Count == 0)
                Row("(chapters are written as you play)", null);
        }

        static List<string> Chapter(BookChapter c)
        {
            return new List<string> { NpcDays.Full(c.Day) + (c.FromAi ? "" : "  (plain chronicle)"), "", NpcDays.Prose(c) };
        }

        static List<string> Whole(List<BookChapter> book)
        {
            var pages = new List<string>();
            for (int i = 0; i < book.Count; i++)
            {
                pages.Add("== Chapter " + (i + 1) + ": " + NpcDays.Title(book[i]) + " ==");
                pages.Add(NpcDays.Full(book[i].Day));
                pages.Add("");
                pages.Add(NpcDays.Prose(book[i]));
                pages.Add("");
            }
            return pages;
        }
    }
}
