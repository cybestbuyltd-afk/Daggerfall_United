// NPC Minds - F-reliable-loan: asker Life.Reliable tips RefuseLoan.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcReliableLoanHeal
    {
        /// <summary>Same middling ties: low Reliable refuses, high Reliable lends.</summary>
        public static int HealReliableLoan(string hereR, string hereT)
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
                NpcProfile lender = null, asker = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile a = folk[i];
                    if (a == null || !SocietySim.CanAct(a) || a.Occupation == "child")
                        continue;
                    for (int j = 0; j < folk.Count; j++)
                    {
                        NpcProfile b = folk[j];
                        if (b == null || b == a || b.Occupation == "child" || !SocietySim.CanAct(b))
                            continue;
                        lender = a;
                        asker = b;
                        break;
                    }
                    if (lender != null)
                        break;
                }
                if (lender == null || asker == null)
                    continue;
                n++;
                // Reason: base score ~44 at Reli=50 — low Reli tips under 35, high stays above.
                NpcTiesRich.Set(lender, asker, 20, 45, 50, 5, 20, 20, "reliable loan heal ties");
                LifeState lb = NpcSimStore.Life(asker);
                lb.Reliable = 10;
                bool refuseLow = NpcTiesRich.RefuseLoan(lender, asker);
                lb.Reliable = 80;
                bool refuseHigh = NpcTiesRich.RefuseLoan(lender, asker);
                if (refuseLow && !refuseHigh)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + lender.Name + " vs " + asker.Name +
                                 " lowRefuse highLend";
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " refuseLow=" + refuseLow + " refuseHigh=" + refuseHigh;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "reliable_loan_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-family-ties-rich — FamilyLife Care must keep rich dims.
            return okTowns + NpcFamilyTiesHeal.HealFamilyTies(hereR, hereT);
        }
    }
}
