// NPC Minds - F-will-rival: will feud partner prefers coldest co-heir, not list order.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcWillRivalHeal
    {
        /// <summary>AmongRivals picks cold vs primary; warm listed first so heirs[1] would lose.</summary>
        public static int HealWillRival(string hereR, string hereT)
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
                NpcProfile primary = null, warm = null, cold = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Protected || x.Occupation == "child")
                        continue;
                    if (primary == null) { primary = x; continue; }
                    if (warm == null) { warm = x; continue; }
                    cold = x;
                    break;
                }
                if (primary == null || warm == null || cold == null)
                    continue;
                n++;
                NpcTiesRich.Set(warm, primary, 55, 70, 60, 0, 5, 0, "will rival warm");
                NpcTiesRich.Set(primary, warm, 55, 70, 60, 0, 5, 0, "will rival warm back");
                NpcTiesRich.Set(cold, primary, 5, 10, 5, 30, 0, 0, "will rival cold");
                NpcTiesRich.Set(primary, cold, 5, 10, 5, 30, 0, 0, "will rival cold back");
                // Reason: warm first so heirs[1] after primary would be warm; AmongRivals must pick cold.
                var heirs = new List<NpcProfile> { primary, warm, cold };
                NpcProfile got = NpcWillPick.AmongRivals(primary, heirs);
                int hi = NpcTiesRich.BallotLean(warm, primary) + NpcTiesRich.BallotLean(primary, warm);
                int lo = NpcTiesRich.BallotLean(cold, primary) + NpcTiesRich.BallotLean(primary, cold);
                bool ok = got == cold && lo < hi;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + cold.Name + " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " got=" + (got != null ? got.Name : "?") +
                             " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "will_rival_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: keep SocietyDay heal chain — next living-society gap after will-rival.
            return okTowns + NpcFuneralHostHeal.HealFuneralHost(hereR, hereT);
        }
    }
}
