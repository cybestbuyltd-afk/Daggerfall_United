// NPC Minds - F-citizen-trust: citizen Stance tipped by TiesRich toward petitioner.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcCitizenTrustHeal
    {
        /// <summary>Same voter/petitioner: high respect lean &gt; low respect lean.</summary>
        public static int HealCitizenTrust(string hereR, string hereT)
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
                NpcProfile voter = null, petitioner = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child")
                        continue;
                    if (voter == null) { voter = x; continue; }
                    petitioner = x;
                    break;
                }
                if (voter == null || petitioner == null || voter.Key == petitioner.Key)
                    continue;
                n++;
                CouncilMotion m = new CouncilMotion();
                m.Kind = "citizen";
                m.ByKey = petitioner.Key;
                m.ByName = petitioner.Name;
                m.Cost = 20;
                m.Why = "hungry streets";
                m.Text = "feed the poor";
                NpcTiesRich.Set(voter, petitioner, 20, 70, 80, 0, 10, 5, "citizen trust heal high");
                int hi = NpcCouncilLean.Citizen(voter, m, ots);
                NpcTiesRich.Set(voter, petitioner, 0, 20, 15, 10, 0, 0, "citizen trust heal low");
                int lo = NpcCouncilLean.Citizen(voter, m, ots);
                if (hi > lo)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + voter.Name + "->" + petitioner.Name +
                                 " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "citizen_trust_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-festival-trust — festival Stance tips by TiesRich toward honoree.
            return okTowns + NpcFestivalTrustHeal.HealFestivalTrust(hereR, hereT);
        }
    }
}
