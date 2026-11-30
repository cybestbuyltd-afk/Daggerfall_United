// NPC Minds - F-shop-guardian: evidence that warm kin ranks ahead of cold listed first.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcShopGuardianHeal
    {
        /// <summary>Among puts warm kin ahead of cold listed first for child shops.</summary>
        public static int HealShopGuardian(string hereR, string hereT)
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
                NpcProfile child = null, cold = null, warm = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Protected)
                        continue;
                    if (child == null) { child = x; continue; }
                    if (cold == null) { cold = x; continue; }
                    warm = x;
                    break;
                }
                if (child == null || cold == null || warm == null)
                    continue;
                n++;
                child.Status = "home";
                cold.Status = "home";
                warm.Status = "home";
                child.Occupation = "child";
                cold.Occupation = "merchant";
                warm.Occupation = "merchant";
                NpcProfileStore.SetRelation(child, "parent", cold.Name);
                NpcProfileStore.SetRelation(child, "parent", warm.Name);
                NpcProfileStore.SetRelation(cold, "child", child.Name);
                NpcProfileStore.SetRelation(warm, "child", child.Name);
                NpcTiesRich.Set(cold, child, 5, 10, 5, 30, 0, 0, "guard cold");
                NpcTiesRich.Set(child, cold, 5, 10, 5, 30, 0, 0, "guard cold back");
                NpcTiesRich.Set(warm, child, 55, 70, 60, 0, 5, 0, "guard warm");
                NpcTiesRich.Set(child, warm, 55, 70, 60, 0, 5, 0, "guard warm back");
                var pool = new List<NpcProfile> { cold, warm, child };
                NpcProfile got = NpcShopGuardianPick.Among(child, pool);
                int hi = NpcShopGuardianPick.Score(child, warm);
                int lo = NpcShopGuardianPick.Score(child, cold);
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
                File.WriteAllText(Path.Combine(dir, "shop_guardian_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: keep SocietyDay heal chain — next living-society gap after shop-guardian.
            return okTowns + NpcMigrateLeaverHeal.HealMigrateLeaver(hereR, hereT);
        }
    }
}