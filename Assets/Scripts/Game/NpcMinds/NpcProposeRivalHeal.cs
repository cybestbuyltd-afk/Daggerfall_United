// NPC Minds - F-propose-rival: RivalName picks cold second rival, not warm first.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcProposeRivalHeal
    {
        /// <summary>RivalName returns cold second rival; RelationTo still names warm first.</summary>
        public static int HealProposeRival(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            var rng = new System.Random(48);
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 3)
                    continue;
                NpcProfile p = null, warm = null, cold = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Protected || x.Occupation == "child")
                        continue;
                    if (p == null) { p = x; continue; }
                    if (warm == null) { warm = x; continue; }
                    cold = x;
                    break;
                }
                if (p == null || warm == null || cold == null)
                    continue;
                n++;
                if (p.Relations != null) p.Relations.Clear();
                // Reason: F-propose-rival — warm first so RelationTo returns warm; RivalName must take cold.
                NpcProfileStore.SetRelation(p, "rival", warm.Name);
                NpcProfileStore.SetRelation(p, "rival", cold.Name);
                NpcTiesRich.Set(p, warm, 40, 30, 20, 10, 0, 0, "propose rival warm");
                NpcTiesRich.Set(p, cold, 5, 5, 5, 40, 0, 0, "propose rival cold");
                string got = NpcProposals.RivalName(p, rng);
                string only = SocietySim.RelationTo(p, "rival");
                int lo = NpcTiesRich.BallotLean(p, cold);
                int hi = NpcTiesRich.BallotLean(p, warm);
                bool ok = got == cold.Name && only == warm.Name && lo < hi;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + "->" + cold.Name + " lo=" + lo + " hi=" + hi;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " got=" + (got ?? "?") + " only=" + only +
                             " lo=" + lo + " hi=" + hi;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "propose_rival_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-tree-friends — inspection lists every friend row.
            return okTowns + NpcTreeFriendsHeal.HealTreeFriends(hereR, hereT);
        }
    }
}
