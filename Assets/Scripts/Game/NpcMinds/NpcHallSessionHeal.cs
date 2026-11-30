// NPC Minds - F-hall-remote: hall sittings lived only in DayLife; remotes never filed/ruled citizen asks.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcHallSessionHeal
    {
        /// <summary>Seed one citizen petition per remote hall town and advance a sitting day to a ruling.</summary>
        public static int HealHallTowns(string hereR, string hereT)
        {
            int n = 0, ruled = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                if (!NpcHallSession.HasHall(ots))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 2)
                    continue;
                if (ots.Council == null || ots.Council.Count == 0)
                    continue;
                NpcProfile who = folk.Find(x => x != null && x.Status == "home" && x.Occupation != "child" &&
                    !ots.Council.Contains(x.Key));
                if (who == null)
                    continue;
                n++;
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                if (ots.Motions == null)
                    ots.Motions = new List<CouncilMotion>();
                // Reason: clear stale citizen opens so MaxOpenCitizen does not block the heal file.
                ots.Motions.RemoveAll(m => m != null && m.Kind == NpcHallSession.Citizen &&
                    NpcPetition.Pending(m));
                CouncilMotion mot = NpcPetition.File(ots, who, "Mend the dirt path by the new houses",
                    "dirt plots need a paved way", 40, NpcWorldStore.Today());
                if (mot == null)
                    continue;
                NpcProfileStore.AddMemory(who, "I proposed to the council at " +
                    NpcHallSession.HallName(ots) + ": Mend the dirt path by the new houses.");
                // Reason: advance Submitted→Reviewed→Scheduled→Heard across sitting hours (not live clock).
                int[] hrs = { 8, 10, 12, 14 };
                for (int i = 0; i < hrs.Length; i++)
                    NpcHallSession.TickTown(ot, ots, folk, hrs[i]);
                if (mot.Status == "passed" || mot.Status == "failed" || mot.Status == "saving" ||
                    mot.Status == "done")
                {
                    ruled++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + who.Name + " " + mot.Status + " " + mot.Yes + "-" + mot.No;
                }
            }
            if (ruled > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "hall_remote_test.txt"),
                    "towns=" + n + " ruled=" + ruled + " sample=" + sample + " ok=" + (ruled > 0));
            }
            catch { }
            return ruled;
        }
    }
}
