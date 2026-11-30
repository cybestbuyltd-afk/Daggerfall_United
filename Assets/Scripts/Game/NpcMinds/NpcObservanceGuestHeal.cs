// NPC Minds - F-observance-guest: observance guests prefer warm lean to host, not first Find.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcObservanceGuestHeal
    {
        /// <summary>AmongGuests picks warm; cold listed first so foreach would lose.</summary>
        public static int HealObservanceGuest(string hereR, string hereT)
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
                NpcProfile host = null, cold = null, warm = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Protected || x.Occupation == "child")
                        continue;
                    if (host == null) { host = x; continue; }
                    if (cold == null) { cold = x; continue; }
                    warm = x;
                    break;
                }
                if (host == null || cold == null || warm == null)
                    continue;
                n++;
                NpcTiesRich.Set(cold, host, 5, 10, 5, 30, 0, 0, "obs guest cold");
                NpcTiesRich.Set(host, cold, 5, 10, 5, 30, 0, 0, "obs guest cold back");
                NpcTiesRich.Set(warm, host, 55, 70, 60, 0, 5, 0, "obs guest warm");
                NpcTiesRich.Set(host, warm, 55, 70, 60, 0, 5, 0, "obs guest warm back");
                var pool = new List<NpcProfile> { cold, warm, host };
                NpcProfile got = NpcCustoms.AmongGuests(pool, host, null);
                int hi = NpcTiesRich.BallotLean(warm, host) + NpcTiesRich.BallotLean(host, warm);
                int lo = NpcTiesRich.BallotLean(cold, host) + NpcTiesRich.BallotLean(host, cold);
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
                File.WriteAllText(Path.Combine(dir, "observance_guest_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: keep SocietyDay heal chain — next living-society gap after observance-guest.
            return okTowns + NpcWillPrimaryHeal.HealWillPrimary(hereR, hereT);
        }
    }
}
