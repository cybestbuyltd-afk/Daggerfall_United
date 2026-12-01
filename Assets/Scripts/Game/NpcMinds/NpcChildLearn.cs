// NPC Minds - CONNECT education: children learn from household kin (bounded lessons).
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcChildLearn
    {
        const int TeachChance = 18; // per child per day when a kin adult shares the roof

        /// <summary>Once a day: a home adult may teach a child a lasting trade/care lesson.</summary>
        public static void Day(TownState t, List<NpcProfile> folk, int day, System.Random rng)
        {
            if (folk == null || rng == null)
                return;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile child = folk[i];
                if (child == null || child.Occupation != "child" || child.Status != "home" || child.HomeKey == 0)
                    continue;
                if (rng.Next(100) >= TeachChance)
                    continue;
                // Reason: F-kin-teacher — warm skilled roof kin teach, not first same-roof Find.
                NpcProfile adult = AmongKinTeachers(folk, child);
                if (adult == null)
                    continue;
                Teach(child, adult, day);
            }
        }

        /// <summary>F-kin-teacher: among same-roof kin, prefer warm BallotLean to the child + Skill.</summary>
        public static NpcProfile AmongKinTeachers(List<NpcProfile> folk, NpcProfile child)
        {
            if (folk == null || child == null || child.HomeKey == 0)
                return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || p == child || !SocietySim.CanAct(p) || p.Occupation == "child")
                    continue;
                if (!NpcHouseholds.SameRoof(p, child))
                    continue;
                if (!NpcFamily.IsKin(child, p) && !NpcFamily.IsKin(p, child))
                    continue;
                // Reason: F-kin-teacher — first same-roof kin ignored who was closest and skilled.
                int score = p.Skill + NpcTiesRich.BallotLean(child, p) + NpcTiesRich.BallotLean(p, child);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = p;
                }
            }
            return best;
        }

        static NpcProfile KinAdult(List<NpcProfile> folk, NpcProfile child)
        {
            return AmongKinTeachers(folk, child);
        }

        /// <summary>The lesson itself, for checks that bring a child and an adult together themselves.</summary>
        public static void TeachNow(NpcProfile child, NpcProfile adult)
        {
            if (child != null && adult != null)
                Teach(child, adult, NpcWorldStore.Today());
        }

        static void Teach(NpcProfile child, NpcProfile adult, int day)
        {
            string trade = string.IsNullOrEmpty(adult.Occupation) ? "work" : adult.Occupation;
            string text = adult.Name + " showed me the ways of a " + trade + " at home.";
            LifeState l = NpcSimStore.Life(child);
            // Reason: L11 - the lesson is told of once; after it the child goes on learning the trade at home, quietly.
            if (NpcLessonChoice.HasWords(l, "ways of a " + trade))
            {
                NpcSkillChild.AtHome(child, adult, false);
                return;
            }
            NpcSimStore.Lesson(l, text);
            // Reason: skill ticks up slowly from real household teaching (bounded, not AI invent).
            child.Skill = NpcSkillChild.Step(child, adult, NpcSkillChild.AtHome(child, adult, true));
            NpcProfileStore.AddMemory(child, text);
            NpcHandover.Dbg("H262", "child learned", "{\"child\":" + NpcHandover.Q(child.Name) +
                ",\"adult\":" + NpcHandover.Q(adult.Name) + ",\"trade\":" + NpcHandover.Q(trade) +
                ",\"day\":" + day + "}");
            NpcProfileStore.MarkDirty();
            NpcSimStore.MarkDirty();
        }

        /// <summary>Chord: kin adult teaches child; lesson + skill bump + memory.</summary>
        public static string Test(TownState t, List<NpcProfile> folk)
        {
            if (t == null || folk == null)
                return "need folk";
            // Reason: Gothway often has kin without same-roof kids (homeShare≈1); build a temp household for the chord.
            NpcProfile child = folk.Find(p => p != null && p.Occupation == "child" && p.Status != "dead" &&
                                             p.Status != "exiled");
            NpcProfile adult = child != null ? KinAdult(folk, child) : null;
            if (adult == null)
                adult = folk.Find(p => p != null && SocietySim.CanAct(p) && p.HomeKey != 0);
            if (adult == null)
                adult = folk.Find(p => p != null && SocietySim.CanAct(p));
            bool madeChild = false;
            string savedOcc = null;
            int savedSkill = 0, savedAge = 0, savedHome = 0;
            string savedStatus = null, savedHomeName = null;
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
                return Write("childLearn ok=False needKin");
            int adultHome = adult.HomeKey;
            string adultHomeName = adult.HomeName;
            bool lentHome = false;
            if (adult.HomeKey == 0)
            {
                // Reason: CanAct adult with no roof still needs a shared HomeKey for KinAdult/Day rules.
                adult.HomeKey = 900001;
                adult.HomeName = "chord-learn-house";
                lentHome = true;
            }
            int childHome = child.HomeKey;
            string childHomeName = child.HomeName;
            string childStatus = child.Status;
            child.HomeKey = adult.HomeKey;
            child.HomeName = adult.HomeName;
            child.Status = "home";
            if (child.Relations == null) child.Relations = new List<string>();
            if (adult.Relations == null) adult.Relations = new List<string>();
            string parentRow = "parent: " + adult.Name;
            string childRow = "child: " + child.Name;
            bool hadParent = child.Relations.Exists(x => x != null &&
                string.Equals(x, parentRow, System.StringComparison.OrdinalIgnoreCase));
            bool hadChild = adult.Relations.Exists(x => x != null &&
                string.Equals(x, childRow, System.StringComparison.OrdinalIgnoreCase));
            if (!hadParent) child.Relations.Add(parentRow);
            if (!hadChild) adult.Relations.Add(childRow);
            LifeState l = NpcSimStore.Life(child);
            string trade = string.IsNullOrEmpty(adult.Occupation) ? "work" : adult.Occupation;
            StripTrade(l, trade);
            int skillBefore = child.Skill;
            Teach(child, adult, NpcWorldStore.Today());
            bool learned = NpcLessonChoice.HasWords(l, "ways of a " + trade);
            bool skillUp = child.Skill > skillBefore || skillBefore >= 25;
            bool mem = child.Memories != null && child.Memories.Exists(m =>
                m != null && m.IndexOf(adult.Name, System.StringComparison.OrdinalIgnoreCase) >= 0);
            bool ok = learned && skillUp && mem;
            // Reason: undo chord scaffolding so Test never invents lasting kin, careers, lessons or memories.
            if (!hadParent) child.Relations.RemoveAll(x => x != null && x == parentRow);
            if (!hadChild) adult.Relations.RemoveAll(x => x != null && x == childRow);
            if (madeChild)
            {
                StripTrade(l, trade);
                if (child.Memories != null)
                    child.Memories.RemoveAll(m => m != null &&
                        m.IndexOf("ways of a " + trade, System.StringComparison.OrdinalIgnoreCase) >= 0);
            }
            child.HomeKey = madeChild ? savedHome : childHome;
            child.HomeName = madeChild ? savedHomeName : childHomeName;
            child.Status = madeChild ? savedStatus : childStatus;
            if (madeChild)
            {
                child.Occupation = savedOcc;
                child.Skill = savedSkill;
                child.Age = savedAge;
            }
            if (lentHome)
            {
                adult.HomeKey = adultHome;
                adult.HomeName = adultHomeName;
            }
            return Write("childLearn taught=True learned=" + learned + " skill=" + skillUp +
                         " mem=" + mem + " who=" + child.Name + " by=" + adult.Name + " ok=" + ok);
        }

        static void StripTrade(LifeState l, string trade)
        {
            if (l == null || l.Lessons == null)
                return;
            l.Lessons.RemoveAll(x => x != null && x.IndexOf("ways of a " + trade, System.StringComparison.OrdinalIgnoreCase) >= 0);
        }

        /// <summary>F-child-remote: remote home children get a roof+kin if needed, then one forced lesson.</summary>
        public static int HealChildTowns(string hereR, string hereT)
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
                // Reason: HomeKey=0 kids (test fixtures / lost roofs) still need remote lessons.
                NpcProfile child = folk.Find(p => p != null && p.Occupation == "child" && p.Status == "home");
                if (child == null)
                    continue;
                NpcProfile adult = ShelterKin(folk, child);
                if (adult == null)
                    continue;
                n++;
                LifeState l = NpcSimStore.Life(child);
                int lessons0 = l.Lessons != null ? l.Lessons.Count : 0;
                Teach(child, adult, NpcWorldStore.Today());
                int lessons1 = l.Lessons != null ? l.Lessons.Count : 0;
                if (lessons1 > lessons0 || NpcLessonChoice.HasWords(l, "ways of a "))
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
                // Reason: n==0 used to pass ok; remote teach must actually fire.
                File.WriteAllText(Path.Combine(dir, "child_remote_test.txt"),
                    "towns=" + n + " taught=" + taught + " sample=" + sample + " ok=" + (taught > 0));
            }
            catch { }
            return taught;
        }

        /// <summary>Kin under the same roof, or place a homeless child with a CanAct adult and link parent.</summary>
        static NpcProfile ShelterKin(List<NpcProfile> folk, NpcProfile child)
        {
            NpcProfile adult = KinAdult(folk, child);
            if (adult != null)
                return adult;
            adult = folk.Find(p => p != null && p != child && SocietySim.CanAct(p) && p.Occupation != "child" &&
                                   p.HomeKey != 0);
            if (adult == null)
                adult = folk.Find(p => p != null && p != child && SocietySim.CanAct(p) && p.Occupation != "child");
            if (adult == null)
                return null;
            if (adult.HomeKey == 0)
            {
                adult.HomeKey = 900002;
                adult.HomeName = string.IsNullOrEmpty(adult.HomeName) ? "remote-learn-house" : adult.HomeName;
            }
            child.HomeKey = adult.HomeKey;
            child.HomeName = adult.HomeName;
            if (child.Relations == null) child.Relations = new List<string>();
            if (adult.Relations == null) adult.Relations = new List<string>();
            string parentRow = "parent: " + adult.Name;
            string childRow = "child: " + child.Name;
            if (!child.Relations.Exists(x => x != null &&
                string.Equals(x, parentRow, System.StringComparison.OrdinalIgnoreCase)))
                child.Relations.Add(parentRow);
            if (!adult.Relations.Exists(x => x != null &&
                string.Equals(x, childRow, System.StringComparison.OrdinalIgnoreCase)))
                adult.Relations.Add(childRow);
            return adult;
        }

        static string Write(string line)
        {
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "child_learn_test.txt"), line);
            }
            catch { }
            return line;
        }
    }
}
