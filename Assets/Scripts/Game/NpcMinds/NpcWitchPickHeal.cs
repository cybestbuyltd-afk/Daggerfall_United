// NPC Minds - F-witch-pick: cold odd suspect preferred over warm.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcWitchPickHeal
    {
        /// <summary>AmongOdd picks cold lean over warm lean.</summary>
        public static int HealWitchPick(string hereR, string hereT)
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
                NpcProfile acc = null, cold = null, warm = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child")
                        continue;
                    if (acc == null) { acc = x; continue; }
                    if (cold == null) { cold = x; continue; }
                    warm = x;
                    break;
                }
                if (acc == null || cold == null || warm == null)
                    continue;
                n++;
                NpcTiesRich.Set(acc, cold, 5, 10, 5, 20, 0, 0, "witch pick cold base");
                NpcTiesRich.Set(acc, warm, 55, 60, 50, 0, 10, 5, "witch pick warm base");
                int coldLean = NpcTiesRich.BallotLean(acc, cold);
                int warmLean = NpcTiesRich.BallotLean(acc, warm);
                NpcProfile pick = NpcWitchPick.AmongOdd(acc, new List<NpcProfile> { cold, warm }, null);
                bool ok = coldLean < warmLean && pick == cold;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + acc.Name + "->" + cold.Name +
                                 " lo=" + coldLean + " hi=" + warmLean;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " pick=" + (pick != null ? pick.Name : "?") +
                             " lo=" + coldLean + " hi=" + warmLean;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "witch_pick_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-spread-pick — warm listeners hear rumours first.
            return okTowns + NpcSpreadPickHeal.HealSpreadPick(hereR, hereT);
        }
    }
}
