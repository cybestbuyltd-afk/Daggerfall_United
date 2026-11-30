// NPC Minds - F-rent-inn: weekly inn rent pays InnPick, not the town purse alone.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcRentInnHeal
    {
        /// <summary>PayInnRentNow pays warm innkeeper; purse does not take the week alone.</summary>
        public static int HealRentInn(string hereR, string hereT)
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
                NpcProfile guest = null, cold = null, warm = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Protected || x.Occupation == "child")
                        continue;
                    if (guest == null) { guest = x; continue; }
                    if (cold == null) { cold = x; continue; }
                    warm = x;
                    break;
                }
                if (guest == null || cold == null || warm == null)
                    continue;
                n++;
                guest.Occupation = "labourer";
                cold.Occupation = "innkeeper";
                warm.Occupation = "innkeeper";
                LifeState l = NpcSimStore.Life(guest);
                l.Home = "inn";
                guest.Gold = Mathf.Max(guest.Gold, 40);
                NpcTiesRich.Set(guest, cold, 5, 10, 5, 30, 0, 0, "rent cold");
                NpcTiesRich.Set(guest, warm, 55, 70, 60, 0, 5, 0, "rent warm");
                int warmBefore = warm.Gold;
                int purseBefore = ots.Purse;
                int paid = NpcBudget.PayInnRentNow(guest, l, new List<NpcProfile> { cold, warm, guest }, ots);
                int hi = NpcTiesRich.BallotLean(guest, warm);
                int lo = NpcTiesRich.BallotLean(guest, cold);
                bool paidWarm = warm.Gold > warmBefore && paid > 0;
                bool purseAlone = ots.Purse >= purseBefore + paid && warm.Gold == warmBefore;
                bool ok = paidWarm && !purseAlone && hi > lo;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + guest.Name + "->" + warm.Name +
                                 " paid=" + paid + " +g=" + (warm.Gold - warmBefore) +
                                 " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " paid=" + paid + " warm+" + (warm.Gold - warmBefore) +
                             " purse+" + (ots.Purse - purseBefore) + " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "rent_inn_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            return okTowns + NpcLuxSellerHeal.HealLuxSeller(hereR, hereT);
        }
    }
}
