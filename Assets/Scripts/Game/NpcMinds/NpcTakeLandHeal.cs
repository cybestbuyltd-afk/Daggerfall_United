// NPC Minds - F-take-land: land take-up prefers ambitious warm-to-grower, not poorest alone.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcTakeLandHeal
    {
        /// <summary>AmongLandTakers picks warm ambitious labourer; cold richer listed first.</summary>
        public static int HealTakeLand(string hereR, string hereT)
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
                NpcProfile grower = null, cold = null, warm = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Protected || x.Occupation == "child")
                        continue;
                    if (grower == null) { grower = x; continue; }
                    if (cold == null) { cold = x; continue; }
                    warm = x;
                    break;
                }
                if (grower == null || cold == null || warm == null)
                    continue;
                n++;
                grower.Occupation = "farmer";
                cold.Occupation = "labourer";
                warm.Occupation = "labourer";
                LifeState lc = NpcSimStore.Life(cold);
                LifeState lw = NpcSimStore.Life(warm);
                lc.Ambition = 30;
                lw.Ambition = 80;
                lc.TripBackDay = -1;
                lw.TripBackDay = -1;
                cold.Gold = 5;
                warm.Gold = 40;
                NpcTiesRich.Set(cold, grower, 5, 10, 5, 30, 0, 0, "land cold");
                NpcTiesRich.Set(grower, cold, 5, 10, 5, 30, 0, 0, "land cold back");
                NpcTiesRich.Set(warm, grower, 55, 70, 60, 0, 5, 0, "land warm");
                NpcTiesRich.Set(grower, warm, 55, 70, 60, 0, 5, 0, "land warm back");
                var pool = new List<NpcProfile> { cold, warm, grower };
                NpcProfile got = NpcEconomyMarket.AmongLandTakers(pool);
                int hi = NpcTiesRich.BallotLean(warm, grower);
                int lo = NpcTiesRich.BallotLean(cold, grower);
                bool ok = got == warm && lw.Ambition > lc.Ambition && hi > lo;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + warm.Name + " amb=" + lw.Ambition +
                                 " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " got=" + (got != null ? got.Name : "?") +
                             " ambW=" + lw.Ambition + " ambC=" + lc.Ambition +
                             " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "take_land_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: keep SocietyDay heal chain — next living-society gap after take-land.
            return okTowns + NpcPetitionGiverHeal.HealPetitionGiver(hereR, hereT);
        }
    }
}
