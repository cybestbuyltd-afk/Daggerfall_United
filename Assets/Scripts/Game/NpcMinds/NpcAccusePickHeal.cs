// NPC Minds - F-accuse-pick: cold lean starts witch claims.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcAccusePickHeal
    {
        /// <summary>Accuser prefers cold-lean folk over warm-lean folk.</summary>
        public static int HealAccusePick(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            var rng = new System.Random(7);
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 2)
                    continue;
                NpcProfile cold = null, warm = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child")
                        continue;
                    if (cold == null) { cold = x; continue; }
                    warm = x;
                    break;
                }
                if (cold == null || warm == null)
                    continue;
                n++;
                // Reason: F-accuse-pick — pair-only: cold→warm spite vs warm→cold friendship.
                NpcTiesRich.Set(cold, warm, 0, 5, 0, 40, 0, 0, "accuse pick cold");
                NpcTiesRich.Set(warm, cold, 60, 70, 60, 0, 15, 10, "accuse pick warm");
                NpcProfile got = NpcAccusePick.Accuser(new List<NpcProfile> { cold, warm }, rng);
                int lo = NpcTiesRich.BallotLean(cold, warm);
                int hi = NpcTiesRich.BallotLean(warm, cold);
                bool ok = got == cold && lo < hi;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + cold.Name + "->" + warm.Name + " lo=" + lo + " hi=" + hi;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " got=" + (got != null ? got.Name : "?") + " lo=" + lo + " hi=" + hi;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "accuse_pick_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-guard-pick — warmer friend defends first.
            return okTowns + NpcGuardPickHeal.HealGuardPick(hereR, hereT);
        }
    }
}
