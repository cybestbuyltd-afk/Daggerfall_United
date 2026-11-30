// NPC Minds - F-graduate-lesson: finishing apprenticeship records a craft lesson.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcGraduateLessonHeal
    {
        /// <summary>One teach day past DaysToGraduate-1 → lesson "I mastered a …".</summary>
        public static int HealGraduateLesson(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            int day = NpcWorldStore.Today();
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 2)
                    continue;
                NpcProfile mentor = null, youth = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile a = folk[i];
                    if (a == null || !SocietySim.CanAct(a) || a.Occupation == "child")
                        continue;
                    for (int j = 0; j < folk.Count; j++)
                    {
                        NpcProfile b = folk[j];
                        if (b == null || b == a || !SocietySim.CanAct(b) || b.Occupation == "child")
                            continue;
                        mentor = a;
                        youth = b;
                        break;
                    }
                    if (mentor != null)
                        break;
                }
                if (mentor == null || youth == null)
                    continue;
                n++;
                string trade = string.IsNullOrEmpty(mentor.Occupation) ? "smith" : mentor.Occupation;
                LifeState yl = NpcSimStore.Life(youth);
                // Reason: DaysToGraduate=12 — one TickTeachOnce from day 11 finishes and lessons.
                yl.Mentor = mentor.Key + "|11|" + trade;
                if (yl.Lessons != null)
                    yl.Lessons.RemoveAll(x => x != null &&
                        x.IndexOf("I mastered", System.StringComparison.OrdinalIgnoreCase) >= 0);
                string yStat = youth.Status, mStat = mentor.Status;
                youth.Status = "home";
                mentor.Status = "home";
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                NpcApprentice.TickTeachOnce(ot, youth, folk, day);
                youth.Status = yStat;
                mentor.Status = mStat;
                bool ok = string.IsNullOrEmpty(yl.Mentor) &&
                          NpcLessonChoice.HasWords(yl, "I mastered");
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + youth.Name + " mastered " + trade +
                                 " under " + mentor.Name;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " mentor=" + yl.Mentor + " lesson=" +
                             NpcLessonChoice.HasWords(yl, "I mastered");
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "graduate_lesson_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-knowhow-craft — Graduate also Lived craft know-how.
            return okTowns + NpcKnowHowCraftHeal.HealKnowHowCraft(hereR, hereT);
        }
    }
}
