// NPC Minds - F-contract-shop: evidence Reli/Ambition ranks delivery shop ahead of list-first.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcContractShopHeal
    {
        public static int HealContractShop(string hereR, string hereT)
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
                if (folk == null || folk.Count < 2)
                    continue;
                NpcProfile cold = null, warm = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child")
                        continue;
                    if (cold == null) { cold = x; continue; }
                    warm = x;
                    break;
                }
                if (cold == null || warm == null)
                    continue;
                n++;
                cold.HasShop = true;
                warm.HasShop = true;
                cold.ShopAccount = 40;
                warm.ShopAccount = 40;
                cold.Status = "home";
                warm.Status = "home";
                LifeState lc = NpcSimStore.Life(cold);
                LifeState lw = NpcSimStore.Life(warm);
                lc.Reliable = 40;
                lw.Reliable = 70;
                lc.Ambition = 20;
                lw.Ambition = 80;
                cold.Skill = 20;
                warm.Skill = 40;
                var pool = new List<NpcProfile> { cold, warm };
                NpcProfile pick = NpcContractShopPick.Among(pool);
                int hi = NpcContractShopPick.Score(warm);
                int lo = NpcContractShopPick.Score(cold);
                bool ok = pick == warm && hi > lo;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + warm.Name + " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " pick=" + (pick != null ? pick.Name : "?") +
                             " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "contract_shop_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-contract-maker — chain after shop pick so both delivery sides get evidence.
            return okTowns + NpcContractMakerHeal.HealContractMaker(hereR, hereT);
        }
    }
}
