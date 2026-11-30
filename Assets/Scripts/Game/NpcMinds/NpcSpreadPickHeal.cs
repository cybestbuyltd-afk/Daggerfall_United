// NPC Minds - F-spread-pick: warm listener preferred over cold.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcSpreadPickHeal
    {
        /// <summary>Listener picks warm lean over cold lean.</summary>
        public static int HealSpreadPick(string hereR, string hereT)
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
                NpcProfile teller = null, warm = null, cold = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child")
                        continue;
                    if (teller == null) { teller = x; continue; }
                    if (warm == null) { warm = x; continue; }
                    cold = x;
                    break;
                }
                if (teller == null || warm == null || cold == null)
                    continue;
                n++;
                warm.Status = "home";
                cold.Status = "home";
                NpcTiesRich.Set(teller, warm, 55, 60, 50, 0, 10, 5, "spread pick warm");
                NpcTiesRich.Set(teller, cold, 5, 10, 5, 20, 0, 0, "spread pick cold");
                int warmLean = NpcTiesRich.BallotLean(teller, warm);
                int coldLean = NpcTiesRich.BallotLean(teller, cold);
                NpcProfile pick = NpcSpreadPick.Listener(teller, new List<NpcProfile> { teller, warm, cold }, "Nobody", null);
                bool ok = warmLean > coldLean && pick == warm;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + teller.Name + "->" + warm.Name +
                                 " hi=" + warmLean + " lo=" + coldLean;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " pick=" + (pick != null ? pick.Name : "?") +
                             " hi=" + warmLean + " lo=" + coldLean;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "spread_pick_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-meet-pick — warm partners meet more often.
            return okTowns + NpcMeetPickHeal.HealMeetPick(hereR, hereT);
        }
    }
}
