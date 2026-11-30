// NPC Minds - F-fight-odds: high fear raises street-fight chance.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcFightOddsHeal
    {
        /// <summary>High-fear foe Chance exceeds low-fear foe Chance.</summary>
        public static int HealFightOdds(string hereR, string hereT)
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
                NpcProfile a = null, hot = null, cool = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child")
                        continue;
                    if (a == null) { a = x; continue; }
                    if (hot == null) { hot = x; continue; }
                    cool = x;
                    break;
                }
                if (a == null || hot == null || cool == null)
                    continue;
                n++;
                NpcTiesRich.Set(a, hot, 10, 20, 10, 80, 0, 0, "fight odds hot fear");
                NpcTiesRich.Set(a, cool, 20, 40, 20, 5, 0, 0, "fight odds cool fear");
                double hi = NpcFightOdds.Chance(a, hot);
                double lo = NpcFightOdds.Chance(a, cool);
                bool ok = hi > lo;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + a.Name + " hi=" + hi.ToString("0.###") +
                                 " lo=" + lo.ToString("0.###");
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " hi=" + hi.ToString("0.###") + " lo=" + lo.ToString("0.###");
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "fight_odds_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-witch-pick — cold odd suspects preferred.
            return okTowns + NpcWitchPickHeal.HealWitchPick(hereR, hereT);
        }
    }
}
