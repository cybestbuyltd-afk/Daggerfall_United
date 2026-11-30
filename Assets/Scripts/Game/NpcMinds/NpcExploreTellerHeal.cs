// NPC Minds - F-explore-teller: evidence that knower+skill beats list-first Find.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcExploreTellerHeal
    {
        /// <summary>Among picks skilled knower over weak unknown listed first.</summary>
        public static int HealExploreTeller(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "";
            const int projectId = 4242;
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
                cold.Occupation = "labourer";
                warm.Occupation = "labourer";
                cold.Skill = 10;
                warm.Skill = 50;
                LifeState lc = NpcSimStore.Life(cold);
                LifeState lw = NpcSimStore.Life(warm);
                lc.Ambition = 10;
                lw.Ambition = 40;
                if (lc.Places != null) lc.Places.Remove(projectId);
                NpcCityKnow.Learn(warm, projectId);
                var pool = new List<NpcProfile> { cold, warm };
                NpcProfile got = NpcExploreTellerPick.Among(pool, projectId);
                int hi = NpcExploreTellerPick.Score(warm, projectId);
                int lo = NpcExploreTellerPick.Score(cold, projectId);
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
                File.WriteAllText(Path.Combine(dir, "explore_teller_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: keep SocietyDay heal chain — next living-society gap after explore-teller.
            return okTowns + NpcTripTraderHeal.HealTripTrader(hereR, hereT);
        }
    }
}
