// NPC Minds - F-contract-maker: evidence Reli/Ambition ranks courier ahead of list-first.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcContractMakerHeal
    {
        public static int HealContractMaker(string hereR, string hereT)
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
                NpcProfile shop = null, cold = null, warm = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child")
                        continue;
                    if (shop == null) { shop = x; continue; }
                    if (cold == null) { cold = x; continue; }
                    warm = x;
                    break;
                }
                if (shop == null || cold == null || warm == null)
                    continue;
                n++;
                shop.HasShop = true;
                shop.ShopAccount = 40;
                shop.Occupation = "merchant";
                cold.Status = "home";
                warm.Status = "home";
                cold.EmployerKey = "";
                warm.EmployerKey = "";
                if (cold.Goods == null) cold.Goods = new List<string>();
                if (warm.Goods == null) warm.Goods = new List<string>();
                cold.Goods.Clear();
                warm.Goods.Clear();
                // Reason: plant is a known inventory kind; Pin/Count round-trip stays "plant".
                NpcInventory.Add(cold, "plant", 3);
                NpcInventory.Add(warm, "plant", 3);
                LifeState lc = NpcSimStore.Life(cold);
                LifeState lw = NpcSimStore.Life(warm);
                lc.Reliable = 40;
                lw.Reliable = 70;
                lc.Ambition = 20;
                lw.Ambition = 80;
                cold.Skill = 20;
                warm.Skill = 40;
                var pool = new List<NpcProfile> { shop, cold, warm };
                string kind;
                NpcProfile pick = NpcContractMakerPick.Among(pool, shop, "plant", out kind);
                int hi = NpcContractMakerPick.Score(warm);
                int lo = NpcContractMakerPick.Score(cold);
                bool ok = pick == warm && hi > lo && kind == "plant";
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + warm.Name + " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " pick=" + (pick != null ? pick.Name : "?") +
                             " kind=" + kind + " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "contract_maker_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-contract-purchase — chain after the courier check so the chord reaches the buyer rank.
            return okTowns + NpcContractPurchaseHeal.HealPurchase(hereR, hereT);
        }
    }
}
