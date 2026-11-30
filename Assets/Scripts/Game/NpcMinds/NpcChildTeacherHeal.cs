// NPC Minds - F-child-teacher: institution teachers prefer warm lean + Skill, not list order.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcChildTeacherHeal
    {
        /// <summary>AmongTeachers picks warm skilled; cold listed first so InstAdult would lose.</summary>
        public static int HealChildTeacher(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 3)
                    continue;
                NpcProfile child = null, cold = null, warm = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Protected)
                        continue;
                    if (child == null) { child = x; continue; }
                    if (cold == null) { cold = x; continue; }
                    warm = x;
                    break;
                }
                if (child == null || cold == null || warm == null)
                    continue;
                n++;
                child.Occupation = "child";
                cold.Guild = "Fighters Guild";
                warm.Guild = "Fighters Guild";
                cold.Skill = 10;
                warm.Skill = 40;
                NpcTiesRich.Set(cold, child, 5, 10, 5, 30, 0, 0, "teacher cold");
                NpcTiesRich.Set(child, cold, 5, 10, 5, 30, 0, 0, "teacher cold back");
                NpcTiesRich.Set(warm, child, 55, 70, 60, 0, 5, 0, "teacher warm");
                NpcTiesRich.Set(child, warm, 55, 70, 60, 0, 5, 0, "teacher warm back");
                var pool = new List<NpcProfile> { cold, warm, child };
                NpcProfile got = NpcChildInst.AmongTeachers(child, pool);
                int hi = warm.Skill + NpcTiesRich.BallotLean(warm, child) + NpcTiesRich.BallotLean(child, warm);
                int lo = cold.Skill + NpcTiesRich.BallotLean(cold, child) + NpcTiesRich.BallotLean(child, cold);
                bool ok = got == warm && hi > lo;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + warm.Name + " sk=" + warm.Skill +
                                 " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " got=" + (got != null ? got.Name : "?") +
                             " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "child_teacher_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: keep SocietyDay heal chain — next living-society gap after child-teacher.
            return okTowns + NpcKinTeacherHeal.HealKinTeacher(hereR, hereT);
        }
    }
}
