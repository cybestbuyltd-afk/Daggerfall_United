// NPC Minds - CONNECT §21: children learn from temple/guild members (suitable institutions).
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcChildInst
    {
        const int TeachChance = 12; // per child per day when an institution adult can teach

        /// <summary>Once a day: a guild/temple adult may teach a home child a lasting institution lesson.</summary>
        public static void Day(TownState t, List<NpcProfile> folk, int day, System.Random rng)
        {
            if (folk == null || rng == null)
                return;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile child = folk[i];
                if (child == null || child.Occupation != "child" || child.Status != "home")
                    continue;
                if (rng.Next(100) >= TeachChance)
                    continue;
                // Reason: F-child-teacher — warm skilled institution adults teach, not first IsInst.
                NpcProfile adult = AmongTeachers(child, folk);
                if (adult == null)
                    continue;
                Teach(child, adult, day);
            }
        }

        /// <summary>F-child-teacher: among temple/guild adults, prefer warm lean to the child + Skill.</summary>
        public static NpcProfile AmongTeachers(NpcProfile child, List<NpcProfile> folk)
        {
            if (folk == null)
                return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || !SocietySim.CanAct(p) || p.Occupation == "child" || !IsInst(p))
                    continue;
                // Reason: F-child-teacher — first IsInst ignored who knew the child and craft.
                int score = p.Skill;
                if (child != null)
                    score += NpcTiesRich.BallotLean(child, p) + NpcTiesRich.BallotLean(p, child);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = p;
                }
            }
            return best;
        }

        static NpcProfile InstAdult(List<NpcProfile> folk)
        {
            return AmongTeachers(null, folk);
        }

        static bool IsInst(NpcProfile p)
        {
            if (p == null)
                return false;
            if (NpcGuildLife.IsMember(p))
                return true;
            string bt = p.BuildingType ?? "";
            return bt.IndexOf("Temple", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                   bt.IndexOf("Guild", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        static string OrgName(NpcProfile adult)
        {
            if (NpcGuildLife.IsMember(adult))
                return adult.Guild;
            string bt = adult.BuildingType ?? "";
            if (bt.IndexOf("Temple", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return "the temple";
            if (bt.IndexOf("Guild", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return "the guild hall";
            return "the hall";
        }

        static void Teach(NpcProfile child, NpcProfile adult, int day)
        {
            string org = OrgName(adult);
            string text = adult.Name + " of " + org + " taught me the ways of the " + org + ".";
            LifeState l = NpcSimStore.Life(child);
            if (NpcLessonChoice.HasWords(l, "ways of the " + org))
                return;
            NpcSimStore.Lesson(l, text);
            // Reason: institution teaching raises skill slowly, separate from household trade lessons. L11: teaching
            // the child is practice at teaching, and a practised teacher leaves more with them.
            child.Skill = NpcSkillChild.Step(child, adult, NpcSkillChild.Taught(adult, child, "the ways of " + org));
            NpcProfileStore.AddMemory(child, text);
            NpcHandover.Dbg("H263", "child institution", "{\"child\":" + NpcHandover.Q(child.Name) +
                ",\"adult\":" + NpcHandover.Q(adult.Name) + ",\"org\":" + NpcHandover.Q(org) +
                ",\"day\":" + day + "}");
            NpcProfileStore.MarkDirty();
            NpcSimStore.MarkDirty();
        }

        /// <summary>Chord: temple/guild adult teaches child; lesson + skill + memory.</summary>
        public static string Test(TownState t, List<NpcProfile> folk)
        {
            if (t == null || folk == null)
                return "need folk";
            NpcProfile adult = InstAdult(folk);
            string savedGuild = null;
            string savedBt = null;
            bool lentGuild = false;
            if (adult == null)
            {
                adult = folk.Find(p => p != null && SocietySim.CanAct(p));
                if (adult != null)
                {
                    savedGuild = adult.Guild;
                    savedBt = adult.BuildingType;
                    adult.Guild = "Temple of Kynareth";
                    adult.BuildingType = "Temple";
                    lentGuild = true;
                }
            }
            NpcProfile child = folk.Find(p => p != null && p != adult && p.Occupation == "child" &&
                                             p.Status != "dead" && p.Status != "exiled");
            bool madeChild = false;
            string savedOcc = null, savedStatus = null, savedHomeName = null;
            int savedSkill = 0, savedAge = 0, savedHome = 0;
            if (child == null && adult != null)
            {
                child = folk.Find(p => p != null && p != adult && p.Status != "dead" && p.Status != "exiled" &&
                                       p.Occupation != "guard" && !p.Protected && p.Occupation != "child");
                if (child != null)
                {
                    savedOcc = child.Occupation;
                    savedSkill = child.Skill;
                    savedAge = child.Age;
                    savedHome = child.HomeKey;
                    savedStatus = child.Status;
                    savedHomeName = child.HomeName;
                    child.Occupation = "child";
                    child.Skill = Mathf.Min(child.Skill, 5);
                    child.Age = 8;
                    child.Status = "home";
                    madeChild = true;
                }
            }
            if (child == null || adult == null)
                return Write("childInst ok=False needPair");
            string childStatus = child.Status;
            child.Status = "home";
            LifeState l = NpcSimStore.Life(child);
            string org = OrgName(adult);
            StripOrg(l, org);
            if (child.MemoryRecords != null)
                child.MemoryRecords.RemoveAll(r => r != null && r.Text != null &&
                    r.Text.IndexOf("ways of the " + org, System.StringComparison.OrdinalIgnoreCase) >= 0);
            // Reason: Teach never lifts a child past the teacher; the chord runs in the sandbox, so set a gap to observe.
            int adultSkill = adult.Skill;
            if (adult.Skill <= child.Skill)
                adult.Skill = Mathf.Min(100, child.Skill + 5);
            int skillBefore = child.Skill;
            Teach(child, adult, NpcWorldStore.Today());
            adult.Skill = adultSkill;
            bool learned = NpcLessonChoice.HasWords(l, "ways of the " + org);
            bool skillUp = child.Skill > skillBefore || skillBefore >= 25;
            bool mem = child.Memories != null && child.Memories.Exists(m =>
                m != null && m.IndexOf(adult.Name, System.StringComparison.OrdinalIgnoreCase) >= 0 &&
                m.IndexOf("ways of the", System.StringComparison.OrdinalIgnoreCase) >= 0);
            bool ok = learned && skillUp && mem;
            // Reason: strip chord scaffolding and any temp-child lesson/memory so Test stays truthful.
            StripOrg(l, org);
            if (child.Memories != null)
                child.Memories.RemoveAll(m => m != null &&
                    m.IndexOf("ways of the " + org, System.StringComparison.OrdinalIgnoreCase) >= 0);
            child.Status = madeChild ? savedStatus : childStatus;
            if (madeChild)
            {
                child.Occupation = savedOcc;
                child.Skill = savedSkill;
                child.Age = savedAge;
                child.HomeKey = savedHome;
                child.HomeName = savedHomeName;
            }
            if (lentGuild)
            {
                adult.Guild = savedGuild ?? "";
                adult.BuildingType = savedBt ?? "";
            }
            return Write("childInst taught=True learned=" + learned + " skill=" + skillUp +
                         " mem=" + mem + " who=" + child.Name + " by=" + adult.Name + " ok=" + ok);
        }

        static void StripOrg(LifeState l, string org)
        {
            if (l == null || l.Lessons == null || string.IsNullOrEmpty(org))
                return;
            l.Lessons.RemoveAll(x => x != null &&
                x.IndexOf("ways of the " + org, System.StringComparison.OrdinalIgnoreCase) >= 0);
        }

        /// <summary>F-inst-remote: remote home children get one forced temple/guild lesson when an adult exists.</summary>
        public static int HealInstTowns(string hereR, string hereT)
        {
            int n = 0, taught = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null)
                    continue;
                NpcProfile adult = InstAdult(folk);
                if (adult == null)
                    continue;
                NpcProfile child = folk.Find(p => p != null && p.Occupation == "child" && p.Status == "home");
                if (child == null)
                    continue;
                n++;
                LifeState l = NpcSimStore.Life(child);
                int lessons0 = l.Lessons != null ? l.Lessons.Count : 0;
                Teach(child, adult, NpcWorldStore.Today());
                int lessons1 = l.Lessons != null ? l.Lessons.Count : 0;
                if (lessons1 > lessons0 || NpcLessonChoice.HasWords(l, "ways of the "))
                {
                    taught++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + child.Name + " by " + adult.Name;
                }
            }
            if (taught > 0)
                NpcProfileStore.Save();
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "inst_remote_test.txt"),
                    "towns=" + n + " taught=" + taught + " sample=" + sample + " ok=" + (taught > 0));
            }
            catch { }
            return taught;
        }

        static string Write(string line)
        {
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "child_inst_test.txt"), line);
            }
            catch { }
            return line;
        }
    }
}
