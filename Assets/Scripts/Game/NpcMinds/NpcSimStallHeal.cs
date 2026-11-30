// NPC Minds - F-sim-stall: SocietySim StepResident stall open pays warm carpenter.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcSimStallHeal
    {
        /// <summary>StepResident shop-open pays warm carpenter; cold listed first.</summary>
        public static int HealSimStall(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            int day = NpcWorldStore.Today();
            var rng = new System.Random(53);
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
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                owner.HasShop = false;
                owner.Occupation = "merchant";
                cold.Occupation = "carpenter";
                warm.Occupation = "carpenter";
                owner.Gold = Mathf.Max(owner.Gold, 420);
                if (owner.Goods == null)
                    owner.Goods = new List<string>();
                while (owner.Goods.Count < 3)
                    owner.Goods.Add("wares");
                NpcTiesRich.Set(owner, cold, 5, 10, 5, 30, 0, 0, "sim stall cold");
                NpcTiesRich.Set(owner, warm, 55, 70, 60, 0, 5, 0, "sim stall warm");
                int warmBefore = warm.Gold;
                var pool = new List<NpcProfile> { cold, warm, owner };
                SocietySim.StepResident(owner, ot, pool, day, rng, new EventBudget(6));
                int hi = NpcTiesRich.BallotLean(owner, warm);
                int lo = NpcTiesRich.BallotLean(owner, cold);
                bool paidWarm = owner.HasShop && warm.Gold > warmBefore;
                bool ok = paidWarm && hi > lo;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + owner.Name + "->" + warm.Name +
                                 " +g=" + (warm.Gold - warmBefore) +
                                 " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " shop=" + owner.HasShop +
                             " warm+" + (warm.Gold - warmBefore) +
                             " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "sim_stall_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            return okTowns + NpcToolBuyHeal.HealToolBuy(hereR, hereT);
        }
    }
}
