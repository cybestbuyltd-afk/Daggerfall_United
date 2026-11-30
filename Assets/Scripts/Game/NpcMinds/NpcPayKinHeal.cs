// NPC Minds - F-pay-kin: warmer kin pays before colder kin.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcPayKinHeal
    {
        /// <summary>Among prefers warm kin with gold over cold kin with gold.</summary>
        public static int HealPayKin(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            var rng = new System.Random(41);
            const int cost = 20;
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
                if (patient.Relations != null) patient.Relations.Clear();
                if (cold.Relations != null) cold.Relations.Clear();
                if (warm.Relations != null) warm.Relations.Clear();
                NpcProfileStore.SetRelation(patient, "family", cold.Name);
                NpcProfileStore.SetRelation(patient, "family", warm.Name);
                NpcProfileStore.SetRelation(cold, "family", patient.Name);
                NpcProfileStore.SetRelation(warm, "family", patient.Name);
                cold.Gold = cost + 5;
                warm.Gold = cost + 5;
                patient.Gold = 0;
                NpcTiesRich.Set(patient, cold, 5, 10, 5, 20, 10, 0, "pay kin cold");
                NpcTiesRich.Set(cold, patient, 5, 10, 5, 20, 10, 0, "pay kin cold back");
                NpcTiesRich.Set(patient, warm, 55, 60, 50, 0, 40, 5, "pay kin warm");
                NpcTiesRich.Set(warm, patient, 55, 60, 50, 0, 40, 5, "pay kin warm back");
                NpcProfile got = NpcPayKin.Among(patient, new List<NpcProfile> { patient, cold, warm }, cost, rng);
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
                File.WriteAllText(Path.Combine(dir, "pay_kin_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-vote-close — council bias sees all friend rows.
            return okTowns + NpcVoteCloseHeal.HealVoteClose(hereR, hereT);
        }
    }
}
