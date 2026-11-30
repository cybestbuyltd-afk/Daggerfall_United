// NPC Minds - F-bully-odds: warm lean blocks shakedown.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcBullyOddsHeal
    {
        /// <summary>Would is true for cold lean and false for warm lean.</summary>
        public static int HealBullyOdds(string hereR, string hereT)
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
                NpcProfile bully = null, cold = null, warm = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child")
                        continue;
                    if (bully == null) { bully = x; continue; }
                    if (cold == null) { cold = x; continue; }
                    warm = x;
                    break;
                }
                if (bully == null || cold == null || warm == null)
                    continue;
                n++;
                NpcTiesRich.Set(bully, cold, 5, 10, 5, 20, 0, 0, "bully odds cold");
                NpcTiesRich.Set(cold, bully, 5, 10, 5, 20, 0, 0, "bully odds cold back");
                NpcTiesRich.Set(bully, warm, 50, 55, 45, 0, 10, 5, "bully odds warm");
                NpcTiesRich.Set(warm, bully, 50, 55, 45, 0, 10, 5, "bully odds warm back");
                bool coldOk = NpcBullyOdds.Would(bully, cold);
                bool warmOk = NpcBullyOdds.Would(bully, warm);
                bool ok = coldOk && !warmOk;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + bully.Name + " cold=" + coldOk + " warm=" + warmOk;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " cold=" + coldOk + " warm=" + warmOk;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "bully_odds_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-accuse-pick — cold lean starts witch claims.
            return okTowns + NpcAccusePickHeal.HealAccusePick(hereR, hereT);
        }
    }
}
