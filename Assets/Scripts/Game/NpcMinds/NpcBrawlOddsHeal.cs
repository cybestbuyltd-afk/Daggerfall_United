// NPC Minds - F-brawl-odds: warm lean blocks fists.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcBrawlOddsHeal
    {
        /// <summary>Would is true for cold lean and false for warm lean.</summary>
        public static int HealBrawlOdds(string hereR, string hereT)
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
                NpcProfile a = null, cold = null, warm = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child")
                        continue;
                    if (a == null) { a = x; continue; }
                    if (cold == null) { cold = x; continue; }
                    warm = x;
                    break;
                }
                if (a == null || cold == null || warm == null)
                    continue;
                n++;
                NpcTiesRich.Set(a, cold, 5, 10, 5, 25, 0, 0, "brawl odds cold");
                NpcTiesRich.Set(cold, a, 5, 10, 5, 25, 0, 0, "brawl odds cold back");
                NpcTiesRich.Set(a, warm, 50, 55, 45, 0, 10, 5, "brawl odds warm");
                NpcTiesRich.Set(warm, a, 50, 55, 45, 0, 10, 5, "brawl odds warm back");
                bool coldOk = NpcBrawlOdds.Would(a, cold);
                bool warmOk = NpcBrawlOdds.Would(a, warm);
                bool ok = coldOk && !warmOk;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + a.Name + " cold=" + coldOk + " warm=" + warmOk;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " cold=" + coldOk + " warm=" + warmOk;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "brawl_odds_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-witness-pick — warmer lean witnesses first.
            return okTowns + NpcWitnessPickHeal.HealWitnessPick(hereR, hereT);
        }
    }
}
