// NPC Minds - CONNECT §21: guild/temple members get bounded craft drills (not instant mastery).
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcGuildTrain
    {
        const int TrainChance = 14; // per member per day when home and free of a guild need
        const int SkillCap = 40;

        /// <summary>Once a day: a home guild member may drill craft and keep a lasting lesson.</summary>
        public static void Day(TownState t, List<NpcProfile> folk, int day, System.Random rng)
        {
            if (folk == null || rng == null)
                return;
            // Reason: F-guild-drill — once-a-day drill goes to the most ambitious skilled member, not list order.
            NpcProfile p = NpcGuildDrillPick.Among(folk);
            if (p == null || rng.Next(100) >= TrainChance)
                return;
            Drill(p, day);
        }

        static void Drill(NpcProfile p, int day)
        {
            string guild = p.Guild;
            string text = "My guild (" + guild + ") drilled me in their craft.";
            LifeState l = NpcSimStore.Life(p);
            if (NpcLessonChoice.HasWords(l, "drilled me in their craft"))
                return;
            NpcSimStore.Lesson(l, text);
            if (p.Skill < SkillCap)
                p.Skill = Mathf.Min(SkillCap, p.Skill + 1);
            NpcProfileStore.AddMemory(p, text);
            // Reason: CONNECT §21 - drills leave a town craft book others can study later.
            TownState town = NpcWorldStore.Town(p.Region, p.Town);
            if (town != null)
                NpcCraftBook.Record(town, p, guild, text);
            NpcHandover.Dbg("H264", "guild train", "{\"npc\":" + NpcHandover.Q(p.Name) +
                ",\"guild\":" + NpcHandover.Q(guild) + ",\"day\":" + day + "}");
            NpcProfileStore.MarkDirty();
            NpcSimStore.MarkDirty();
        }

        /// <summary>Chord: member drills → lesson + skill bump + memory.</summary>
        public static string Test(TownState t, List<NpcProfile> folk)
        {
            if (t == null || folk == null)
                return "need folk";
            NpcProfile p = folk.Find(x => x != null && NpcGuildLife.IsMember(x) && SocietySim.CanAct(x));
            string savedGuild = null;
            bool lent = false;
            if (p == null)
            {
                p = folk.Find(x => x != null && SocietySim.CanAct(x));
                if (p != null)
                {
                    savedGuild = p.Guild;
                    p.Guild = "Fighters Guild";
                    lent = true;
                }
            }
            if (p == null)
                return Write("guildTrain ok=False needMember");
            LifeState l = NpcSimStore.Life(p);
            StripDrill(l);
            if (p.Memories != null)
                p.Memories.RemoveAll(m => m != null &&
                    m.IndexOf("drilled me in their craft", System.StringComparison.OrdinalIgnoreCase) >= 0);
            // Reason: Note also dedupes on MemoryRecords; a real earlier drill's record blocked the test memory.
            if (p.MemoryRecords != null)
                p.MemoryRecords.RemoveAll(r => r != null && r.Text != null &&
                    r.Text.IndexOf("drilled me in their craft", System.StringComparison.OrdinalIgnoreCase) >= 0);
            int skillSaved = p.Skill;
            // Reason: lower skill so the drill bump is observable even near SkillCap.
            if (p.Skill >= SkillCap)
                p.Skill = SkillCap - 2;
            int skillBefore = p.Skill;
            Drill(p, NpcWorldStore.Today());
            bool learned = NpcLessonChoice.HasWords(l, "drilled me in their craft");
            bool skillUp = p.Skill > skillBefore;
            bool mem = p.Memories != null && p.Memories.Exists(m =>
                m != null && m.IndexOf("drilled me in their craft", System.StringComparison.OrdinalIgnoreCase) >= 0);
            bool ok = learned && skillUp && mem;
            // Reason: strip chord lesson/memory/skill/guild/book so Test invents nothing lasting.
            StripDrill(l);
            if (p.Memories != null)
                p.Memories.RemoveAll(m => m != null &&
                    m.IndexOf("drilled me in their craft", System.StringComparison.OrdinalIgnoreCase) >= 0);
            p.Skill = skillSaved;
            TownSim ts = NpcSimStore.Town(t.Region, t.Town);
            if (ts != null && ts.CraftBooks != null)
                ts.CraftBooks.RemoveAll(r => r != null &&
                    r.IndexOf("drilled me in their craft", System.StringComparison.OrdinalIgnoreCase) >= 0);
            if (lent)
                p.Guild = savedGuild ?? "";
            return Write("guildTrain drilled=True learned=" + learned + " skill=" + skillUp +
                         " mem=" + mem + " who=" + p.Name + " ok=" + ok);
        }

        static void StripDrill(LifeState l)
        {
            if (l == null || l.Lessons == null)
                return;
            l.Lessons.RemoveAll(x => x != null &&
                x.IndexOf("drilled me in their craft", System.StringComparison.OrdinalIgnoreCase) >= 0);
        }

        /// <summary>F-craft-remote: enroll hall staff and drill so empty remote CraftBooks get a real shelf row.</summary>
        public static int HealCraftTowns(int day, string hereR, string hereT)
        {
            int n = 0, seeded = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                if (!NpcPublicWorks.Has(ots, NpcWorksPick.Guildhall))
                    continue;
                int books0 = ots.CraftBooks != null ? ots.CraftBooks.Count : 0;
                if (books0 > 0)
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                NpcGuildLife.EnrollHall(ots, folk);
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                System.Random rng = new System.Random(day * 29 + ots.Town.GetHashCode());
                Day(ot, folk, day, rng);
                // Reason: TrainChance may miss; force one drill so the shelf is not empty forever.
                // Reason: F-guild-drill — force path also uses Among, not first guild Find.
                NpcProfile m = NpcGuildDrillPick.Among(folk);
                if (m != null && (ots.CraftBooks == null || ots.CraftBooks.Count == 0))
                    Drill(m, day);
                NpcCraftBook.Day(ot, folk, day, rng);
                n++;
                int books1 = ots.CraftBooks != null ? ots.CraftBooks.Count : 0;
                if (books1 > books0)
                {
                    seeded++;
                    if (sample.Length == 0)
                        sample = ots.Town + " books=" + books1 + " who=" + (m != null ? m.Name : "?");
                }
            }
            if (seeded > 0)
                NpcSimStore.MarkDirty();
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "craft_remote_test.txt"),
                    "towns=" + n + " seeded=" + seeded + " sample=" + sample + " ok=" + (seeded > 0 || n == 0));
            }
            catch { }
            // Reason: F-craft-read - towns that already have books still need someone to study them.
            return seeded + NpcCraftBook.HealReadTowns(hereR, hereT);
        }

        static string Write(string line)
        {
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "guild_train_test.txt"), line);
            }
            catch { }
            return line;
        }
    }
}
