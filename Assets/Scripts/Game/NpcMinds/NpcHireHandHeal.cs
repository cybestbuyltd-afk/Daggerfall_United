// NPC Minds - F-hire-hand: shop hire prefers HireScore hand, not first free Find.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcHireHandHeal
    {
        /// <summary>AmongHands picks warm; cold listed first so Find would lose.</summary>
        public static int HealHireHand(string hereR, string hereT)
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
                    if (x == null || !SocietySim.CanAct(x) || x.Protected || x.Occupation == "child")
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
                shop.ShopName = shop.Name + "'s shop";
                cold.HasShop = false;
                warm.HasShop = false;
                cold.EmployerKey = "";
                warm.EmployerKey = "";
                // Reason: equalise IdleDays/Gold/job so HireScore differs only by TiesRich.
                cold.Gold = 50;
                warm.Gold = 50;
                cold.Occupation = "labourer";
                warm.Occupation = "labourer";
                NpcSimStore.Life(cold).IdleDays = 0;
                NpcSimStore.Life(warm).IdleDays = 0;
                NpcTiesRich.Set(cold, shop, 5, 10, 5, 30, 0, 0, "hire hand cold");
                NpcTiesRich.Set(shop, cold, 5, 10, 5, 30, 0, 0, "hire hand cold back");
                NpcTiesRich.Set(warm, shop, 55, 70, 60, 0, 5, 0, "hire hand warm");
                NpcTiesRich.Set(shop, warm, 55, 70, 60, 0, 5, 0, "hire hand warm back");
                var pool = new List<NpcProfile> { cold, warm, shop };
                NpcProfile got = NpcShopHirePick.AmongHands(shop, pool);
                int hi = NpcBusiness.HireScore(shop, warm);
                int lo = NpcBusiness.HireScore(shop, cold);
                bool ok = got == warm && hi > lo;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + warm.Name + " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " got=" + (got != null ? got.Name : "?") +
                             " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "hire_hand_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: keep SocietyDay heal chain — next living-society gap after hire-hand.
            return okTowns + NpcStaffHandHeal.HealStaffHand(hereR, hereT);
        }
    }
}
