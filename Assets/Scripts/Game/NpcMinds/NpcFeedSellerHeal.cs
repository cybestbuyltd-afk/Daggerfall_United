// NPC Minds - F-feed-seller: parent-bought child meals pay MarketSeller, not the town purse alone.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    /// <summary>F-feed-seller: FeedChild routes coin to a trusted merchant.</summary>
    public static class NpcFeedSellerHeal
    {
        /// <summary>Warm merchant gold rises on FeedChild; purse does not take the meal alone.</summary>
        public static int HealFeedSeller(string hereR, string hereT)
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
                NpcProfile child = null, parent = null, cold = null, warm = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Protected)
                        continue;
                    if (child == null) { child = x; continue; }
                    if (parent == null) { parent = x; continue; }
                    if (cold == null) { cold = x; continue; }
                    warm = x;
                    break;
                }
                if (child == null || parent == null || cold == null || warm == null)
                    continue;
                n++;
                child.Occupation = "child";
                child.Status = "home";
                parent.Occupation = "labourer";
                parent.Status = "home";
                cold.Occupation = "merchant";
                warm.Occupation = "merchant";
                cold.HasShop = true;
                warm.HasShop = true;
                cold.WorkKey = 1;
                warm.WorkKey = 1;
                if (child.Relations == null)
                    child.Relations = new List<string>();
                child.Relations.RemoveAll(r => r != null && r.StartsWith("family:"));
                child.Relations.Add("family: " + parent.Name);
                LifeState pl = NpcSimStore.Life(parent);
                LifeState cl = NpcSimStore.Life(child);
                pl.Food = 0;
                parent.Gold = Mathf.Max(parent.Gold, 40);
                cl.Hunger = 80;
                ots.FoodStock = Mathf.Max(ots.FoodStock, 8);
                ots.FoodPrice = Mathf.Max(2, ots.FoodPrice);
                // Reason: F-feed-seller — cold first; MarketSeller Among must pay warm.
                NpcTiesRich.Set(parent, cold, 5, 10, 5, 30, 0, 0, "feed cold");
                NpcTiesRich.Set(parent, warm, 55, 70, 60, 0, 5, 0, "feed warm");
                int warmBefore = warm.Gold;
                int purseBefore = ots.Purse;
                int price = ots.FoodPrice;
                bool ate = NpcHousehold.FeedChild(child, cl, ots, false);
                int hi = NpcTiesRich.BallotLean(parent, warm);
                int lo = NpcTiesRich.BallotLean(parent, cold);
                bool paidWarm = warm.Gold >= warmBefore + price;
                bool purseAlone = ots.Purse >= purseBefore + price && warm.Gold == warmBefore;
                bool ok = ate && paidWarm && !purseAlone && hi > lo;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + parent.Name + "->" + warm.Name +
                                 " +g=" + (warm.Gold - warmBefore) + " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " ate=" + ate + " warm+" + (warm.Gold - warmBefore) +
                             " purse+" + (ots.Purse - purseBefore) + " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "feed_seller_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            return okTowns + NpcParentPickHeal.HealParentPick(hereR, hereT);
        }
    }
}
