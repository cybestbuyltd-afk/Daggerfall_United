// NPC Minds - F-career-hire: idle Career hire prefers warm shop by HireScore.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcCareerHireHeal
    {
        /// <summary>Among prefers warm shop; cold listed first so foreach Find would take cold.</summary>
        public static int HealCareerHire(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            var rng = new System.Random(57);
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 3)
                    continue;
                NpcProfile worker = null, cold = null, warm = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Protected || x.Occupation == "child")
                        continue;
                    if (worker == null) { worker = x; continue; }
                    if (cold == null) { cold = x; continue; }
                    warm = x;
                    break;
                }
                if (worker == null || cold == null || warm == null)
                    continue;
                n++;
                worker.Occupation = "labourer";
                worker.HasShop = false;
                worker.EmployerKey = "";
                cold.Occupation = "merchant";
                warm.Occupation = "merchant";
                cold.HasShop = true;
                warm.HasShop = true;
                cold.ShopName = "Cold Career";
                warm.ShopName = "Warm Career";
                cold.ShopWorkers = new List<string>();
                warm.ShopWorkers = new List<string>();
                LifeState wl = NpcSimStore.Life(worker);
                wl.IdleDays = 4;
                worker.Gold = 10;
                NpcTiesRich.Set(cold, worker, 5, 10, 5, 30, 0, 0, "career cold");
                NpcTiesRich.Set(warm, worker, 55, 70, 60, 0, 5, 0, "career warm");
                NpcProfile got = NpcShopHirePick.Among(worker, new List<NpcProfile> { cold, warm, worker },
                                                       worker.Occupation, rng);
                int hi = NpcBusiness.HireScore(warm, worker);
                int lo = NpcBusiness.HireScore(cold, worker);
                bool ok = got == warm && hi > lo;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + worker.Name + "->" + warm.Name + " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " got=" + (got != null ? got.Name : "?") +
                             " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "career_hire_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            return okTowns + NpcStallSellerHeal.HealStallSeller(hereR, hereT);
        }
    }
}
