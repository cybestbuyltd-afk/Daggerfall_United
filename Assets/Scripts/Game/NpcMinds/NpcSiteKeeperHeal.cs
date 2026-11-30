// NPC Minds - F-site-keeper: evidence that high Ambition ranks ahead of list-first workplace claim.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcSiteKeeperHeal
    {
        /// <summary>Among puts warm Ambition ahead of cold listed first for public keepers.</summary>
        public static int HealSiteKeeper(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            string[] jobs = new[] { "farmer", "merchant", "labourer", "miller" };
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 2)
                    continue;
                NpcProfile cold = null, warm = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Protected || x.Occupation == "child")
                        continue;
                    if (cold == null) { cold = x; continue; }
                    warm = x;
                    break;
                }
                if (cold == null || warm == null)
                    continue;
                n++;
                cold.Status = "home";
                warm.Status = "home";
                cold.HasShop = false;
                warm.HasShop = false;
                cold.WorkKey = 0;
                warm.WorkKey = 0;
                cold.Occupation = "farmer";
                warm.Occupation = "farmer";
                LifeState lc = NpcSimStore.Life(cold);
                LifeState lw = NpcSimStore.Life(warm);
                lc.Ambition = 20;
                lw.Ambition = 80;
                cold.Skill = 20;
                warm.Skill = 40;
                var pool = new List<NpcProfile> { cold, warm };
                NpcProfile got = NpcSiteKeeperPick.Among(pool, jobs);
                int hi = NpcSiteKeeperPick.Score(warm);
                int lo = NpcSiteKeeperPick.Score(cold);
                bool ok = got == warm && hi > lo;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + warm.Name + " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " got=" + (got != null ? got.Name : "?") +
                             " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "site_keeper_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: keep SocietyDay heal chain — next living-society gap after site-keeper.
            return okTowns + NpcShopGuardianHeal.HealShopGuardian(hereR, hereT);
        }
    }
}