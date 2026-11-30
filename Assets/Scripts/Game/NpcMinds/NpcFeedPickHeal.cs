// NPC Minds - F-feed-pick: warmer helper preferred when hungry.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcFeedPickHeal
    {
        /// <summary>Helper picks warm lean over cold lean (both kin-eligible).</summary>
        public static int HealFeedPick(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            int day = NpcWorldStore.Today();
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 3)
                    continue;
                NpcProfile hungry = null, warm = null, cold = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child")
                        continue;
                    if (hungry == null) { hungry = x; continue; }
                    if (warm == null) { warm = x; continue; }
                    cold = x;
                    break;
                }
                if (hungry == null || warm == null || cold == null)
                    continue;
                n++;
                LifeState lh = NpcSimStore.Life(hungry), lw = NpcSimStore.Life(warm), lc = NpcSimStore.Life(cold);
                lh.LastBondDay = day - 1;
                lw.LastBondDay = day - 1;
                lc.LastBondDay = day - 1;
                lw.Food = Mathf.Max(lw.Food, 3);
                lc.Food = Mathf.Max(lc.Food, 3);
                NpcProfileStore.SetRelation(warm, "friend", hungry.Name);
                NpcProfileStore.SetRelation(cold, "friend", hungry.Name);
                NpcTiesRich.Set(warm, hungry, 50, 55, 45, 0, 10, 5, "feed pick warm");
                NpcTiesRich.Set(hungry, warm, 50, 55, 45, 0, 10, 5, "feed pick warm back");
                NpcTiesRich.Set(cold, hungry, 5, 10, 5, 20, 0, 0, "feed pick cold");
                NpcTiesRich.Set(hungry, cold, 5, 10, 5, 20, 0, 0, "feed pick cold back");
                int warmLean = NpcTiesRich.BallotLean(warm, hungry) + NpcTiesRich.BallotLean(hungry, warm);
                int coldLean = NpcTiesRich.BallotLean(cold, hungry) + NpcTiesRich.BallotLean(hungry, cold);
                NpcProfile pick = NpcFeedPick.Helper(hungry, new List<NpcProfile> { hungry, warm, cold }, day);
                bool ok = warmLean > coldLean && pick == warm;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + hungry.Name + "<-" + warm.Name +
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
                File.WriteAllText(Path.Combine(dir, "feed_pick_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-bully-odds — warm lean blocks shakedown.
            return okTowns + NpcBullyOddsHeal.HealBullyOdds(hereR, hereT);
        }
    }
}
