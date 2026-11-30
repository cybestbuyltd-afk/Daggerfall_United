// NPC Minds - F-water-remote: thirst/drink lived only in player-town DayLife hours.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcWaterHeal
    {
        /// <summary>Force a thirsty remote adult through Drink; write water_remote_test.</summary>
        public static int HealWaterTowns(string hereR, string hereT)
        {
            int n = 0, drank = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null)
                    continue;
                NpcProfile p = folk.Find(x => x != null && SocietySim.CanAct(x) && x.Occupation != "child");
                if (p == null)
                    continue;
                n++;
                LifeState l = NpcSimStore.Life(p);
                l.Thirst = 80;
                int before = l.Thirst;
                bool got = NpcWater.Drink(p, l, ots);
                if (got && l.Thirst < before)
                {
                    drank++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " " + (l.Doing ?? "") + " thirst=" + l.Thirst;
                }
            }
            if (drank > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "water_remote_test.txt"),
                    "towns=" + n + " drank=" + drank + " sample=" + sample + " ok=" + (drank > 0));
            }
            catch { }
            return drank;
        }
    }
}
