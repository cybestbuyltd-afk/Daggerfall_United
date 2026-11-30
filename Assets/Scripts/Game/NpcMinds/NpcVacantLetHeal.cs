// NPC Minds - F-vacant-let: vacant lease prefers warm tenant, not first homeless Find.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcVacantLetHeal
    {
        /// <summary>AmongTenants picks warm homeless; cold listed first.</summary>
        public static int HealVacantLet(string hereR, string hereT)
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
                NpcProfile land = null, cold = null, warm = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Protected || x.Occupation == "child")
                        continue;
                    if (land == null) { land = x; continue; }
                    if (cold == null) { cold = x; continue; }
                    warm = x;
                    break;
                }
                if (land == null || cold == null || warm == null)
                    continue;
                n++;
                land.HomeKey = 9700 + (n % 400);
                land.HomeName = land.Name + "'s house";
                land.Status = "home";
                cold.HomeKey = 0;
                warm.HomeKey = 0;
                cold.Status = "home";
                warm.Status = "home";
                LifeState lc = NpcSimStore.Life(cold);
                LifeState lw = NpcSimStore.Life(warm);
                lc.Home = "homeless";
                lw.Home = "homeless";
                if (ots.Leases != null)
                {
                    ots.Leases.RemoveAll(r => r != null && (r.IndexOf(cold.Key) >= 0 || r.IndexOf(warm.Key) >= 0));
                }
                NpcTiesRich.Set(land, cold, 5, 10, 5, 30, 0, 0, "vacant cold");
                NpcTiesRich.Set(cold, land, 5, 10, 5, 30, 0, 0, "vacant cold back");
                NpcTiesRich.Set(land, warm, 55, 70, 60, 0, 5, 0, "vacant warm");
                NpcTiesRich.Set(warm, land, 55, 70, 60, 0, 5, 0, "vacant warm back");
                var pool = new List<NpcProfile> { cold, warm, land };
                NpcProfile got = NpcVacant.AmongTenants(land, ots, pool);
                int hi = NpcTiesRich.BallotLean(land, warm);
                int lo = NpcTiesRich.BallotLean(land, cold);
                bool ok = got == warm && hi > lo;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + land.Name + "->" + warm.Name +
                                 " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " got=" + (got != null ? got.Name : "?") +
                             " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "vacant_let_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            return okTowns + NpcVacantBuyHeal.HealVacantBuy(hereR, hereT);
        }
    }
}
