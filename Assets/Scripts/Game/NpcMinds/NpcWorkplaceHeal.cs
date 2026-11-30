// NPC Minds - F-work-remote: Workplace.Settle never ran offscreen; remotes kept blank WorkPlace forever.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcWorkplaceHeal
    {
        /// <summary>Clear one blank workplace then Settle (outdoor/street works without BuildingDirectory).</summary>
        public static int HealWorkTowns(string hereR, string hereT)
        {
            int n = 0, placed = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 1)
                    continue;
                NpcProfile p = folk.Find(x => x != null && NpcWorkplace.NeedsPlace(x));
                if (p == null)
                {
                    // Reason: remotes may already have a place; clear one adult so Settle must refill.
                    p = folk.Find(x => x != null && x.Status != "dead" && x.Status != "exiled" &&
                        x.Occupation != "child");
                    if (p == null)
                        continue;
                    NpcWorkplace.Clear(p);
                }
                n++;
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                int b, o, m;
                NpcWorkplace.Settle(ot, folk, out b, out o, out m);
                if (!NpcWorkplace.NeedsPlace(p))
                {
                    placed++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " " + NpcWorkplace.Label(p) +
                                 " b=" + b + " o=" + o;
                }
            }
            if (placed > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "work_remote_test.txt"),
                    "towns=" + n + " placed=" + placed + " sample=" + sample + " ok=" + (placed > 0));
            }
            catch { }
            return placed;
        }
    }
}
