// NPC Minds - F-loan-refuse: Bonds Meet lend blocked when TiesRich.RefuseLoan.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcLoanRefuseHeal
    {
        /// <summary>Close kin + gold ready + high fear → refuse (no debt, gold unchanged).</summary>
        public static int HealLoanRefuse(string hereR, string hereT)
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
                // Reason: fear-heavy tie — RefuseLoan true; TrustBound/WouldCare alone must not force lend.
                NpcTiesRich.Set(lender, broke, 10, 20, 20, 80, 10, 5, "loan refuse heal fear");
                bool refuse = NpcTiesRich.RefuseLoan(lender, broke);
                int gL0 = lender.Gold, gB0 = broke.Gold;
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                bool lent = NpcPeerLoan.BondMeetLend(ot, lender, la, broke, lb, day, 20);
                bool debt = lb.Debts != null && lb.Debts.Count > 0;
                bool goldSame = lender.Gold == gL0 && broke.Gold == gB0;
                if (refuse && !lent && !debt && goldSame)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + lender.Name + " refused " + broke.Name;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " refuse=" + refuse + " lent=" + lent +
                             " debt=" + debt + " goldSame=" + goldSame;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "loan_refuse_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-loan-ties-rich — lend must Shift via TiesRich, not wipe to aff|trust.
            return okTowns + NpcLoanTiesHeal.HealLoanTies(hereR, hereT);
        }
    }
}
