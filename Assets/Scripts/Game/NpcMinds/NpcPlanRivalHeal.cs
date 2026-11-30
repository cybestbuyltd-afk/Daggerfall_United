// NPC Minds - F-plan-rival: cold second rival is Behind, not warm first.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcPlanRivalHeal
    {
        /// <summary>Among prefers cold second rival; RelationTo still names the warm first.</summary>
        public static int HealPlanRival(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            var rng = new System.Random(47);
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 3)
                    continue;
                NpcProfile owner = null, warm = null, cold = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Protected || x.Occupation == "child")
                        continue;
                    if (owner == null) { owner = x; continue; }
                    if (warm == null) { warm = x; continue; }
                    cold = x;
                    break;
                }
                if (owner == null || warm == null || cold == null)
                    continue;
                n++;
                if (owner.Relations != null) owner.Relations.Clear();
                // Reason: F-plan-rival — warm listed first so RelationTo returns warm; Among must take cold.
                NpcProfileStore.SetRelation(owner, "rival", warm.Name);
                NpcProfileStore.SetRelation(owner, "rival", cold.Name);
                NpcTiesRich.Set(owner, warm, 40, 30, 20, 10, 0, 0, "plan rival warm");
                NpcTiesRich.Set(owner, cold, 5, 5, 5, 40, 0, 0, "plan rival cold");
                NpcProfile got = NpcRivalPick.Among(owner, new List<NpcProfile> { owner, warm, cold }, rng);
                string only = SocietySim.RelationTo(owner, "rival");
                int lo = NpcTiesRich.BallotLean(owner, cold);
                int hi = NpcTiesRich.BallotLean(owner, warm);
                bool ok = got == cold && only == warm.Name && lo < hi;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + owner.Name + "->" + cold.Name + " lo=" + lo + " hi=" + hi;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " got=" + (got != null ? got.Name : "?") +
                             " only=" + only + " lo=" + lo + " hi=" + hi;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "plan_rival_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-propose-rival — proposal ideas name the coldest rival.
            return okTowns + NpcProposeRivalHeal.HealProposeRival(hereR, hereT);
        }
    }
}
