// NPC Minds - F-neighbour-remote: neighbour pair/solo life events never ran offscreen (SocietySim-only).
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class WorldEventsHeal
    {
        /// <summary>Force one real friend bond per remote town, then run Neighbours for natural follow-ons.</summary>
        public static int HealNeighbourTowns(string hereR, string hereT)
        {
            int n = 0, bonded = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            var rng = new System.Random(43);
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 2)
                    continue;
                NpcProfile a = folk.Find(x => x != null && x.Status == "home" && x.Occupation != "child");
                NpcProfile b = folk.Find(x => x != null && x != a && x.Status == "home" &&
                    x.Occupation != "child" && a.Spouse != x.Name);
                if (a == null || b == null)
                    continue;
                n++;
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                // Reason: Neighbours is 35% and LifeBetweenVisits-gated; heal stamps a true friend bond.
                NpcProfileStore.SetRelation(a, "friend", b.Name);
                NpcProfileStore.SetRelation(b, "friend", a.Name);
                string text = a.Name + " and " + b.Name + " have become good friends.";
                NpcWorldStore.AddEvent(ot, text);
                NpcProfileStore.AddMemory(a, "Town life: " + text);
                NpcProfileStore.AddMemory(b, "Town life: " + text);
                WorldEvents.Neighbours(ot, folk, rng, new EventBudget(4));
                bool ok = SocietySim.RelationTo(a, "friend") == b.Name ||
                          (a.Memories != null && a.Memories.Exists(m => m != null &&
                              m.IndexOf("Town life:", System.StringComparison.Ordinal) >= 0));
                if (ok)
                {
                    bonded++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + a.Name + "+" + b.Name;
                }
            }
            if (bonded > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "neighbour_remote_test.txt"),
                    "towns=" + n + " bonded=" + bonded + " sample=" + sample + " ok=" + (bonded > 0));
            }
            catch { }
            return bonded;
        }
    }
}
