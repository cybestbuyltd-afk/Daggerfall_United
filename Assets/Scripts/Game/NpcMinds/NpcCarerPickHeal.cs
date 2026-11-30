// NPC Minds - F-carer-pick: warmer kin cares before colder kin.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcCarerPickHeal
    {
        /// <summary>Among prefers warm kin lean over cold kin lean.</summary>
        public static int HealCarerPick(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            var rng = new System.Random(39);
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
                // Reason: F-carer-pick — family rows make IsKin; cold listed first so Find would pick cold.
                if (patient.Relations != null) patient.Relations.Clear();
                if (cold.Relations != null) cold.Relations.Clear();
                if (warm.Relations != null) warm.Relations.Clear();
                NpcProfileStore.SetRelation(patient, "family", cold.Name);
                NpcProfileStore.SetRelation(patient, "family", warm.Name);
                NpcProfileStore.SetRelation(cold, "family", patient.Name);
                NpcProfileStore.SetRelation(warm, "family", patient.Name);
                NpcTiesRich.Set(patient, cold, 5, 10, 5, 20, 10, 0, "carer pick cold");
                NpcTiesRich.Set(cold, patient, 5, 10, 5, 20, 10, 0, "carer pick cold back");
                NpcTiesRich.Set(patient, warm, 55, 60, 50, 0, 40, 5, "carer pick warm");
                NpcTiesRich.Set(warm, patient, 55, 60, 50, 0, 40, 5, "carer pick warm back");
                NpcProfile got = NpcCarerPick.Among(patient, new List<NpcProfile> { patient, cold, warm }, rng);
                int hi = NpcTiesRich.BallotLean(patient, warm) + NpcTiesRich.BallotLean(warm, patient);
                int lo = NpcTiesRich.BallotLean(patient, cold) + NpcTiesRich.BallotLean(cold, patient);
                bool ok = got == warm && hi > lo && NpcFamily.IsKin(patient, warm) && NpcFamily.IsKin(patient, cold);
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + patient.Name + "->" + warm.Name + " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " got=" + (got != null ? got.Name : "?") +
                             " kinW=" + NpcFamily.IsKin(patient, warm) + " kinC=" + NpcFamily.IsKin(patient, cold);
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "carer_pick_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-pay-kin — warmest kin covers the bill.
            return okTowns + NpcPayKinHeal.HealPayKin(hereR, hereT);
        }
    }
}
