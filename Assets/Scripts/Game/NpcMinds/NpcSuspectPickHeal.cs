// NPC Minds - F-suspect-pick: cold lean from victim looks guiltier.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcSuspectPickHeal
    {
        /// <summary>Decoy prefers cold lean from victim over warm lean.</summary>
        public static int HealSuspectPick(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            var rng = new System.Random(29);
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 3)
                    continue;
                NpcProfile victim = null, cold = null, warm = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child")
                        continue;
                    if (victim == null) { victim = x; continue; }
                    if (cold == null) { cold = x; continue; }
                    warm = x;
                    break;
                }
                if (victim == null || cold == null || warm == null)
                    continue;
                n++;
                NpcTiesRich.Set(victim, cold, 0, 5, 0, 40, 0, 0, "suspect pick cold");
                NpcTiesRich.Set(victim, warm, 60, 70, 60, 0, 15, 10, "suspect pick warm");
                NpcProfile got = NpcSuspectPick.Decoy(victim, new List<NpcProfile> { warm, cold }, rng);
                int lo = NpcTiesRich.BallotLean(victim, cold);
                int hi = NpcTiesRich.BallotLean(victim, warm);
                bool ok = got == cold && lo < hi;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + victim.Name + "->" + cold.Name + " lo=" + lo + " hi=" + hi;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " got=" + (got != null ? got.Name : "?") + " lo=" + lo + " hi=" + hi;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "suspect_pick_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-foe-pick — coldest labeled foe for fights/murder.
            return okTowns + NpcFoePickHeal.HealFoePick(hereR, hereT);
        }
    }
}
