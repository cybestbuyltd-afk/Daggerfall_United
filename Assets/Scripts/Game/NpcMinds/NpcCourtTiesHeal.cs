// NPC Minds - F-court-ties: Courtship sweetheart pick tipped by TiesRich.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcCourtTiesHeal
    {
        /// <summary>Same suitor: high-tie match preferred over low-tie rival.</summary>
        public static int HealCourtTies(string hereR, string hereT)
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
                NpcProfile a = null, hi = null, lo = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child" ||
                        !string.IsNullOrEmpty(x.Spouse))
                        continue;
                    if (a == null) { a = x; continue; }
                    if (hi == null) { hi = x; continue; }
                    lo = x;
                    break;
                }
                if (a == null || hi == null || lo == null)
                    continue;
                n++;
                NpcTiesRich.Set(a, hi, 30, 70, 80, 0, 20, 5, "court ties heal high");
                NpcTiesRich.Set(hi, a, 30, 70, 80, 0, 20, 5, "court ties heal high back");
                NpcTiesRich.Set(a, lo, 0, 15, 10, 20, 0, 0, "court ties heal low");
                NpcTiesRich.Set(lo, a, 0, 15, 10, 20, 0, 0, "court ties heal low back");
                // Reason: only these three so leftover town ties cannot steal the pick.
                List<NpcProfile> trio = new List<NpcProfile>();
                trio.Add(a); trio.Add(hi); trio.Add(lo);
                NpcProfile pick = SocietySim.PickSweetheart(a, trio);
                if (pick == hi)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + a.Name + "->" + hi.Name + " not " + lo.Name;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " picked=" + (pick != null ? pick.Name : "null");
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "court_ties_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-wed-ties — marriage deepens TiesRich both ways.
            return okTowns + NpcWedTiesHeal.HealWedTies(hereR, hereT);
        }
    }
}
