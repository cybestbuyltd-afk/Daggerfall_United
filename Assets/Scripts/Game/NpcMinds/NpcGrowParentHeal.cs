// NPC Minds - F-grow-parent: come-of-age parent pick prefers warm, not first Find.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcGrowParentHeal
    {
        /// <summary>Among picks warm parent; cold listed first. GrowUpNow copies warm trade when rng allows.</summary>
        public static int HealGrowParent(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            // Reason: seed 1 → Next(2)==1 so GrowUp takes parent trade when parent != guard.
            var rng = new System.Random(1);
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 3)
                    continue;
                NpcProfile youth = null, cold = null, warm = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || x.Protected || x.Status == "dead" || x.Status == "exiled")
                        continue;
                    if (youth == null) { youth = x; continue; }
                    if (cold == null) { cold = x; continue; }
                    warm = x;
                    break;
                }
                if (youth == null || cold == null || warm == null)
                    continue;
                n++;
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                youth.Occupation = "child";
                youth.Protected = false;
                youth.Status = "home";
                cold.Occupation = "labourer";
                warm.Occupation = "smith";
                cold.Status = "home";
                warm.Status = "home";
                NpcProfileStore.SetRelation(youth, "parent", cold.Name);
                NpcProfileStore.SetRelation(youth, "parent", warm.Name);
                NpcProfileStore.SetRelation(cold, "child", youth.Name);
                NpcProfileStore.SetRelation(warm, "child", youth.Name);
                NpcTiesRich.Set(youth, cold, 5, 10, 5, 30, 0, 0, "grow cold");
                NpcTiesRich.Set(cold, youth, 5, 10, 5, 30, 0, 0, "grow cold back");
                NpcTiesRich.Set(youth, warm, 55, 70, 60, 0, 20, 0, "grow warm");
                NpcTiesRich.Set(warm, youth, 55, 70, 60, 0, 20, 0, "grow warm back");
                var pool = new List<NpcProfile> { cold, warm, youth };
                NpcProfile got = NpcGrowParentPick.Among(youth, pool);
                string job = NpcFamily.GrowUpNow(youth, ot, pool, rng);
                int hi = NpcTiesRich.BallotLean(youth, warm);
                int lo = NpcTiesRich.BallotLean(youth, cold);
                bool ok = got == warm && job == "smith" && hi > lo;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + youth.Name + "->" + warm.Name +
                                 " job=" + job + " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " got=" + (got != null ? got.Name : "?") +
                             " job=" + job + " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "grow_parent_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            return okTowns + NpcSupplySellerHeal.HealSupplySeller(hereR, hereT);
        }
    }
}
