// NPC Minds - F-healer-pick: warmer healer is chosen over colder.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcHealerPickHeal
    {
        /// <summary>Among prefers warm healer lean over cold healer lean.</summary>
        public static int HealHealerPick(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            var rng = new System.Random(37);
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 3)
                    continue;
                NpcProfile patient = null, warm = null, cold = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child" || x.Protected)
                        continue;
                    if (patient == null) { patient = x; continue; }
                    if (warm == null) { warm = x; continue; }
                    cold = x;
                    break;
                }
                if (patient == null || warm == null || cold == null)
                    continue;
                n++;
                warm.Occupation = "herbalist";
                cold.Occupation = "priest";
                // Reason: F-healer-pick — cold listed first so Find would pick cold; Among must take warm.
                NpcTiesRich.Set(patient, cold, 5, 10, 5, 20, 0, 0, "healer pick cold");
                NpcTiesRich.Set(cold, patient, 5, 10, 5, 20, 0, 0, "healer pick cold back");
                NpcTiesRich.Set(patient, warm, 55, 60, 50, 0, 10, 5, "healer pick warm");
                NpcTiesRich.Set(warm, patient, 55, 60, 50, 0, 10, 5, "healer pick warm back");
                NpcProfile got = NpcHealerPick.Among(patient, new List<NpcProfile> { patient, cold, warm }, rng);
                int hi = NpcTiesRich.BallotLean(patient, warm) + NpcTiesRich.BallotLean(warm, patient);
                int lo = NpcTiesRich.BallotLean(patient, cold) + NpcTiesRich.BallotLean(cold, patient);
                bool ok = got == warm && hi > lo;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + patient.Name + "->" + warm.Name + " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " got=" + (got != null ? got.Name : "?") + " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "healer_pick_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-carer-pick — warmest kin tends first.
            return okTowns + NpcCarerPickHeal.HealCarerPick(hereR, hereT);
        }
    }
}
