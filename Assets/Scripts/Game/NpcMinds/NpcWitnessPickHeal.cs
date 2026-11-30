// NPC Minds - F-witness-pick: warmer lean witnesses first.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcWitnessPickHeal
    {
        /// <summary>Caring prefers warm lean over cold lean.</summary>
        public static int HealWitnessPick(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            var rng = new System.Random(17);
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 3)
                    continue;
                NpcProfile victim = null, warm = null, cold = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child")
                        continue;
                    if (victim == null) { victim = x; continue; }
                    if (warm == null) { warm = x; continue; }
                    cold = x;
                    break;
                }
                if (victim == null || warm == null || cold == null)
                    continue;
                n++;
                NpcTiesRich.Set(warm, victim, 55, 60, 50, 0, 10, 5, "witness pick warm");
                NpcTiesRich.Set(victim, warm, 55, 60, 50, 0, 10, 5, "witness pick warm back");
                NpcTiesRich.Set(cold, victim, 5, 10, 5, 20, 0, 0, "witness pick cold");
                NpcTiesRich.Set(victim, cold, 5, 10, 5, 20, 0, 0, "witness pick cold back");
                List<NpcProfile> got = NpcWitnessPick.Caring(victim, new List<NpcProfile> { cold, warm }, 1, rng);
                int hi = NpcTiesRich.BallotLean(warm, victim) + NpcTiesRich.BallotLean(victim, warm);
                int lo = NpcTiesRich.BallotLean(cold, victim) + NpcTiesRich.BallotLean(victim, cold);
                bool ok = got != null && got.Count == 1 && got[0] == warm && hi > lo;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + warm.Name + "->" + victim.Name + " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " got=" + (got != null && got.Count > 0 ? got[0].Name : "?") +
                             " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "witness_pick_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-liar-pick — warmer lean covers for the culprit.
            return okTowns + NpcLiarPickHeal.HealLiarPick(hereR, hereT);
        }
    }
}
