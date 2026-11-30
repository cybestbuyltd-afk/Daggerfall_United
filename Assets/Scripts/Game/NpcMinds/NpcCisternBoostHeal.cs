// NPC Minds - F-cistern-boost: finished cistern CloseBuild raises Maintain Well Condition +50.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcCisternBoostHeal
    {
        /// <summary>F-cistern-boost: CloseBuild cistern → Finished → BoostPublic Well +50.</summary>
        public static int HealCisternBoost(string hereR, string hereT)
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
                NpcMaintain.ForceCondition(ots, NpcMaintain.Well, baseCond);
                Project built = new Project
                {
                    Id = NpcSimStore.NextId(),
                    Kind = NpcWorksPick.Cistern,
                    Status = "building",
                    Name = "heal cistern boost",
                    Cost = 200,
                    Funds = 200,
                    Progress = 100
                };
                ots.Projects.Add(built);
                NpcProperty.CloseBuild(ot, ots, built, day);
                int after = NpcMaintain.Condition(ots, NpcMaintain.Well);
                bool ok = built.Status == "done" && after == baseCond + 50;
                if (ok)
                {
                    boosted++;
                    if (sample.Length == 0)
                        sample = ots.Town + " well=" + baseCond + "->" + after;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " status=" + built.Status + " well=" + after;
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
                File.WriteAllText(Path.Combine(dir, "cistern_boost_test.txt"),
                    "towns=" + n + " boosted=" + boosted + " sample=" + sample +
                    " ok=" + (boosted > 0 && boosted * 2 >= n));
            }
            catch { }
            // Reason: F-quest-aware follows cistern on the society chord.
            return boosted + NpcQuestAwareHeal.HealQuestAware(hereR, hereT);
        }
    }
}
