// NPC Minds - F-witch-any: cold lean when no odd marks.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcWitchAnyHeal
    {
        /// <summary>AmongOdd over plain home folk prefers cold lean.</summary>
        public static int HealWitchAny(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            var rng = new System.Random(13);
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 3)
                    continue;
                NpcProfile accuser = null, cold = null, warm = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child")
                        continue;
                    if (accuser == null) { accuser = x; continue; }
                    if (cold == null) { cold = x; continue; }
                    warm = x;
                    break;
                }
                if (accuser == null || cold == null || warm == null)
                    continue;
                n++;
                NpcTiesRich.Set(accuser, cold, 0, 5, 0, 40, 0, 0, "witch any cold");
                NpcTiesRich.Set(accuser, warm, 60, 70, 60, 0, 15, 10, "witch any warm");
                var home = new List<NpcProfile> { cold, warm };
                NpcProfile got = NpcWitchPick.AmongOdd(accuser, home, rng);
                int lo = NpcTiesRich.BallotLean(accuser, cold);
                int hi = NpcTiesRich.BallotLean(accuser, warm);
                bool ok = got == cold && lo < hi;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + accuser.Name + "->" + cold.Name + " lo=" + lo + " hi=" + hi;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " got=" + (got != null ? got.Name : "?") + " lo=" + lo + " hi=" + hi;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "witch_any_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-brawl-odds — warm lean blocks fists.
            return okTowns + NpcBrawlOddsHeal.HealBrawlOdds(hereR, hereT);
        }
    }
}
