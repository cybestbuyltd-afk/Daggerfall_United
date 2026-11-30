// NPC Minds - F-dispute-mediate: WillMediate tipped by respect for mediator.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcDisputeMediateHeal
    {
        /// <summary>High respect→WillMediate; low respect→refuse. Same middling trust.</summary>
        public static int HealDisputeMediate(string hereR, string hereT)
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
                NpcProfile a = null, b = null, med = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child")
                        continue;
                    if (a == null) { a = x; continue; }
                    if (b == null) { b = x; continue; }
                    med = x;
                    break;
                }
                if (a == null || b == null || med == null)
                    continue;
                n++;
                // Reason: score = avg respect + trust/4; 80/70 → ~97 ≥55; 15/40 → ~25 <55.
                NpcTiesRich.Set(a, med, 20, 70, 80, 0, 20, 10, "dispute mediate heal high");
                NpcTiesRich.Set(b, med, 20, 70, 80, 0, 20, 10, "dispute mediate heal high");
                bool highOk = NpcTiesRich.WillMediate(med, a, b);
                NpcTiesRich.Set(a, med, 10, 40, 15, 0, 10, 5, "dispute mediate heal low");
                NpcTiesRich.Set(b, med, 10, 40, 15, 0, 10, 5, "dispute mediate heal low");
                bool lowRefuse = !NpcTiesRich.WillMediate(med, a, b);
                if (highOk && lowRefuse)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + med.Name + " highOk lowRefuse " + a.Name + "/" + b.Name;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " high=" + highOk + " lowRefuse=" + lowRefuse;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "dispute_mediate_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-hire-trust — StaffUp must prefer trusted workers.
            return okTowns + NpcHireTrustHeal.HealHireTrust(hereR, hereT);
        }
    }
}
