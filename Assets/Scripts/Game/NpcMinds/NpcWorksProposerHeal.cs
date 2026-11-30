// NPC Minds - F-works-proposer: works Stance tipped by TiesRich toward proposer.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcWorksProposerHeal
    {
        /// <summary>Same voter/proposer: high respect Stance &gt; low respect Stance.</summary>
        public static int HealWorksProposer(string hereR, string hereT)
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
                NpcProfile voter = null, proposer = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child")
                        continue;
                    if (voter == null) { voter = x; continue; }
                    proposer = x;
                    break;
                }
                if (voter == null || proposer == null || voter.Key == proposer.Key)
                    continue;
                if (NpcSimStore.Life(voter) == null)
                    continue;
                n++;
                CouncilMotion m = new CouncilMotion();
                m.Kind = "works";
                m.Target = NpcPublicWorks.Road;
                m.ByKey = proposer.Key;
                m.ByName = proposer.Name;
                m.Cost = 40;
                m.Text = "pave the road";
                m.Why = "bandits";
                NpcTiesRich.Set(voter, proposer, 20, 70, 80, 0, 10, 5, "works proposer heal high");
                int hi = NpcPublicWorks.Stance(voter, m, ots);
                NpcTiesRich.Set(voter, proposer, 0, 20, 15, 10, 0, 0, "works proposer heal low");
                int lo = NpcPublicWorks.Stance(voter, m, ots);
                if (hi > lo)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + voter.Name + "->" + proposer.Name +
                                 " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "works_proposer_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-citizen-trust — citizen Stance tips by TiesRich toward petitioner.
            return okTowns + NpcCitizenTrustHeal.HealCitizenTrust(hereR, hereT);
        }
    }
}
