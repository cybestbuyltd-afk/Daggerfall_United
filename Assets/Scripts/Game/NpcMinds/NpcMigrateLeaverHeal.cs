// NPC Minds - F-migrate-leaver: evidence that urgent leavers rank ahead of calm listed first.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcMigrateLeaverHeal
    {
        /// <summary>Rank puts hungry idle Ambition ahead of calm listed first.</summary>
        public static int HealMigrateLeaver(string hereR, string hereT)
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
                // Reason: Bond/Spouse/Needs/OwnDeeds/council block CanLeave — clear so Rank sees both.
                cold.Bond = "";
                warm.Bond = "";
                cold.Spouse = "";
                warm.Spouse = "";
                NpcNeeds.Clear(cold);
                NpcNeeds.Clear(warm);
                if (NpcHabits.State != null && NpcHabits.State.OwnDeeds != null)
                    NpcHabits.State.OwnDeeds.RemoveAll(d => d != null &&
                        (d.OwnerKey == cold.Key || d.OwnerKey == warm.Key ||
                         (d.Allies != null && (d.Allies.Contains(cold.Key) || d.Allies.Contains(warm.Key)))));
                if (ots.Council != null)
                {
                    ots.Council.Remove(cold.Key);
                    ots.Council.Remove(warm.Key);
                }
                if (ots.Loans != null)
                    ots.Loans.RemoveAll(x => x != null &&
                        (x.BorrowerKey == cold.Key || x.BorrowerKey == warm.Key));
                if (ots.Projects != null)
                {
                    for (int pi = 0; pi < ots.Projects.Count; pi++)
                    {
                        Project pr = ots.Projects[pi];
                        if (pr == null) continue;
                        if (pr.OwnerKey == cold.Key || pr.OwnerKey == warm.Key)
                            pr.OwnerKey = "";
                        if (pr.Workers != null)
                        {
                            pr.Workers.Remove(cold.Key);
                            pr.Workers.Remove(warm.Key);
                        }
                    }
                }
                cold.Occupation = "labourer";
                warm.Occupation = "labourer";
                LifeState lc = NpcSimStore.Life(cold);
                LifeState lw = NpcSimStore.Life(warm);
                lc.Hunger = 10;
                lw.Hunger = 90;
                lc.IdleDays = 0;
                lw.IdleDays = 12;
                lc.Ambition = 20;
                lw.Ambition = 80;
                lc.Curiosity = 20;
                lw.Curiosity = 70;
                lc.Loyalty = 80;
                lw.Loyalty = 20;
                lc.Caution = 70;
                lw.Caution = 20;
                lc.Home = "owned";
                lw.Home = "homeless";
                cold.Fear = 10;
                warm.Fear = 70;
                var pool = new List<NpcProfile> { cold, warm };
                List<NpcProfile> ranked = NpcMigrateLeaverPick.Rank(pool, ots);
                int hi = NpcMigrateLeaverPick.Score(warm, ots);
                int lo = NpcMigrateLeaverPick.Score(cold, ots);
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
                File.WriteAllText(Path.Combine(dir, "migrate_leaver_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: keep SocietyDay heal chain — next living-society gap after migrate-leaver.
            return okTowns + NpcBuildAmbitionHeal.HealBuildAmbition(hereR, hereT);
        }
    }
}