// NPC Minds - F-newcomer-land: newcomer lease prefers warm host, not first HomeKey.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcNewcomerLandHeal
    {
        /// <summary>AmongHosts / House lease picks warm landlord; cold listed first.</summary>
        public static int HealNewcomerLand(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            int day = NpcWorldStore.Today();
            var rng = new System.Random(59);
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 3)
                    continue;
                NpcProfile tenant = null, cold = null, warm = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Protected || x.Occupation == "child")
                        continue;
                    if (tenant == null) { tenant = x; continue; }
                    if (cold == null) { cold = x; continue; }
                    warm = x;
                    break;
                }
                if (tenant == null || cold == null || warm == null)
                    continue;
                n++;
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                int coldHome = 9100 + (n % 400);
                int warmHome = 9500 + (n % 400);
                tenant.HomeKey = 0;
                tenant.HomeName = "";
                LifeState lt = NpcSimStore.Life(tenant);
                lt.Home = "homeless";
                cold.HomeKey = coldHome;
                cold.HomeName = cold.Name + "'s house";
                warm.HomeKey = warmHome;
                warm.HomeName = warm.Name + "'s house";
                cold.Status = "home";
                warm.Status = "home";
                tenant.Status = "home";
                NpcTiesRich.Set(tenant, cold, 5, 10, 5, 30, 0, 0, "land cold");
                NpcTiesRich.Set(cold, tenant, 5, 10, 5, 30, 0, 0, "land cold back");
                NpcTiesRich.Set(tenant, warm, 55, 70, 60, 0, 5, 0, "land warm");
                NpcTiesRich.Set(warm, tenant, 55, 70, 60, 0, 5, 0, "land warm back");
                if (ots.Leases != null)
                    ots.Leases.RemoveAll(r => r != null && r.IndexOf(tenant.Key) >= 0);
                var pool = new List<NpcProfile> { cold, warm, tenant };
                NpcProfile got = NpcLandlordPick.AmongHosts(tenant, pool, rng);
                bool leased = got != null && NpcResidence.FormLease(ot, ots, got, tenant, day);
                int hi = NpcTiesRich.BallotLean(tenant, warm);
                int lo = NpcTiesRich.BallotLean(tenant, cold);
                bool ok = got == warm && leased && tenant.HomeKey == warmHome && hi > lo;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + tenant.Name + "->" + warm.Name +
                                 " home=" + tenant.HomeKey + " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " got=" + (got != null ? got.Name : "?") +
                             " leased=" + leased + " home=" + tenant.HomeKey +
                             " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "newcomer_land_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            return okTowns + NpcJoinKinHeal.HealJoinKin(hereR, hereT);
        }
    }
}
