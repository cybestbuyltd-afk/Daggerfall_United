// NPC Minds - F-build-site: evidence that near-done funded works rank ahead of list-first.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcBuildSiteHeal
    {
        /// <summary>Among puts high-Progress ahead of low-Progress listed first.</summary>
        public static int HealBuildSite(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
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
                NpcProfile hand = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Protected || x.Occupation == "child")
                        continue;
                    hand = x;
                    break;
                }
                if (hand == null)
                    continue;
                n++;
                var cold = new Project
                {
                    Id = -101, Kind = "house", Name = "Cold shed", Status = "building",
                    Progress = 10, Funds = 40, Workers = new List<string>()
                };
                var warm = new Project
                {
                    Id = -102, Kind = "house", Name = "Warm hall", Status = "building",
                    Progress = 85, Funds = 30, Workers = new List<string>()
                };
                var saved = ots.Projects;
                ots.Projects = new List<Project> { cold, warm };
                Project got = NpcBuildSitePick.Among(ots, hand);
                int hi = NpcBuildSitePick.Score(warm, hand);
                int lo = NpcBuildSitePick.Score(cold, hand);
                bool ok = got == warm && hi > lo;
                ots.Projects = saved;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + warm.Name + " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " got=" + (got != null ? got.Name : "?") +
                             " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "build_site_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: keep SocietyDay heal chain — next living-society gap after build-site.
            return okTowns + NpcDayAmbitionHeal.HealDayAmbition(hereR, hereT);
        }
    }
}