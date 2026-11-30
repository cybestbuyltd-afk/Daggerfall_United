// NPC Minds - F-contract-escort: evidence Reli/Ambition ranks guard and traveler ahead of list-first.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcContractEscortHeal
    {
        public static int HealEscort(string hereR, string hereT)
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
                if (folk == null || folk.Count < 4)
                    continue;
                NpcProfile cold = null, dull = null, warm = null, keen = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child")
                        continue;
                    if (cold == null) { cold = x; continue; }
                    if (dull == null) { dull = x; continue; }
                    if (warm == null) { warm = x; continue; }
                    keen = x;
                    break;
                }
                if (cold == null || dull == null || warm == null || keen == null)
                    continue;
                n++;
                Post(cold, "guard", 40, 20, 10);
                Post(warm, "guard", 70, 80, 10);
                Post(dull, "merchant", 35, 10, 20);
                Post(keen, "merchant", 60, 90, 30);
                var pool = new List<NpcProfile> { cold, dull, warm, keen };
                NpcProfile guard = NpcContractEscortPick.AmongGuards(pool);
                NpcProfile traveler = NpcContractEscortPick.AmongTravelers(pool, guard);
                int hi = NpcContractEscortPick.Score(warm);
                int lo = NpcContractEscortPick.Score(cold);
                bool ok = guard == warm && traveler == keen && hi > lo;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + warm.Name + " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " guard=" + (guard != null ? guard.Name : "?") +
                             " traveler=" + (traveler != null ? traveler.Name : "?") + " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "contract_escort_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-lease-host — chain after the escort check so the chord reaches the spare-roof rank.
            return okTowns + NpcLeaseHostHeal.HealLeaseHost(hereR, hereT);
        }

        static void Post(NpcProfile p, string job, int reli, int ambition, int gold)
        {
            p.Status = "home";
            p.Occupation = job;
            p.Gold = gold;
            p.EmployerKey = "";
            LifeState l = NpcSimStore.Life(p);
            l.Reliable = reli;
            l.Ambition = ambition;
        }
    }
}
