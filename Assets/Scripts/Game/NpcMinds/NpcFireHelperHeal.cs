// NPC Minds - F-fire-helper: evidence that brave loyal helper beats list-first Find.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcFireHelperHeal
    {
        /// <summary>Rank puts warm Courage ahead of cold listed first.</summary>
        public static int HealFireHelper(string hereR, string hereT)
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
                if (folk == null || folk.Count < 3)
                    continue;
                NpcProfile victim = null, cold = null, warm = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Protected || x.Occupation == "child")
                        continue;
                    if (victim == null) { victim = x; continue; }
                    if (cold == null) { cold = x; continue; }
                    warm = x;
                    break;
                }
                if (victim == null || cold == null || warm == null)
                    continue;
                n++;
                var c = new Crisis
                {
                    Region = ots.Region, Town = ots.Town, Kind = NpcCrisis.Fire,
                    Victim = victim.Name, VictimKey = victim.Key, Severity = 40
                };
                LifeState lc = NpcSimStore.Life(cold);
                LifeState lw = NpcSimStore.Life(warm);
                lc.Courage = 10;
                lc.Loyalty = 10;
                lc.Empathy = 10;
                lw.Courage = 80;
                lw.Loyalty = 70;
                lw.Empathy = 60;
                cold.Spouse = "";
                warm.Spouse = "";
                var pool = new List<NpcProfile> { victim, cold, warm };
                List<NpcProfile> ranked = NpcFireHelperPick.Rank(pool, c);
                int hi = NpcFireHelperPick.Score(warm, c);
                int lo = NpcFireHelperPick.Score(cold, c);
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
                File.WriteAllText(Path.Combine(dir, "fire_helper_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: keep SocietyDay heal chain — next living-society gap after fire-helper.
            return okTowns + NpcContagionSourceHeal.HealContagionSource(hereR, hereT);
        }
    }
}
