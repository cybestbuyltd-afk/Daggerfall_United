// NPC Minds - F-contract-purchase: evidence Reli/Ambition ranks seller and buyer ahead of list-first.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcContractPurchaseHeal
    {
        public static int HealPurchase(string hereR, string hereT)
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
                Stock(cold, 40, 20, 20, 20);
                Stock(warm, 70, 80, 40, 15);
                if (keen.Goods != null)
                    keen.Goods.Clear();
                keen.Gold = 30;
                LifeState lk = NpcSimStore.Life(keen);
                lk.Reliable = 70;
                lk.Ambition = 80;
                var pool = new List<NpcProfile> { cold, warm, keen };
                NpcProfile seller = NpcContractPurchasePick.AmongSellers(pool);
                NpcProfile buyer = NpcContractPurchasePick.AmongBuyers(pool, seller);
                int hi = NpcContractPurchasePick.Score(warm);
                int lo = NpcContractPurchasePick.Score(cold);
                bool ok = seller == warm && buyer == keen && hi > lo;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + warm.Name + " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " seller=" + (seller != null ? seller.Name : "?") +
                             " buyer=" + (buyer != null ? buyer.Name : "?") + " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "contract_purchase_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-contract-rent — chain after the purchase check so the chord reaches the landlord rank.
            return okTowns + NpcContractRentHeal.HealRent(hereR, hereT);
        }

        static void Stock(NpcProfile p, int reli, int ambition, int skill, int gold)
        {
            p.Status = "home";
            p.Gold = gold;
            p.Skill = skill;
            if (p.Goods == null)
                p.Goods = new List<string>();
            p.Goods.Clear();
            NpcInventory.Add(p, "plant", 3);
            LifeState l = NpcSimStore.Life(p);
            l.Reliable = reli;
            l.Ambition = ambition;
        }
    }
}
