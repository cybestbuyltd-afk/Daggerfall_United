// NPC Minds - F-works-learned: Finished-works lesson raises works Stance by +15.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcWorksLearnedHeal
    {
        /// <summary>F-works-learned: plant voters-reward lesson then Stance rises exactly +15.</summary>
        public static int HealWorksLearned(string hereR, string hereT)
        {
            int n = 0, leaned = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            int day = NpcWorldStore.Today();
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 5)
                    continue;
                NpcProfile by = null;
                if (ots.Council != null && ots.Council.Count > 0)
                    by = NpcProfileStore.FindByKey(ots.Council[0]);
                if (by == null)
                    by = folk.Find(x => x != null && SocietySim.CanAct(x) && x.Occupation != "child");
                if (by == null)
                    continue;
                // Reason: proposer Stance is locked at 100; measure a different adult.
                NpcProfile voter = folk.Find(x => x != null && x.Key != by.Key &&
                    SocietySim.CanAct(x) && x.Occupation != "child");
                if (voter == null)
                    continue;
                n++;
                if (voter.Memories == null)
                    voter.Memories = new List<string>();
                LifeState vl = NpcSimStore.Life(voter);
                if (vl.Lessons == null)
                    vl.Lessons = new List<string>();
                // Reason: strip first so the +15 must come from re-planting the lesson.
                vl.Lessons.RemoveAll(m => m != null &&
                    m.IndexOf("Finished public works raise") >= 0);
                ots.Purse = Mathf.Max(ots.Purse, 500);
                var motion = new CouncilMotion
                {
                    Id = NpcSimStore.NextId(),
                    Kind = "works",
                    Text = "heal learned works stance",
                    ByKey = by.Key,
                    ByName = by.Name,
                    Target = NpcPublicWorks.Granary,
                    Cost = 50,
                    Day = day,
                    Status = "open",
                    Why = "heal"
                };
                int before = NpcPublicWorks.Stance(voter, motion, ots);
                NpcSimStore.Lesson(vl,
                    "Finished public works raise a councillor's standing with the voters.");
                int after = NpcPublicWorks.Stance(voter, motion, ots);
                bool ok = NpcLessonChoice.HasWords(vl, "Finished public works raise") &&
                          after == before + 15;
                if (ok)
                {
                    leaned++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + voter.Name + " " + before + "->" + after;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " before=" + before + " after=" + after +
                             " lesson=" + NpcLessonChoice.HasWords(vl, "Finished public works raise");
            }
            if (leaned > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "works_learned_test.txt"),
                    "towns=" + n + " leaned=" + leaned + " sample=" + sample +
                    " ok=" + (leaned > 0 && leaned * 2 >= n));
            }
            catch { }
            return leaned + NpcWorksFailHeal.HealWorksFail(hereR, hereT);
        }
    }
}
