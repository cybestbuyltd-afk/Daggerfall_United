// NPC Minds - F-repay-oblig: WillRepay tipped by obligation to lender.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcRepayObligHeal
    {
        /// <summary>High oblig→WillRepay; low oblig→refuse even with spare gold.</summary>
        public static int HealRepayOblig(string hereR, string hereT)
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
                if (folk == null || folk.Count < 2)
                    continue;
                NpcProfile borrower = null, lender = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child")
                        continue;
                    if (borrower == null) { borrower = x; continue; }
                    lender = x;
                    break;
                }
                if (borrower == null || lender == null)
                    continue;
                n++;
                // Reason: score = oblig + trust/2 + …; oblig 70 → ≥40; oblig 5 + trust 20 → ~20.
                NpcTiesRich.Set(borrower, lender, 10, 50, 50, 0, 20, 70, "repay oblig heal high");
                bool highOk = NpcTiesRich.WillRepay(borrower, lender);
                NpcTiesRich.Set(borrower, lender, 0, 20, 30, 5, 0, 5, "repay oblig heal low");
                bool lowRefuse = !NpcTiesRich.WillRepay(borrower, lender);
                if (highOk && lowRefuse)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + borrower.Name + "->" + lender.Name + " highOk lowRefuse";
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " high=" + highOk + " lowRefuse=" + lowRefuse;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "repay_oblig_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-graduate-lesson — finishing apprenticeship records a craft lesson.
            return okTowns + NpcGraduateLessonHeal.HealGraduateLesson(hereR, hereT);
        }
    }
}
