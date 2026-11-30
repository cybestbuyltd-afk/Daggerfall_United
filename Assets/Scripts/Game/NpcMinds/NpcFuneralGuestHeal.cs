// NPC Minds - F-funeral-guest: funeral guests prefer warm lean to the dead, not list trim.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcFuneralGuestHeal
    {
        /// <summary>AmongFuneralGuests picks warm; cold listed first so RemoveAt(last) would keep cold.</summary>
        public static int HealFuneralGuest(string hereR, string hereT)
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
                NpcProfile dead = null, cold = null, warm = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Protected || x.Occupation == "child")
                        continue;
                    if (dead == null) { dead = x; continue; }
                    if (cold == null) { cold = x; continue; }
                    warm = x;
                    break;
                }
                if (dead == null || cold == null || warm == null)
                    continue;
                n++;
                NpcTiesRich.Set(cold, dead, 5, 10, 5, 30, 0, 0, "funeral guest cold");
                NpcTiesRich.Set(dead, cold, 5, 10, 5, 30, 0, 0, "funeral guest cold back");
                NpcTiesRich.Set(warm, dead, 55, 70, 60, 0, 5, 0, "funeral guest warm");
                NpcTiesRich.Set(dead, warm, 55, 70, 60, 0, 5, 0, "funeral guest warm back");
                var pool = new List<NpcProfile> { cold, warm };
                NpcProfile got = NpcGathering.AmongFuneralGuests(dead, pool, null);
                int hi = NpcTiesRich.BallotLean(warm, dead) + NpcTiesRich.BallotLean(dead, warm);
                int lo = NpcTiesRich.BallotLean(cold, dead) + NpcTiesRich.BallotLean(dead, cold);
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
                File.WriteAllText(Path.Combine(dir, "funeral_guest_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: keep SocietyDay heal chain — next living-society gap after funeral-guest.
            return okTowns + NpcWeddingGuestHeal.HealWeddingGuest(hereR, hereT);
        }
    }
}
