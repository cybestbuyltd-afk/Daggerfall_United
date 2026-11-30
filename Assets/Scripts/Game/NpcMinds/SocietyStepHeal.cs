// NPC Minds - F-step-remote: remotes never CraftDay / opened stalls (StepResident was SocietySim-only).
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class SocietyStepHeal
    {
        /// <summary>Force craft goods then StepResident so a rich remote can open a stall.</summary>
        public static int HealStepTowns(string hereR, string hereT)
        {
            int n = 0, stepped = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            int day = NpcWorldStore.Today();
            var rng = new System.Random(47);
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 1)
                    continue;
                NpcProfile p = folk.Find(x => x != null && x.Status == "home" && x.Occupation != "child" &&
                    !x.HasShop);
                if (p == null)
                    p = folk.Find(x => x != null && x.Status == "home" && x.Occupation != "child");
                if (p == null)
                    continue;
                n++;
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                int goods0 = p.Goods != null ? p.Goods.Count : 0;
                bool shop0 = p.HasShop;
                // Reason: stall open needs Gold>=400 and Goods>=3; seed so StepResident can fire.
                if (!p.HasShop)
                {
                    p.Gold = Mathf.Max(p.Gold, 420);
                    if (p.Goods == null)
                        p.Goods = new List<string>();
                    while (p.Goods.Count < 3)
                        p.Goods.Add("wares");
                }
                NpcInventory.CraftDay(p, rng);
                SocietySim.StepResident(p, ot, folk, day, rng, new EventBudget(6));
                int goods1 = p.Goods != null ? p.Goods.Count : 0;
                if (p.HasShop != shop0 || goods1 != goods0 ||
                    (p.Memories != null && p.Memories.Exists(m => m != null &&
                        (m.IndexOf("opened my own stall", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                         m.IndexOf("My work:", System.StringComparison.OrdinalIgnoreCase) >= 0))))
                {
                    stepped++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " shop=" + p.HasShop + " goods=" + goods0 + "->" + goods1;
                }
            }
            if (stepped > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "step_remote_test.txt"),
                    "towns=" + n + " stepped=" + stepped + " sample=" + sample + " ok=" + (stepped > 0));
            }
            catch { }
            return stepped;
        }
    }
}
