// NPC Minds - F-contract-rent: evidence Reli/Ambition ranks landlord and tenant ahead of list-first.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcContractRentHeal
    {
        public static int HealRent(string hereR, string hereT)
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
                if (folk == null || folk.Count < 3)
                    continue;
                NpcProfile cold = null, warm = null, keen = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child")
                        continue;
                    if (cold == null) { cold = x; continue; }
                    if (warm == null) { warm = x; continue; }
                    keen = x;
                    break;
                }
                if (cold == null || warm == null || keen == null)
                    continue;
                n++;
                Roof(cold, 40, 20, 12, "");
                Roof(warm, 70, 80, 12, "");
                Roof(keen, 55, 90, 20, "inn");
                keen.HomeKey = 0;
                var pool = new List<NpcProfile> { cold, warm, keen };
                NpcProfile landlord = NpcContractRentPick.AmongLandlords(pool);
                NpcProfile tenant = NpcContractRentPick.AmongTenants(pool, landlord);
                int hi = NpcContractRentPick.Score(warm);
                int lo = NpcContractRentPick.Score(cold);
                bool ok = landlord == warm && tenant == keen && hi > lo;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + warm.Name + " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " landlord=" + (landlord != null ? landlord.Name : "?") +
                             " tenant=" + (tenant != null ? tenant.Name : "?") + " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "contract_rent_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-contract-escort — chain after the rent check so the chord reaches the guard rank.
            return okTowns + NpcContractEscortHeal.HealEscort(hereR, hereT);
        }

        static void Roof(NpcProfile p, int reli, int ambition, int gold, string home)
        {
            p.Status = "home";
            p.Gold = gold;
            p.HomeKey = 5;
            LifeState l = NpcSimStore.Life(p);
            l.Reliable = reli;
            l.Ambition = ambition;
            l.Home = home;
        }
    }
}
