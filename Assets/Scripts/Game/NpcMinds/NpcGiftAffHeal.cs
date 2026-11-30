// NPC Minds - F-gift-aff: WillGift tipped by affinity/trust toward the receiver.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcGiftAffHeal
    {
        /// <summary>High aff→WillGift; low aff→refuse.</summary>
        public static int HealGiftAff(string hereR, string hereT)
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
                NpcProfile a = null, b = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child")
                        continue;
                    if (a == null) { a = x; continue; }
                    b = x;
                    break;
                }
                if (a == null || b == null)
                    continue;
                n++;
                // Reason: score = aff + trust/2 + …; aff 40 trust 70 → ≥35; aff 0 trust 20 → ~10.
                NpcTiesRich.Set(a, b, 40, 70, 50, 0, 20, 10, "gift aff heal high");
                bool highOk = NpcTiesRich.WillGift(a, b);
                NpcTiesRich.Set(a, b, 0, 20, 40, 10, 0, 0, "gift aff heal low");
                bool lowRefuse = !NpcTiesRich.WillGift(a, b);
                if (highOk && lowRefuse)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + a.Name + "->" + b.Name + " highOk lowRefuse";
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " high=" + highOk + " lowRefuse=" + lowRefuse;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "gift_aff_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-tale-trust — know-how/lesson pass needs WillShareTale.
            return okTowns + NpcTaleTrustHeal.HealTaleTrust(hereR, hereT);
        }
    }
}
