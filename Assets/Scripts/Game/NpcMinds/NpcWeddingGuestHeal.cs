// NPC Minds - F-wedding-guest: wedding guests prefer warm lean to the couple, not list trim.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcWeddingGuestHeal
    {
        /// <summary>AmongWeddingGuests picks warm; cold listed first so RemoveAt(last) would keep cold.</summary>
        public static int HealWeddingGuest(string hereR, string hereT)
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
                if (folk == null || folk.Count < 4)
                    continue;
                NpcProfile a = null, b = null, cold = null, warm = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Protected || x.Occupation == "child")
                        continue;
                    if (a == null) { a = x; continue; }
                    if (b == null) { b = x; continue; }
                    if (cold == null) { cold = x; continue; }
                    warm = x;
                    break;
                }
                if (a == null || b == null || cold == null || warm == null)
                    continue;
                n++;
                NpcTiesRich.Set(cold, a, 5, 10, 5, 30, 0, 0, "wed cold a");
                NpcTiesRich.Set(a, cold, 5, 10, 5, 30, 0, 0, "wed cold a back");
                NpcTiesRich.Set(cold, b, 5, 10, 5, 30, 0, 0, "wed cold b");
                NpcTiesRich.Set(b, cold, 5, 10, 5, 30, 0, 0, "wed cold b back");
                NpcTiesRich.Set(warm, a, 55, 70, 60, 0, 5, 0, "wed warm a");
                NpcTiesRich.Set(a, warm, 55, 70, 60, 0, 5, 0, "wed warm a back");
                NpcTiesRich.Set(warm, b, 55, 70, 60, 0, 5, 0, "wed warm b");
                NpcTiesRich.Set(b, warm, 55, 70, 60, 0, 5, 0, "wed warm b back");
                var pool = new List<NpcProfile> { cold, warm };
                NpcProfile got = NpcGathering.AmongWeddingGuests(a, b, pool, null);
                int hi = NpcTiesRich.BallotLean(warm, a) + NpcTiesRich.BallotLean(a, warm) +
                         NpcTiesRich.BallotLean(warm, b) + NpcTiesRich.BallotLean(b, warm);
                int lo = NpcTiesRich.BallotLean(cold, a) + NpcTiesRich.BallotLean(a, cold) +
                         NpcTiesRich.BallotLean(cold, b) + NpcTiesRich.BallotLean(b, cold);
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
                File.WriteAllText(Path.Combine(dir, "wedding_guest_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: keep SocietyDay heal chain — next living-society gap after wedding-guest.
            return okTowns + NpcChildTeacherHeal.HealChildTeacher(hereR, hereT);
        }
    }
}
