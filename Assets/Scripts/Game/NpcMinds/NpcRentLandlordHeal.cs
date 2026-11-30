// NPC Minds - F-rent-landlord: warm richer roommate wins room rent over cold listed first.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcRentLandlordHeal
    {
        /// <summary>Among/PayRoomRentNow prefer warm landlord; cold richer listed first.</summary>
        public static int HealRentLandlord(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            var rng = new System.Random(53);
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 3)
                    continue;
                NpcProfile tenant = null, cold = null, warm = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Protected || x.Occupation == "child")
                        continue;
                    if (tenant == null) { tenant = x; continue; }
                    if (cold == null) { cold = x; continue; }
                    warm = x;
                    break;
                }
                if (tenant == null || cold == null || warm == null)
                    continue;
                n++;
                int home = 9000 + (n % 500);
                tenant.HomeKey = home;
                cold.HomeKey = home;
                warm.HomeKey = home;
                tenant.Occupation = "labourer";
                cold.Occupation = "merchant";
                warm.Occupation = "merchant";
                LifeState l = NpcSimStore.Life(tenant);
                l.Home = "";
                tenant.Gold = 30;
                cold.Gold = 80;
                warm.Gold = 90;
                NpcTiesRich.Set(tenant, cold, 5, 10, 5, 30, 0, 0, "rent cold");
                NpcTiesRich.Set(cold, tenant, 5, 10, 5, 30, 0, 0, "rent cold back");
                NpcTiesRich.Set(tenant, warm, 55, 70, 60, 0, 5, 0, "rent warm");
                NpcTiesRich.Set(warm, tenant, 55, 70, 60, 0, 5, 0, "rent warm back");
                var pool = new List<NpcProfile> { cold, warm, tenant };
                NpcProfile got = NpcLandlordPick.Among(tenant, pool, rng);
                int warmBefore = warm.Gold;
                int paid = NpcBudget.PayRoomRentNow(tenant, l, pool, ots);
                int hi = NpcTiesRich.BallotLean(tenant, warm);
                int lo = NpcTiesRich.BallotLean(tenant, cold);
                bool ok = got == warm && paid > 0 && warm.Gold > warmBefore && hi > lo;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + tenant.Name + "->" + warm.Name +
                                 " paid=" + paid + " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " got=" + (got != null ? got.Name : "?") +
                             " paid=" + paid + " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "rent_landlord_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            return okTowns + NpcToolSellerHeal.HealToolSeller(hereR, hereT);
        }
    }
}
