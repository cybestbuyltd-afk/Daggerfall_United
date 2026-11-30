// NPC Minds - F-build-ambition: evidence that high Ambition ranks ahead of list-first permit ask.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcBuildAmbitionHeal
    {
        /// <summary>Rank puts warm Ambition ahead of cold listed first for Ambitions.</summary>
        public static int HealBuildAmbition(string hereR, string hereT)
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
                if (folk == null || folk.Count < 2)
                    continue;
                NpcProfile cold = null, warm = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Protected || x.Occupation == "child")
                        continue;
                    if (cold == null) { cold = x; continue; }
                    warm = x;
                    break;
                }
                if (cold == null || warm == null)
                    continue;
                n++;
                cold.Status = "home";
                warm.Status = "home";
                cold.Protected = false;
                warm.Protected = false;
                cold.Bond = "";
                warm.Bond = "";
                if (ots.Projects != null)
                {
                    for (int pi = 0; pi < ots.Projects.Count; pi++)
                    {
                        Project pr = ots.Projects[pi];
                        if (pr != null && (pr.OwnerKey == cold.Key || pr.OwnerKey == warm.Key))
                            pr.OwnerKey = "";
                    }
                }
                LifeState lc = NpcSimStore.Life(cold);
                LifeState lw = NpcSimStore.Life(warm);
                lc.Ambition = 60;
                lw.Ambition = 90;
                lc.Xp = 10;
                lw.Xp = 40;
                lc.WorkDays = 3;
                lw.WorkDays = 12;
                var pool = new List<NpcProfile> { cold, warm };
                List<NpcProfile> ranked = NpcBuildAmbitionPick.Rank(pool, ots);
                int hi = NpcBuildAmbitionPick.Score(warm);
                int lo = NpcBuildAmbitionPick.Score(cold);
                bool ok = ranked.Count >= 1 && ranked[0] == warm && hi > lo;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + warm.Name + " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " first=" + (ranked.Count > 0 ? ranked[0].Name : "?") +
                             " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "build_ambition_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: keep SocietyDay heal chain — next living-society gap after build-ambition.
            return okTowns + NpcFileAmbitionHeal.HealFileAmbition(hereR, hereT);
        }
    }
}