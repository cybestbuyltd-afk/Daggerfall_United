// NPC Minds - F-bonds-remote: offscreen towns never Fed/Met because Bonds.Day required CanAct(home).
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcBondsHeal
    {
        const int HungryAt = 70;

        /// <summary>Force one hungry remote adult past HungryAt then run Bonds.Day so kin share a meal.</summary>
        public static int HealFeedTowns(string hereR, string hereT)
        {
            int n = 0, fed = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            int day = NpcWorldStore.Today();
            var rng = new System.Random(37);
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 2)
                    continue;
                NpcProfile p = folk.Find(x => x != null && x.Status != "dead" && x.Status != "exiled" &&
                    x.Occupation != "child");
                if (p == null)
                    continue;
                n++;
                LifeState l = NpcSimStore.Life(p);
                int hunger0 = l.Hunger, food0 = l.Food;
                l.Hunger = Mathf.Max(l.Hunger, HungryAt + 5);
                l.Food = 0;
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                NpcBonds.Day(ot, folk, day, rng, new EventBudget(4));
                if (l.Hunger < hunger0 || NpcSimStore.Life(p).Food > food0 ||
                    (p.Memories != null && p.Memories.Exists(m => m != null &&
                        m.IndexOf("fed me", System.StringComparison.OrdinalIgnoreCase) >= 0)))
                {
                    fed++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " hunger=" + hunger0 + "->" + l.Hunger;
                }
            }
            if (fed > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "bonds_remote_test.txt"),
                    "towns=" + n + " fed=" + fed + " sample=" + sample + " ok=" + (fed > 0));
            }
            catch { }
            return fed;
        }
    }
}
