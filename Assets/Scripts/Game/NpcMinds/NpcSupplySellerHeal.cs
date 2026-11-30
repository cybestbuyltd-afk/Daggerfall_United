// NPC Minds - F-supply-seller: expedition trail meals pay warm merchant, not purse alone.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcSupplySellerHeal
    {
        /// <summary>BuySuppliesNow pays warm merchant; cold listed first.</summary>
        public static int HealSupplySeller(string hereR, string hereT)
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
                NpcProfile buyer = null, cold = null, warm = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Protected || x.Occupation == "child")
                        continue;
                    if (buyer == null) { buyer = x; continue; }
                    if (cold == null) { cold = x; continue; }
                    warm = x;
                    break;
                }
                if (buyer == null || cold == null || warm == null)
                    continue;
                n++;
                buyer.Occupation = "adventurer";
                cold.Occupation = "merchant";
                warm.Occupation = "merchant";
                // Reason: JobScore gives +1 for HasShop; clear both so lean decides.
                cold.HasShop = false;
                warm.HasShop = false;
                cold.WorkKey = 0;
                warm.WorkKey = 0;
                LifeState l = NpcSimStore.Life(buyer);
                l.Food = 0;
                buyer.Gold = Mathf.Max(buyer.Gold, 20);
                ots.FoodStock = Mathf.Max(ots.FoodStock, 5);
                NpcTiesRich.Set(buyer, cold, 5, 10, 5, 30, 0, 0, "supply cold");
                NpcTiesRich.Set(buyer, warm, 55, 70, 60, 0, 5, 0, "supply warm");
                int warmBefore = warm.Gold;
                var pool = new List<NpcProfile> { cold, warm, buyer };
                int packed = NpcExpedition.BuySuppliesNow(buyer, ots, l, pool);
                int hi = NpcTiesRich.BallotLean(buyer, warm);
                int lo = NpcTiesRich.BallotLean(buyer, cold);
                bool paidWarm = warm.Gold > warmBefore && packed > 0;
                bool ok = paidWarm && hi > lo && NpcTiesRich.WillBuy(buyer, warm);
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + buyer.Name + "->" + warm.Name +
                                 " packed=" + packed + " +g=" + (warm.Gold - warmBefore) +
                                 " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " packed=" + packed + " warm+" + (warm.Gold - warmBefore) +
                             " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "supply_seller_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            return okTowns + NpcVacantLetHeal.HealVacantLet(hereR, hereT);
        }
    }
}
