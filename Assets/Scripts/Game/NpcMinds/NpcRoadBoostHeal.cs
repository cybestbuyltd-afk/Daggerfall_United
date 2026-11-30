// NPC Minds - F-road-boost: finished road CloseBuild raises Maintain Road Condition +40.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcRoadBoostHeal
    {
        /// <summary>F-road-boost: CloseBuild road → Finished → BoostPublic Condition +40.</summary>
        public static int HealRoadBoost(string hereR, string hereT)
        {
            int n = 0, boosted = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            int day = NpcWorldStore.Today();
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 5)
                    continue;
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                if (ot == null)
                    continue;
                n++;
                if (ots.Projects == null)
                    ots.Projects = new List<Project>();
                const int baseCond = 20;
                NpcMaintain.ForceCondition(ots, NpcMaintain.Road, baseCond);
                Project built = new Project
                {
                    Id = NpcSimStore.NextId(),
                    Kind = NpcPublicWorks.Road,
                    Status = "building",
                    Name = "heal road boost",
                    Cost = 220,
                    Funds = 220,
                    Progress = 100
                };
                ots.Projects.Add(built);
                NpcProperty.CloseBuild(ot, ots, built, day);
                int after = NpcMaintain.Condition(ots, NpcMaintain.Road);
                bool ok = built.Status == "done" && after == baseCond + 40;
                if (ok)
                {
                    boosted++;
                    if (sample.Length == 0)
                        sample = ots.Town + " cond=" + baseCond + "->" + after;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " status=" + built.Status + " cond=" + after;
            }
            if (boosted > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "road_boost_test.txt"),
                    "towns=" + n + " boosted=" + boosted + " sample=" + sample +
                    " ok=" + (boosted > 0 && boosted * 2 >= n));
            }
            catch { }
            return boosted + NpcCisternBoostHeal.HealCisternBoost(hereR, hereT);
        }
    }
}
