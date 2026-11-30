// NPC Minds - F-file-ambition: evidence that high Ambition ranks ahead of list-first filers.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcFileAmbitionHeal
    {
        /// <summary>Rank puts warm Ambition ahead of cold listed first for MaybeNpcFile.</summary>
        public static int HealFileAmbition(string hereR, string hereT)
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
                cold.Occupation = "merchant";
                warm.Occupation = "merchant";
                if (ots.Council != null)
                {
                    ots.Council.Remove(cold.Key);
                    ots.Council.Remove(warm.Key);
                }
                if (ots.Candidates != null)
                {
                    ots.Candidates.RemoveAll(r => r != null &&
                        (r.IndexOf(cold.Key) >= 0 || r.IndexOf(warm.Key) >= 0));
                }
                LifeState lc = NpcSimStore.Life(cold);
                LifeState lw = NpcSimStore.Life(warm);
                lc.Ambition = 55;
                lw.Ambition = 90;
                cold.Skill = 20;
                warm.Skill = 40;
                var pool = new List<NpcProfile> { cold, warm };
                List<NpcProfile> ranked = NpcFileAmbitionPick.Rank(pool, ots);
                int hi = NpcFileAmbitionPick.Score(warm);
                int lo = NpcFileAmbitionPick.Score(cold);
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
                File.WriteAllText(Path.Combine(dir, "file_ambition_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: keep SocietyDay heal chain — next living-society gap after file-ambition.
            return okTowns + NpcBuildSiteHeal.HealBuildSite(hereR, hereT);
        }
    }
}