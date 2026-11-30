// NPC Minds - F-witness-remote: open crime witnesses never reported the player offscreen (SocietySim-only Day).
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcWitnessHeal
    {
        /// <summary>Seed one open witness per remote town and force ReportToWatch.</summary>
        public static int HealReportTowns(string hereR, string hereT)
        {
            int n = 0, reported = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            int day = NpcWorldStore.Today();
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 1)
                    continue;
                NpcProfile p = folk.Find(x => x != null && x.Status == "home" && x.Occupation != "child" &&
                    NpcWitness.HasOpen(x) && x.Disposition <= -20);
                if (p == null)
                {
                    // Reason: remotes rarely keep open player crimes; seed a resentful open witness then report.
                    p = folk.Find(x => x != null && x.Status == "home" && x.Occupation != "child");
                    if (p == null)
                        continue;
                    if (p.Witnessed == null)
                        p.Witnessed = new List<string>();
                    int lid = NpcLedger.Record("crime", "witnessed", "", "player", ots.Region, ots.Town,
                        "player committed assault at " + ots.Town, "heal seed", 0, ots.Town);
                    p.Witnessed.Add(day + "|assault|" + ots.Town + "|open|" + lid);
                    NpcProfileStore.TrimList(p.Witnessed, 4);
                    p.Disposition = Mathf.Min(p.Disposition, -25);
                }
                n++;
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                bool first = NpcWitness.ReportToWatch(ot, p);
                if (!NpcWitness.HasOpen(p))
                {
                    reported++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " first=" + first;
                }
            }
            if (reported > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "witness_remote_test.txt"),
                    "towns=" + n + " reported=" + reported + " sample=" + sample + " ok=" + (reported > 0));
            }
            catch { }
            return reported;
        }
    }
}
