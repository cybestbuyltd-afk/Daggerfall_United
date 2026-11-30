// NPC Minds - F-funeral-host: funeral host prefers warm lean to the dead, not list order.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcFuneralHostHeal
    {
        /// <summary>AmongFuneralHosts picks warm; cold listed first so guests[0] would lose.</summary>
        public static int HealFuneralHost(string hereR, string hereT)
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
                NpcTiesRich.Set(cold, dead, 5, 10, 5, 30, 0, 0, "funeral cold");
                NpcTiesRich.Set(dead, cold, 5, 10, 5, 30, 0, 0, "funeral cold back");
                NpcTiesRich.Set(warm, dead, 55, 70, 60, 0, 5, 0, "funeral warm");
                NpcTiesRich.Set(dead, warm, 55, 70, 60, 0, 5, 0, "funeral warm back");
                var guests = new List<NpcProfile> { cold, warm };
                NpcProfile got = NpcGathering.AmongFuneralHosts(dead, guests);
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
                File.WriteAllText(Path.Combine(dir, "funeral_host_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: keep SocietyDay heal chain — next living-society gap after funeral-host.
            return okTowns + NpcFuneralGuestHeal.HealFuneralGuest(hereR, hereT);
        }
    }
}
