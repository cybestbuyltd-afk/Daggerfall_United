// NPC Minds - CONNECT §21: craft knowledge preserved in town books (real Record → Read).
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcCraftBook
    {
        const int MaxBooks = 12, ReadChance = 10;

        /// <summary>Store one craft note when a guild drill or teaching really happened.</summary>
        public static void Record(TownState t, NpcProfile author, string guild, string line)
        {
            if (t == null || author == null || string.IsNullOrEmpty(line))
                return;
            TownSim ts = NpcSimStore.Town(t.Region, t.Town);
            if (ts == null)
                return;
            if (ts.CraftBooks == null)
                ts.CraftBooks = new List<string>();
            string g = string.IsNullOrEmpty(guild) ? "hall" : guild;
            string row = NpcWorldStore.Today() + "|" + g + "|" + (author.Occupation ?? "craft") + "|" +
                         (author.Key ?? author.Name) + "|" + Clip(line, 120);
            ts.CraftBooks.Add(row);
            while (ts.CraftBooks.Count > MaxBooks)
                ts.CraftBooks.RemoveAt(0);
            NpcSimStore.MarkDirty();
        }

        /// <summary>Once a day: a free guild member may study a matching town craft book.</summary>
        public static void Day(TownState t, List<NpcProfile> folk, int day, System.Random rng)
        {
            if (t == null || folk == null || rng == null)
                return;
            TownSim ts = NpcSimStore.Town(t.Region, t.Town);
            if (ts == null || ts.CraftBooks == null || ts.CraftBooks.Count == 0)
                return;
            // Reason: F-craft-reader — once-a-day study goes to the most curious skilled member, not list order.
            NpcProfile p = NpcCraftReaderPick.Among(folk);
            if (p == null || rng.Next(100) >= ReadChance)
                return;
            string book = FindFor(ts, p.Guild);
            if (book == null)
                return;
            Read(p, book, day);
        }

        static string FindFor(TownSim ts, string guild)
        {
            for (int i = ts.CraftBooks.Count - 1; i >= 0; i--)
            {
                string row = ts.CraftBooks[i];
                if (string.IsNullOrEmpty(row))
                    continue;
                string[] f = row.Split('|');
                if (f.Length < 5)
                    continue;
                if (string.IsNullOrEmpty(guild) ||
                    string.Equals(f[1], guild, System.StringComparison.OrdinalIgnoreCase))
                    return row;
            }
            return null;
        }

        static void Read(NpcProfile p, string row, int day)
        {
            string[] f = row.Split('|');
            if (f.Length < 5)
                return;
            string guild = f[1], trade = f[2], note = f[4];
            string text = "I studied the craft book of " + guild + ": " + note;
            LifeState l = NpcSimStore.Life(p);
            if (NpcLessonChoice.HasWords(l, "studied the craft book of " + guild))
                return;
            NpcSimStore.Lesson(l, text);
            if (p.Skill < 35)
                p.Skill = Mathf.Min(35, p.Skill + 1);
            NpcProfileStore.AddMemory(p, text);
            NpcHandover.Dbg("H265", "craft book read", "{\"npc\":" + NpcHandover.Q(p.Name) +
                ",\"guild\":" + NpcHandover.Q(guild) + ",\"trade\":" + NpcHandover.Q(trade) +
                ",\"day\":" + day + "}");
            NpcProfileStore.MarkDirty();
            NpcSimStore.MarkDirty();
        }

        /// <summary>F-craft-read: remote towns with craft books force one guild member to study.</summary>
        public static int HealReadTowns(string hereR, string hereT)
        {
            int n = 0, read = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            int day = NpcWorldStore.Today();
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                if (ots.CraftBooks == null || ots.CraftBooks.Count == 0)
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null)
                    continue;
                // Reason: F-craft-reader — first guild Find ignored Curiosity and Skill.
                NpcProfile reader = NpcCraftReaderPick.Among(folk);
                if (reader == null)
                    continue;
                string book = FindFor(ots, reader.Guild);
                if (book == null)
                    book = ots.CraftBooks[ots.CraftBooks.Count - 1];
                if (string.IsNullOrEmpty(book))
                    continue;
                n++;
                LifeState l = NpcSimStore.Life(reader);
                int lessons0 = l.Lessons != null ? l.Lessons.Count : 0;
                Read(reader, book, day);
                int lessons1 = l.Lessons != null ? l.Lessons.Count : 0;
                if (lessons1 > lessons0 || NpcLessonChoice.HasWords(l, "studied the craft book"))
                {
                    read++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + reader.Name;
                }
            }
            if (read > 0)
                NpcProfileStore.Save();
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "craft_read_test.txt"),
                    "towns=" + n + " read=" + read + " sample=" + sample + " ok=" + (read > 0));
            }
            catch { }
            return read;
        }

        /// <summary>Chord: Record a book then Read it → lesson + skill + memory + shelf.</summary>
        public static string Test(TownState t, List<NpcProfile> folk)
        {
            if (t == null || folk == null)
                return "need folk";
            TownSim ts = NpcSimStore.Town(t.Region, t.Town);
            if (ts == null)
                return Write("craftBook ok=False needTown");
            NpcProfile author = folk.Find(p => p != null && NpcGuildLife.IsMember(p) && SocietySim.CanAct(p));
            NpcProfile reader = folk.Find(p => p != null && p != author && SocietySim.CanAct(p));
            string savedAuth = null, savedRead = null;
            bool lentA = false, lentR = false;
            if (author == null)
            {
                author = folk.Find(p => p != null && SocietySim.CanAct(p));
                if (author != null) { savedAuth = author.Guild; author.Guild = "Mages Guild"; lentA = true; }
            }
            if (reader == null)
                reader = folk.Find(p => p != null && p != author && SocietySim.CanAct(p));
            if (reader != null && !NpcGuildLife.IsMember(reader))
            {
                savedRead = reader.Guild;
                reader.Guild = author != null ? author.Guild : "Mages Guild";
                lentR = true;
            }
            if (author == null || reader == null)
                return Write("craftBook ok=False needPair");
            if (ts.CraftBooks == null)
                ts.CraftBooks = new List<string>();
            int before = ts.CraftBooks.Count;
            string note = "chord-craft-note-" + NpcWorldStore.Today();
            Record(t, author, author.Guild, note);
            bool shelved = ts.CraftBooks.Count > before &&
                           ts.CraftBooks.Exists(r => r != null && r.IndexOf(note, System.StringComparison.Ordinal) >= 0);
            LifeState lr = NpcSimStore.Life(reader);
            StripRead(lr, reader.Guild);
            if (reader.Memories != null)
                reader.Memories.RemoveAll(m => m != null &&
                    m.IndexOf("studied the craft book", System.StringComparison.OrdinalIgnoreCase) >= 0);
            int skillSaved = reader.Skill;
            if (reader.Skill >= 35)
                reader.Skill = 33;
            int skillBefore = reader.Skill;
            string book = FindFor(ts, reader.Guild);
            if (book != null)
                Read(reader, book, NpcWorldStore.Today());
            bool learned = NpcLessonChoice.HasWords(lr, "studied the craft book of " + reader.Guild);
            bool skillUp = reader.Skill > skillBefore;
            bool mem = reader.Memories != null && reader.Memories.Exists(m =>
                m != null && m.IndexOf("studied the craft book", System.StringComparison.OrdinalIgnoreCase) >= 0);
            bool ok = shelved && learned && skillUp && mem;
            // Reason: undo chord shelf row + reader lesson/memory/skill/guild so Test stays truthful.
            ts.CraftBooks.RemoveAll(r => r != null && r.IndexOf(note, System.StringComparison.Ordinal) >= 0);
            StripRead(lr, reader.Guild);
            if (reader.Memories != null)
                reader.Memories.RemoveAll(m => m != null &&
                    m.IndexOf("studied the craft book", System.StringComparison.OrdinalIgnoreCase) >= 0);
            reader.Skill = skillSaved;
            if (lentA) author.Guild = savedAuth ?? "";
            if (lentR) reader.Guild = savedRead ?? "";
            NpcSimStore.MarkDirty();
            return Write("craftBook shelved=" + shelved + " learned=" + learned + " skill=" + skillUp +
                         " mem=" + mem + " who=" + reader.Name + " ok=" + ok);
        }

        static void StripRead(LifeState l, string guild)
        {
            if (l == null || l.Lessons == null)
                return;
            string mark = "studied the craft book of " + (guild ?? "");
            l.Lessons.RemoveAll(x => x != null &&
                x.IndexOf(mark, System.StringComparison.OrdinalIgnoreCase) >= 0);
        }

        static string Clip(string s, int n)
        {
            if (string.IsNullOrEmpty(s))
                return "";
            return s.Length <= n ? s : s.Substring(0, n);
        }

        static string Write(string line)
        {
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "craft_book_test.txt"), line);
            }
            catch { }
            return line;
        }
    }
}