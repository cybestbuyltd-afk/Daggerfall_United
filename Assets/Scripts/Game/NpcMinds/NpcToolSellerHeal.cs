// NPC Minds - F-tool-seller: tool mend pays warm smith, not BoundarySpend alone.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcToolSellerHeal
    {
        /// <summary>MendToolsNow pays warm smith; cold listed first so job-alone would not pick warm.</summary>
        public static int HealToolSeller(string hereR, string hereT)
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
                NpcProfile owner = null, cold = null, warm = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Protected || x.Occupation == "child")
                        continue;
                    if (owner == null) { owner = x; continue; }
                    if (cold == null) { cold = x; continue; }
                    warm = x;
                    break;
                }
                if (owner == null || cold == null || warm == null)
                    continue;
                n++;
                owner.Occupation = "farmer";
                cold.Occupation = "smith";
                warm.Occupation = "smith";
                LifeState l = NpcSimStore.Life(owner);
                l.Tool = 40;
                owner.Gold = Mathf.Max(owner.Gold, 30);
                NpcTiesRich.Set(owner, cold, 5, 10, 5, 30, 0, 0, "tool cold");
                NpcTiesRich.Set(owner, warm, 55, 70, 60, 0, 5, 0, "tool warm");
                int warmBefore = warm.Gold;
                int paid = NpcBudget.MendToolsNow(owner, l);
                int hi = NpcTiesRich.BallotLean(owner, warm);
                int lo = NpcTiesRich.BallotLean(owner, cold);
                bool paidWarm = warm.Gold > warmBefore && paid > 0;
                bool ok = paidWarm && hi > lo && NpcTiesRich.WillBuy(owner, warm);
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + owner.Name + "->" + warm.Name +
                                 " paid=" + paid + " +g=" + (warm.Gold - warmBefore) +
                                 " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " paid=" + paid + " warm+" + (warm.Gold - warmBefore) +
                             " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "tool_seller_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            return okTowns + NpcNewcomerHireHeal.HealNewcomerHire(hereR, hereT);
        }
    }
}
