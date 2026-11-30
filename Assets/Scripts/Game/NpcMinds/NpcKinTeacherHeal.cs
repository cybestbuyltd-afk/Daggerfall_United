// NPC Minds - F-kin-teacher: household teachers prefer warm lean + Skill, not list order.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcKinTeacherHeal
    {
        /// <summary>AmongKinTeachers picks warm skilled; cold listed first so KinAdult would lose.</summary>
        public static int HealKinTeacher(string hereR, string hereT)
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
                int roof = child.HomeKey != 0 ? child.HomeKey : 8800 + (n % 97);
                child.HomeKey = roof;
                cold.HomeKey = roof;
                warm.HomeKey = roof;
                child.Occupation = "child";
                cold.Skill = 10;
                warm.Skill = 40;
                // Reason: WriteKin-style labels so IsKin passes without Family helper side effects.
                if (child.Relations == null) child.Relations = new List<string>();
                if (cold.Relations == null) cold.Relations = new List<string>();
                if (warm.Relations == null) warm.Relations = new List<string>();
                child.Relations.RemoveAll(r => r != null && r.StartsWith("parent: "));
                cold.Relations.RemoveAll(r => r != null && r.StartsWith("child: "));
                warm.Relations.RemoveAll(r => r != null && r.StartsWith("child: "));
                child.Relations.Add("parent: " + cold.Name);
                child.Relations.Add("parent: " + warm.Name);
                cold.Relations.Add("child: " + child.Name);
                warm.Relations.Add("child: " + child.Name);
                NpcTiesRich.Set(cold, child, 5, 10, 5, 30, 0, 0, "kin teach cold");
                NpcTiesRich.Set(child, cold, 5, 10, 5, 30, 0, 0, "kin teach cold back");
                NpcTiesRich.Set(warm, child, 55, 70, 60, 0, 5, 0, "kin teach warm");
                NpcTiesRich.Set(child, warm, 55, 70, 60, 0, 5, 0, "kin teach warm back");
                var pool = new List<NpcProfile> { cold, warm, child };
                NpcProfile got = NpcChildLearn.AmongKinTeachers(pool, child);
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
                File.WriteAllText(Path.Combine(dir, "kin_teacher_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: keep SocietyDay heal chain — next living-society gap after kin-teacher.
            return okTowns + NpcHireHandHeal.HealHireHand(hereR, hereT);
        }
    }
}
