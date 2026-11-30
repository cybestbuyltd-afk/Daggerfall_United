// NPC Minds - F-tale-trust: WillShareTale tipped by teller→listener trust.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcTaleTrustHeal
    {
        /// <summary>High trust→WillShareTale; low trust→refuse.</summary>
        public static int HealTaleTrust(string hereR, string hereT)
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
                NpcProfile teller = null, listener = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child")
                        continue;
                    if (teller == null) { teller = x; continue; }
                    listener = x;
                    break;
                }
                if (teller == null || listener == null)
                    continue;
                n++;
                // Reason: score = trust + aff/2; trust 70 aff 20 → 80; trust 20 aff 0 → 20.
                NpcTiesRich.Set(teller, listener, 20, 70, 50, 0, 10, 5, "tale trust heal high");
                bool highOk = NpcTiesRich.WillShareTale(teller, listener);
                NpcTiesRich.Set(teller, listener, 0, 20, 40, 15, 0, 0, "tale trust heal low");
                bool lowRefuse = !NpcTiesRich.WillShareTale(teller, listener);
                if (highOk && lowRefuse)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + teller.Name + "->" + listener.Name + " highOk lowRefuse";
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " high=" + highOk + " lowRefuse=" + lowRefuse;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "tale_trust_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-sell-trust — peer sales need WillBuy from buyer trust.
            return okTowns + NpcSellTrustHeal.HealSellTrust(hereR, hereT);
        }
    }
}
