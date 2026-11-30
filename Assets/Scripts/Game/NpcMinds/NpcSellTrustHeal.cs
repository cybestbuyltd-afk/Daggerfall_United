// NPC Minds - F-sell-trust: WillBuy tipped by buyer→seller trust.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcSellTrustHeal
    {
        /// <summary>High trust→WillBuy; low trust→refuse.</summary>
        public static int HealSellTrust(string hereR, string hereT)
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
                NpcProfile buyer = null, seller = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child")
                        continue;
                    if (buyer == null) { buyer = x; continue; }
                    seller = x;
                    break;
                }
                if (buyer == null || seller == null)
                    continue;
                n++;
                // Reason: score = trust + respect/2; trust 70 → ≥35; trust 15 respect 30 → ~30.
                NpcTiesRich.Set(buyer, seller, 10, 70, 60, 0, 10, 5, "sell trust heal high");
                bool highOk = NpcTiesRich.WillBuy(buyer, seller);
                NpcTiesRich.Set(buyer, seller, 0, 15, 30, 20, 0, 0, "sell trust heal low");
                bool lowRefuse = !NpcTiesRich.WillBuy(buyer, seller);
                if (highOk && lowRefuse)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + buyer.Name + "->" + seller.Name + " highOk lowRefuse";
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " high=" + highOk + " lowRefuse=" + lowRefuse;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "sell_trust_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-council-respect — ballot Form tips by respect for candidate.
            return okTowns + NpcCouncilRespectHeal.HealCouncilRespect(hereR, hereT);
        }
    }
}
