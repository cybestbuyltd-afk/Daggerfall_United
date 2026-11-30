// NPC Minds - F-council-respect: Form ballot tipped by TiesRich respect for candidate.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcCouncilRespectHeal
    {
        /// <summary>Same voter/cand: high respect Form &gt; low respect Form.</summary>
        public static int HealCouncilRespect(string hereR, string hereT)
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
                if (folk == null || folk.Count < 2)
                    continue;
                NpcProfile voter = null, cand = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !NpcOpinions.EligibleVoter(x))
                        continue;
                    if (voter == null) { voter = x; continue; }
                    cand = x;
                    break;
                }
                if (voter == null || cand == null || voter == cand)
                    continue;
                n++;
                NpcTiesRich.Set(voter, cand, 20, 70, 80, 0, 10, 5, "council respect heal high");
                int hi = NpcOpinions.Form(voter, cand, ots);
                NpcTiesRich.Set(voter, cand, 0, 20, 15, 10, 0, 0, "council respect heal low");
                int lo = NpcOpinions.Form(voter, cand, ots);
                if (hi > lo)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + voter.Name + "->" + cand.Name +
                                 " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "council_respect_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-permit-trust — permit Stance tips by TiesRich toward owner.
            return okTowns + NpcPermitTrustHeal.HealPermitTrust(hereR, hereT);
        }
    }
}
