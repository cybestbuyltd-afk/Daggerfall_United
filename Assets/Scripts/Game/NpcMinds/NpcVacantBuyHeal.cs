// NPC Minds - F-vacant-buyer: vacant sale prefers warm buyer vs prior owner, not richest alone.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcVacantBuyHeal
    {
        /// <summary>AmongBuyers picks warm lean to prior; cold richer listed first.</summary>
        public static int HealVacantBuy(string hereR, string hereT)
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
                NpcProfile prior = null, cold = null, warm = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Protected || x.Occupation == "child")
                        continue;
                    if (prior == null) { prior = x; continue; }
                    if (cold == null) { cold = x; continue; }
                    warm = x;
                    break;
                }
                if (prior == null || cold == null || warm == null)
                    continue;
                n++;
                cold.Status = "home";
                warm.Status = "home";
                cold.HasShop = false;
                warm.HasShop = false;
                cold.HomeKey = 0;
                warm.HomeKey = 0;
                NpcSimStore.Life(cold).Home = "homeless";
                NpcSimStore.Life(warm).Home = "homeless";
                cold.Gold = 120;
                warm.Gold = 50;
                NpcTiesRich.Set(prior, cold, 5, 10, 5, 30, 0, 0, "vacbuy cold");
                NpcTiesRich.Set(cold, prior, 5, 10, 5, 30, 0, 0, "vacbuy cold back");
                NpcTiesRich.Set(prior, warm, 55, 70, 60, 0, 5, 0, "vacbuy warm");
                NpcTiesRich.Set(warm, prior, 55, 70, 60, 0, 5, 0, "vacbuy warm back");
                var pr = new Project
                {
                    Kind = "shop", Name = "Vacant stall", Status = "seized",
                    OwnerKey = prior.Key, OwnerName = prior.Name, Progress = 100
                };
                var pool = new List<NpcProfile> { cold, warm, prior };
                NpcProfile got = NpcVacant.AmongBuyers(pr, pool);
                int hi = NpcTiesRich.BallotLean(prior, warm);
                int lo = NpcTiesRich.BallotLean(prior, cold);
                bool ok = got == warm && hi > lo && cold.Gold > warm.Gold;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + prior.Name + "->" + warm.Name +
                                 " hi=" + hi + " lo=" + lo + " cg=" + cold.Gold + " wg=" + warm.Gold;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " got=" + (got != null ? got.Name : "?") +
                             " hi=" + hi + " lo=" + lo + " cg=" + cold.Gold + " wg=" + warm.Gold;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "vacant_buy_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            return okTowns + NpcTakeLandHeal.HealTakeLand(hereR, hereT);
        }
    }
}
