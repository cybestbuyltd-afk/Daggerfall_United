// NPC Minds - F-tax-trust: tax Stance tipped by TiesRich toward proposer.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcTaxTrustHeal
    {
        /// <summary>Same voter/proposer: high respect lean &gt; low respect lean.</summary>
        public static int HealTaxTrust(string hereR, string hereT)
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
                n++;
                CouncilMotion m = new CouncilMotion();
                m.Kind = "tax";
                m.ByKey = proposer.Key;
                m.ByName = proposer.Name;
                m.Target = (ots.TaxPercent + 2).ToString();
                m.Why = "fill the purse";
                NpcTiesRich.Set(voter, proposer, 20, 70, 80, 0, 10, 5, "tax trust heal high");
                int hi = NpcCouncilLean.Tax(voter, m, ots);
                NpcTiesRich.Set(voter, proposer, 0, 20, 15, 10, 0, 0, "tax trust heal low");
                int lo = NpcCouncilLean.Tax(voter, m, ots);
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
                File.WriteAllText(Path.Combine(dir, "tax_trust_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-migrate-ties — PickDest tips by TiesRich to folk already living there.
            return okTowns + NpcMigrateTiesHeal.HealMigrateTies(hereR, hereT);
        }
    }
}
