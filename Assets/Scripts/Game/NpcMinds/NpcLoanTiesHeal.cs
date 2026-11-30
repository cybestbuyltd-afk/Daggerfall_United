// NPC Minds - F-loan-ties-rich: BondMeetLend keeps TiesRich dimensions (not 2-field wipe).
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcLoanTiesHeal
    {
        /// <summary>Trust-friendly lend → debt opens and respect/fam/oblig survive the Shift.</summary>
        public static int HealLoanTies(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            int day = NpcWorldStore.Today();
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 2)
                    continue;
                NpcProfile lender = null, broke = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile a = folk[i];
                    if (a == null || !SocietySim.CanAct(a) || a.Occupation == "child")
                        continue;
                    for (int j = 0; j < folk.Count; j++)
                    {
                        NpcProfile b = folk[j];
                        if (b == null || b == a || !NpcFamily.IsKin(a, b) || b.Occupation == "child")
                            continue;
                        if (!SocietySim.CanAct(b))
                            continue;
                        lender = a;
                        broke = b;
                        break;
                    }
                    if (lender != null)
                        break;
                }
                if (lender == null || broke == null)
                    continue;
                n++;
                LifeState la = NpcSimStore.Life(lender);
                LifeState lb = NpcSimStore.Life(broke);
                la.LastBondDay = day - 1;
                lb.LastBondDay = day - 1;
                la.Generosity = 80;
                lender.Gold = 100;
                broke.Gold = 5;
                if (lb.Debts != null) lb.Debts.Clear();
                // Reason: trust-friendly baseline — RefuseLoan false; rich dims set so wipe would fail.
                NpcTiesRich.Set(lender, broke, 40, 70, 65, 5, 55, 40, "loan ties heal baseline");
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                bool lent = NpcPeerLoan.BondMeetLend(ot, lender, la, broke, lb, day, 20);
                int aff, trust, respect, fear, fam, oblig;
                NpcTiesRich.Get(lender, broke, out aff, out trust, out respect, out fear, out fam, out oblig);
                bool debt = lb.Debts != null && lb.Debts.Count > 0;
                // Reason: respect/fam/oblig must still be rich after lend (not collapsed to 2-field defaults).
                bool richKept = respect >= 60 && fam >= 50 && oblig >= 35 && trust >= 70;
                if (lent && debt && richKept)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + lender.Name + " lent " + broke.Name +
                                 " r=" + respect + " f=" + fam + " o=" + oblig;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " lent=" + lent + " debt=" + debt +
                             " r=" + respect + " f=" + fam + " o=" + oblig + " t=" + trust;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "loan_ties_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-bonds-ties-rich — Bonds Feed/Gift must keep rich dims too.
            return okTowns + NpcBondsTiesHeal.HealBondsTies(hereR, hereT);
        }
    }
}
