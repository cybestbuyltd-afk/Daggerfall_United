// NPC Minds - F-meet-pick: warm partner preferred over cold.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcMeetPickHeal
    {
        /// <summary>Partner picks warm mutual lean over cold.</summary>
        public static int HealMeetPick(string hereR, string hereT)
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
                NpcProfile a = null, warm = null, cold = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child")
                        continue;
                    if (a == null) { a = x; continue; }
                    if (warm == null) { warm = x; continue; }
                    cold = x;
                    break;
                }
                if (a == null || warm == null || cold == null)
                    continue;
                n++;
                NpcTiesRich.Set(a, warm, 50, 55, 45, 0, 10, 5, "meet pick warm");
                NpcTiesRich.Set(warm, a, 50, 55, 45, 0, 10, 5, "meet pick warm back");
                NpcTiesRich.Set(a, cold, 5, 10, 5, 20, 0, 0, "meet pick cold");
                NpcTiesRich.Set(cold, a, 5, 10, 5, 20, 0, 0, "meet pick cold back");
                int warmLean = NpcTiesRich.BallotLean(a, warm) + NpcTiesRich.BallotLean(warm, a);
                int coldLean = NpcTiesRich.BallotLean(a, cold) + NpcTiesRich.BallotLean(cold, a);
                NpcProfile pick = NpcMeetPick.Partner(a, new List<NpcProfile> { a, warm, cold }, null);
                bool ok = warmLean > coldLean && pick == warm;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + a.Name + "->" + warm.Name +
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
                File.WriteAllText(Path.Combine(dir, "meet_pick_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-feed-pick — warmer helpers feed first.
            return okTowns + NpcFeedPickHeal.HealFeedPick(hereR, hereT);
        }
    }
}
