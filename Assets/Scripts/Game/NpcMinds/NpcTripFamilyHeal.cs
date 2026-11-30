// NPC Minds - F-trip-family: evidence that loyal homesick beats list-first Find.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcTripFamilyHeal
    {
        /// <summary>Among picks high Loyalty+away over cold listed first.</summary>
        public static int HealTripFamily(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "";
            int day = NpcWorldStore.Today();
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
                    if (x.Key != null && x.Key.Contains("|visitor|"))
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
                cold.Origin = "Farhold";
                warm.Origin = "Farhold";
                cold.ArrivedDay = day - 10;
                warm.ArrivedDay = day - 30;
                LifeState lc = NpcSimStore.Life(cold);
                LifeState lw = NpcSimStore.Life(warm);
                lc.Loyalty = 20;
                lw.Loyalty = 80;
                lc.TripKind = "";
                lw.TripKind = "";
                if (NpcHabits.State != null && NpcHabits.State.OwnDeeds != null)
                {
                    NpcHabits.State.OwnDeeds.RemoveAll(d => d != null &&
                        (d.OwnerKey == cold.Key || d.OwnerKey == warm.Key));
                }
                var pool = new List<NpcProfile> { cold, warm };
                NpcProfile got = NpcTripFamilyPick.Among(pool, day);
                int hi = NpcTripFamilyPick.Score(warm, day);
                int lo = NpcTripFamilyPick.Score(cold, day);
                bool ok = got == warm && hi > lo;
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
                File.WriteAllText(Path.Combine(dir, "trip_family_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: keep SocietyDay heal chain — next living-society gap after trip-family.
            return okTowns + NpcCaravanMateHeal.HealCaravanMate(hereR, hereT);
        }
    }
}
