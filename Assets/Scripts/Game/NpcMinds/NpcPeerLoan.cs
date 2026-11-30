// NPC Minds - peer loans (T5.03): person-to-person lend has a due day, repay from the purse, miss, then default
// and a real quarrel. Rows live on the borrower's LifeState.Debts as "lenderKey|owed|dueDay|missed".
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcPeerLoan
    {
        const int DueInDays = 7, MaxMiss = 2;

        /// <summary>Record that borrower owes lender amount, due in a week.</summary>
        public static void Open(NpcProfile borrower, NpcProfile lender, int amount, int day)
        {
            if (borrower == null || lender == null || amount <= 0)
                return;
            LifeState l = NpcSimStore.Life(borrower);
            if (l.Debts == null)
                l.Debts = new List<string>();
            string key = lender.Key ?? "";
            l.Debts.RemoveAll(r => r != null && r.StartsWith(key + "|"));
            l.Debts.Add(key + "|" + amount + "|" + (day + DueInDays) + "|0");
            while (l.Debts.Count > 6)
                l.Debts.RemoveAt(0);
            NpcHandover.Dbg("H211", "peer loan open", "{\"borrower\":" + NpcHandover.Q(borrower.Name) +
                ",\"lender\":" + NpcHandover.Q(lender.Name) + ",\"owed\":" + amount + ",\"due\":" + (day + DueInDays) + "}");
        }

        /// <summary>Bonds Meet lend: RefuseLoan blocks coin; else transfer + debt + ties.</summary>
        public static bool BondMeetLend(TownState t, NpcProfile a, LifeState la, NpcProfile b, LifeState lb,
            int day, int amount)
        {
            if (a == null || b == null || la == null || lb == null || amount <= 0)
                return false;
            la.LastBondDay = day;
            lb.LastBondDay = day;
            NpcSimStore.MarkDirty();
            // Reason: F-loan-refuse — high fear / low trust must stop the lend before gold moves.
            if (NpcTiesRich.RefuseLoan(a, b))
            {
                NpcProfileStore.AddMemory(a, "I refused to lend " + b.Name + " coin.");
                NpcProfileStore.AddMemory(b, a.Name + " refused to lend me coin.");
                if (t != null)
                    NpcWorldStore.Record(t, a.Name + " refused to lend " + b.Name + " coin.");
                NpcHandover.Dbg("H211", "peer loan refuse", "{\"lender\":" + NpcHandover.Q(a.Name) +
                    ",\"borrower\":" + NpcHandover.Q(b.Name) + "}");
                return false;
            }
            a.Gold -= amount;
            b.Gold += amount;
            NpcProfileStore.AddMemory(b, a.Name + " lent me " + amount + " gold when I was broke. I owe them.");
            NpcProfileStore.AddMemory(a, "I lent " + b.Name + " " + amount + " gold. They owe me.");
            NpcProfileStore.SetRelation(b, "debtor", a.Name);
            Open(b, a, amount, day);
            if (t != null)
                NpcWorldStore.Record(t, a.Name + " lent " + b.Name + " " + amount + " gold.");
            // Reason: F-loan-ties-rich — NpcTies.Shift would drop respect/fear/fam/oblig to defaults.
            NpcTiesRich.Shift(b, a, 10, 12, 2, 0, 1, 2, "they lent me coin");
            NpcTiesRich.Shift(a, b, 4, 2, 1, 0, 1, 1, "I lent them coin");
            NpcHandover.Dbg("H211", "peer loan lend", "{\"lender\":" + NpcHandover.Q(a.Name) +
                ",\"borrower\":" + NpcHandover.Q(b.Name) + ",\"amt\":" + amount + "}");
            return true;
        }

        /// <summary>Each due loan: pay what they can, or miss; two misses default into a quarrel.</summary>
        public static void Day(TownState t, List<NpcProfile> folk, int day)
        {
            if (t == null || folk == null)
                return;
            foreach (NpcProfile p in folk)
            {
                // Reason: F-peerloan-remote - remotes are Status=moved; CanAct blocked repay/default forever.
                if (p == null || p.Status == "dead" || p.Status == "exiled")
                    continue;
                LifeState l = NpcSimStore.Life(p);
                if (l.Debts == null || l.Debts.Count == 0)
                    continue;
                var keep = new List<string>();
                foreach (string row in l.Debts)
                {
                    string next = TickOne(t, p, l, row, day, folk);
                    if (next != null)
                        keep.Add(next);
                }
                l.Debts = keep;
            }
        }

        static string TickOne(TownState t, NpcProfile borrower, LifeState lb, string row, int day, List<NpcProfile> folk)
        {
            if (string.IsNullOrEmpty(row))
                return null;
            string[] p = row.Split('|');
            if (p.Length < 4)
                return row;
            int owed, due, missed;
            if (!int.TryParse(p[p.Length - 3], out owed) || !int.TryParse(p[p.Length - 2], out due) ||
                !int.TryParse(p[p.Length - 1], out missed))
                return null;
            // Reason: keys contain '|'; owed/due/missed are always the last three fields.
            string lenderKey = string.Join("|", p, 0, p.Length - 3);
            if (day < due)
                return lenderKey + "|" + owed + "|" + due + "|" + missed;
            NpcProfile lender = folk.Find(x => x.Key == lenderKey) ?? NpcProfileStore.FindByKey(lenderKey);
            if (lender == null || lender.Status == "dead")
                return null;
            int pay = Mathf.Min(owed, borrower.Gold);
            // Reason: F-repay-oblig — having coin is not enough; obligation/trust decide if they hand it over.
            if (pay > 0 && NpcTiesRich.WillRepay(borrower, lender))
            {
                borrower.Gold -= pay;
                lender.Gold += pay;
                owed -= pay;
                NpcProfileStore.AddMemory(borrower, "I repaid " + pay + " gold to " + lender.Name + ".");
                NpcProfileStore.AddMemory(lender, borrower.Name + " repaid me " + pay + " gold.");
                // Reason: F-loan-ties-rich — keep rich dimensions when repayment nudges trust.
                NpcTiesRich.Shift(lender, borrower, 4, 6, 1, 0, 0, 0, "they repaid me");
                NpcTiesRich.Shift(borrower, lender, 2, 3, 1, 0, 0, 0, "I repaid them");
                NpcHandover.Dbg("H211", "peer loan repay", "{\"borrower\":" + NpcHandover.Q(borrower.Name) +
                    ",\"lender\":" + NpcHandover.Q(lender.Name) + ",\"paid\":" + pay + ",\"left\":" + owed + "}");
                if (owed <= 0)
                {
                    ClearDebtor(borrower, lender);
                    NpcWorldStore.Record(t, borrower.Name + " repaid " + lender.Name + " in full.");
                    return null;
                }
                return lenderKey + "|" + owed + "|" + (day + DueInDays) + "|0";
            }
            missed++;
            if (pay > 0)
            {
                NpcProfileStore.AddMemory(lender, borrower.Name + " kept coin instead of paying the " + owed + " gold they owe me.");
                NpcProfileStore.AddMemory(borrower, "I chose not to repay " + lender.Name + " today.");
            }
            else
            {
                NpcProfileStore.AddMemory(lender, borrower.Name + " missed a payment on the " + owed + " gold they owe me.");
                NpcProfileStore.AddMemory(borrower, "I could not repay " + lender.Name + " today.");
            }
            NpcHandover.Dbg("H211", "peer loan miss", "{\"borrower\":" + NpcHandover.Q(borrower.Name) +
                ",\"lender\":" + NpcHandover.Q(lender.Name) + ",\"owed\":" + owed + ",\"missed\":" + missed + "}");
            if (missed < MaxMiss)
                return lenderKey + "|" + owed + "|" + (day + DueInDays) + "|" + missed;
            // Reason: default - coin stays with the borrower; trust and kinship break into a quarrel.
            ClearDebtor(borrower, lender);
            lb.Reliable = Mathf.Max(0, lb.Reliable - 15);
            // Reason: F-loan-ties-rich — default must cut trust without wiping respect/fear/fam/oblig.
            NpcTiesRich.Shift(lender, borrower, -20, -25, -5, 5, 0, -10, "they defaulted on a loan");
            NpcTiesRich.Shift(borrower, lender, -8, -10, -2, 0, 0, -5, "I defaulted on their loan");
            NpcBonds.Quarrel(t, lender, borrower, day, "an unpaid loan of " + owed + " gold");
            NpcWorldStore.Record(t, borrower.Name + " defaulted on " + owed + " gold owed to " + lender.Name + ".");
            NpcHandover.Dbg("H211", "peer loan default", "{\"borrower\":" + NpcHandover.Q(borrower.Name) +
                ",\"lender\":" + NpcHandover.Q(lender.Name) + ",\"owed\":" + owed + "}");
            return null;
        }

        static void ClearDebtor(NpcProfile borrower, NpcProfile lender)
        {
            if (borrower.Relations == null)
                return;
            string want = "debtor: " + lender.Name;
            borrower.Relations.RemoveAll(r =>
                r != null && string.Equals(r, want, System.StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>F-peerloan-remote: open a due loan in each remote town and tick repay/default.</summary>
        public static int HealLoanTowns(string hereR, string hereT)
        {
            int n = 0, settled = 0;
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
                NpcProfile lender = folk.Find(a => a != null && a.Status != "dead" && a.Status != "exiled" &&
                    a.Occupation != "child" && a.Gold >= 30);
                NpcProfile borrower = folk.Find(b => b != null && b != lender && b.Status != "dead" &&
                    b.Status != "exiled" && b.Occupation != "child");
                if (lender == null || borrower == null)
                    continue;
                n++;
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                int goldL0 = lender.Gold, goldB0 = borrower.Gold;
                Open(borrower, lender, 20, day - DueInDays);
                Day(ot, folk, day);
                LifeState lb = NpcSimStore.Life(borrower);
                bool done = lb.Debts == null || lb.Debts.Count == 0 || lender.Gold != goldL0 ||
                            borrower.Gold != goldB0;
                if (done)
                {
                    settled++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + borrower.Name + "->" + lender.Name +
                                 " L=" + goldL0 + "->" + lender.Gold;
                }
            }
            if (settled > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "peerloan_remote_test.txt"),
                    "towns=" + n + " settled=" + settled + " sample=" + sample + " ok=" + (settled > 0));
            }
            catch { }
            return settled;
        }

        /// <summary>Force a due peer loan for verification (T5.03).</summary>
        public static string TestDue(TownState t, List<NpcProfile> folk, int day)
        {
            foreach (NpcProfile p in folk)
            {
                LifeState l = NpcSimStore.Life(p);
                if (l.Debts == null || l.Debts.Count == 0)
                    continue;
                string row = l.Debts[0];
                string[] parts = row.Split('|');
                if (parts.Length < 4)
                    continue;
                int owed;
                int.TryParse(parts[parts.Length - 3], out owed);
                string key = string.Join("|", parts, 0, parts.Length - 3);
                l.Debts[0] = key + "|" + owed + "|" + day + "|0";
                Day(t, folk, day);
                return "due tick on " + p.Name + " owed " + owed;
            }
            // Reason: no open peer loan - open one between two locals then tick it due.
            if (folk.Count < 2)
                return "no folk";
            NpcProfile lender = null, borrower = null;
            foreach (NpcProfile a in folk)
            {
                if (!SocietySim.CanAct(a) || a.Gold < 30)
                    continue;
                foreach (NpcProfile b in folk)
                {
                    if (b == a || !SocietySim.CanAct(b))
                        continue;
                    lender = a;
                    borrower = b;
                    break;
                }
                if (lender != null)
                    break;
            }
            if (lender == null || borrower == null)
                return "no pair";
            int amt = 20;
            lender.Gold -= amt;
            borrower.Gold += amt;
            Open(borrower, lender, amt, day - DueInDays);
            Day(t, folk, day);
            NpcProfileStore.MarkDirty();
            return "opened+due " + borrower.Name + " owes " + lender.Name;
        }
    }
}
