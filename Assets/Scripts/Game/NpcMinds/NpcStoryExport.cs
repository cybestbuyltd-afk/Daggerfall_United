// NPC Minds - exports the story so far to a text file (J > Story book > Export): every chapter, the days not yet
// written as chapters, today so far, your own stories (sagas) and every town journal.
// Saved in NpcMinds\Stories\<character> - story.txt (one file per character, replaced on each export).
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcStoryExport
    {
        const string Rule = "======================================================================";

        /// <summary>Writes the file and returns its full path, or null when it could not be written.</summary>
        public static string Export()
        {
            string hero = NpcProfileStore.PlayerName();
            int today = NpcProfileStore.CurrentDay();
            var sb = new StringBuilder();
            sb.Append(Rule).Append("\r\n  THE STORY OF ").Append(hero.ToUpperInvariant()).Append("\r\n");
            sb.Append("  Written by NPC Minds as you played - exported on ").Append(NpcTownJournal.Date(today, true))
              .Append(" (").Append(System.DateTime.Now.ToString("yyyy-MM-dd HH:mm")).Append(")\r\n").Append(Rule).Append("\r\n\r\n");

            List<BookChapter> book = NpcStoryBook.Chapters;
            for (int i = 0; i < book.Count; i++)
            {
                sb.Append("CHAPTER ").Append(i + 1).Append(": ").Append(NpcDays.Title(book[i])).Append("\r\n");
                sb.Append(NpcDays.Full(book[i].Day)).Append("\r\n\r\n");
                Para(sb, book[i].Text);
                sb.Append("\r\n\r\n");
            }

            // Reason: days the chronicler has not written yet (no AI, still queued) must not be missing from the file.
            var unwritten = new List<int>();
            foreach (LogEntry e in NpcStoryLog.OfKind(null))
                if (e.Day < today && !unwritten.Contains(e.Day) && book.Find(c => c.Day == e.Day) == null)
                    unwritten.Add(e.Day);
            foreach (int day in unwritten)
                Day(sb, "NOT YET A CHAPTER - " + NpcDays.Full(day), day);
            Day(sb, "TODAY SO FAR - " + NpcDays.Full(today), today);

            List<SagaState> sagas = NpcWorldStore.World.Sagas;
            if (sagas.Count > 0)
            {
                sb.Append(Rule).Append("\r\n  YOUR STORIES\r\n").Append(Rule).Append("\r\n\r\n");
                foreach (SagaState s in sagas)
                {
                    sb.Append(s.Title).Append(s.Ended ? " (ended)" : " (still running)").Append("\r\n");
                    Para(sb, s.Premise);
                    foreach (string ch in s.Chapters)
                    {
                        string[] c = ch.Split(new[] { '|' }, 3);
                        if (c.Length < 3)
                            continue;
                        sb.Append("\r\n  ").Append(c[1]).Append(" (").Append(NpcTownJournal.Date(NpcTownJournal.Day(c[0] + "|"), true)).Append(")\r\n");
                        Para(sb, c[2]);
                    }
                    sb.Append("\r\n");
                }
            }

            sb.Append(Rule).Append("\r\n  TOWN JOURNALS\r\n").Append(Rule).Append("\r\n");
            foreach (TownState t in NpcWorldStore.World.Towns)
            {
                if (t.Journal.Count == 0)
                    continue;
                sb.Append("\r\n").Append(t.Town).Append(" (").Append(t.Region).Append(")\r\n");
                int day = int.MinValue;
                foreach (string entry in t.Journal)
                {
                    int d = NpcTownJournal.Day(entry);
                    if (d != day)
                    {
                        sb.Append("  ").Append(NpcDays.Full(d)).Append("\r\n");
                        day = d;
                    }
                    sb.Append("    - ").Append(NpcDays.Untagged(NpcTownJournal.Text(entry))).Append("\r\n");
                }
            }

            try
            {
                string dir = Path.Combine(NpcMindsConfig.Directory, "Stories");
                Directory.CreateDirectory(dir);
                // Reason: two games with the same character name wrote over each other's story.
                string path = Path.Combine(dir, SafeName(NpcProfileStore.StoreName()) + " - story.txt");
                File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
                return path;
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("NPC Minds story export: " + ex.Message);
                return null;
            }
        }

        static void Day(StringBuilder sb, string title, int day)
        {
            List<LogEntry> log = NpcStoryLog.For(day);
            if (log.Count == 0)
                return;
            sb.Append(title).Append("\r\n");
            foreach (LogEntry e in log)
                sb.Append("  ").Append(NpcStoryLog.ReadLine(e)).Append("\r\n");
            sb.Append("\r\n");
        }

        static void Para(StringBuilder sb, string text)
        {
            foreach (string line in (text ?? "").Replace("\r", "").Split('\n'))
            {
                foreach (string w in QuestForge.Wrap(line.Trim(), 70))
                    sb.Append(w).Append("\r\n");
                if (line.Trim().Length == 0)
                    sb.Append("\r\n");
            }
        }

        static string SafeName(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars())
                name = name.Replace(c, '_');
            return name.Length == 0 ? "Hero" : name;
        }
    }
}
