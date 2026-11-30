// NPC Minds - disputes (T5.09): open peer debts and breached contracts are mediated by a councillor or
// healer most of the time; only stubborn cases escalate to quarrel or court.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcDispute
    {
        /// <summary>Each day: try to settle one debt miss and one breached contract without a fight.</summary>
        public static void Day(TownState t, TownSim ts, List<NpcProfile> folk, int day, System.Random rng)
        {
            if (t == null || folk == null || rng == null)
                return;
            MediateDebt(t, folk, day, rng);
            MediateContract(t, ts, folk, day, rng);
        }

        static void MediateDebt(TownState t, List<NpcProfile> folk, int day, System.Random rng)
        {
            foreach (NpcProfile borrower in folk)
            {
                if (borrower == null || !SocietySim.CanAct(borrower))
                    continue;
                LifeState l = NpcSimStore.Life(borrower);
                if (l.Debts == null || l.Debts.Count == 0)
                    continue;
                for (int i = 0; i < l.Debts.Count; i++)
                {
                    string row = l.Debts[i];
                    if (string.IsNullOrEmpty(row))
                        continue;
                    string[] p = row.Split('|');
                    if (p.Length < 4)
                        continue;
                    int owed, due, missed;
                    if (!int.TryParse(p[p.Length - 3], out owed) || !int.TryParse(p[p.Length - 2], out due) ||
                        !int.TryParse(p[p.Length - 1], out missed))
                        continue;
                    if (missed < 1 || day < due)
                        continue;
                    string lenderKey = string.Join("|", p, 0, p.Length - 3);
                    NpcProfile lender = folk.Find(x => x.Key == lenderKey) ?? NpcProfileStore.FindByKey(lenderKey);
                    if (lender == null || !SocietySim.CanAct(lender))
                        continue;
                    NpcProfile mediator = PickMediator(folk, borrower, lender);
                    // Reason: F-dispute-mediate — settle only when both parties respect the mediator.
                    if (mediator == null || !NpcTiesRich.AcceptMediation(mediator, borrower, lender, rng))
                        continue;
                    int settle = Mathf.Min(owed, Mathf.Max(borrower.Gold, owed / 2));
                    if (borrower.Gold >= settle && settle > 0)
                    {
                        borrower.Gold -= settle;
                        lender.Gold += settle;
                        owed -= settle;
                    }
                    if (owed <= 0)
                    {
                        l.Debts.RemoveAt(i);
                        NpcProfileStore.AddMemory(borrower, mediator.Name + " mediated my debt to " + lender.Name + " - paid in full.");
                        NpcProfileStore.AddMemory(lender, mediator.Name + " mediated; " + borrower.Name + " repaid me.");
                        NpcTiesRich.Shift(lender, borrower, 2, 3, 1, 0, 0, 1, "mediated repayment");
                        NpcWorldStore.Record(t, mediator.Name + " settled the debt between " + borrower.Name + " and " + lender.Name + ".");
                        NpcHandover.Dbg("H217", "dispute debt settle", "{\"who\":" + NpcHandover.Q(borrower.Name) +
                            ",\"lender\":" + NpcHandover.Q(lender.Name) + ",\"mediator\":" + NpcHandover.Q(mediator.Name) + "}");
                    }
                    else
                    {
                        l.Debts[i] = lenderKey + "|" + owed + "|" + (day + 7) + "|0";
                        NpcWorldStore.AddEvent(t, mediator.Name + " eased the debt of " + borrower.Name + " to " + lender.Name + ".");
                        NpcHandover.Dbg("H217", "dispute debt ease", "{\"who\":" + NpcHandover.Q(borrower.Name) +
                            ",\"left\":" + owed + ",\"mediator\":" + NpcHandover.Q(mediator.Name) + "}");
                    }
                    return;
                }
            }
        }

        static void MediateContract(TownState t, TownSim ts, List<NpcProfile> folk, int day, System.Random rng)
        {
            if (ts == null || ts.Contracts == null)
                return;
            foreach (Deal d in ts.Contracts)
            {
                if (d == null || d.Status != "breached")
                    continue;
                NpcProfile a = folk.Find(x => x.Key == d.FromKey) ?? NpcProfileStore.FindByKey(d.FromKey);
                NpcProfile b = folk.Find(x => x.Key == d.ToKey) ?? NpcProfileStore.FindByKey(d.ToKey);
                if (a == null || b == null)
                    continue;
                NpcProfile mediator = PickMediator(folk, a, b);
                if (mediator == null)
                    continue;
                // Reason: F-dispute-mediate / F-dispute-escalate — ties tip mediate vs quarrel.
                if (NpcTiesRich.AcceptMediation(mediator, a, b, rng))
                    ForceSettleContract(t, d, a, b, mediator);
                else if (NpcTiesRich.AcceptEscalate(a, b, rng))
                {
                    NpcBonds.Quarrel(t, a, b, day, "a broken " + d.Kind + " agreement");
                    NpcHandover.Dbg("H217", "dispute escalate", "{\"kind\":" + NpcHandover.Q(d.Kind) +
                        ",\"a\":" + NpcHandover.Q(a.Name) + ",\"b\":" + NpcHandover.Q(b.Name) + "}");
                }
                return;
            }
        }

        /// <summary>Chord/force path: mark breached deal done and remember the mediator.</summary>
        public static void ForceSettleContract(TownState t, Deal d, NpcProfile a, NpcProfile b, NpcProfile mediator)
        {
            if (d == null || a == null || b == null || mediator == null)
                return;
            d.Status = "done";
            NpcProfileStore.AddMemory(a, mediator.Name + " mediated our " + d.Kind + " dispute with " + b.Name + ".");
            NpcProfileStore.AddMemory(b, mediator.Name + " mediated our " + d.Kind + " dispute with " + a.Name + ".");
            NpcTiesRich.Shift(a, b, 3, 2, 1, 0, 0, 1, "mediated contract");
            NpcTiesRich.Shift(b, a, 3, 2, 1, 0, 0, 1, "mediated contract");
            NpcWorldStore.Record(t, mediator.Name + " settled a " + d.Kind + " dispute between " + a.Name + " and " + b.Name + ".");
            NpcHandover.Dbg("H217", "dispute contract settle", "{\"kind\":" + NpcHandover.Q(d.Kind) +
                ",\"a\":" + NpcHandover.Q(a.Name) + ",\"b\":" + NpcHandover.Q(b.Name) +
                ",\"mediator\":" + NpcHandover.Q(mediator.Name) + "}");
        }

        static NpcProfile PickMediator(List<NpcProfile> folk, NpcProfile a, NpcProfile b)
        {
            NpcProfile best = null;
            int bestScore = -1;
            TownSim ts = NpcSimStore.Town(a.Region, a.Town);
            if (ts != null && ts.Council != null)
                foreach (string key in ts.Council)
                {
                    NpcProfile c = folk.Find(x => x != null && x.Key == key);
                    if (c == null || c == a || c == b || !SocietySim.CanAct(c))
                        continue;
                    int sc = NpcTiesRich.MediateScore(c, a, b);
                    if (sc > bestScore)
                    {
                        bestScore = sc;
                        best = c;
                    }
                }
            if (best != null)
                return best;
            foreach (NpcProfile x in folk)
            {
                if (x == null || x == a || x == b || !SocietySim.CanAct(x))
                    continue;
                if (!NpcRemedy.IsHealer(x) && x.Occupation != "merchant" && x.Occupation != "priest")
                    continue;
                int sc = NpcTiesRich.MediateScore(x, a, b);
                if (sc > bestScore)
                {
                    bestScore = sc;
                    best = x;
                }
            }
            return best;
        }

        /// <summary>Force a mediated debt settle for verification (T5.09).</summary>
        public static string TestMediate(TownState t, List<NpcProfile> folk, int day)
        {
            if (t == null || folk == null || folk.Count < 3)
                return "need folk";
            NpcProfile borrower = folk.Find(p => p != null && SocietySim.CanAct(p));
            NpcProfile lender = folk.Find(p => p != null && p != borrower && SocietySim.CanAct(p));
            if (borrower == null || lender == null)
                return "need pair";
            borrower.Gold = Mathf.Max(borrower.Gold, 30);
            NpcPeerLoan.Open(borrower, lender, 20, day - 10);
            LifeState l = NpcSimStore.Life(borrower);
            if (l.Debts != null && l.Debts.Count > 0)
            {
                string[] p = l.Debts[0].Split('|');
                if (p.Length >= 4)
                    l.Debts[0] = string.Join("|", p, 0, p.Length - 3) + "|20|" + day + "|1";
            }
            var rng = new System.Random(1);
            MediateDebt(t, folk, day, rng);
            NpcSimStore.MarkDirty();
            return borrower.Name + " vs " + lender.Name + " debts=" + (l.Debts != null ? l.Debts.Count : 0) +
                   " gold=" + borrower.Gold + "/" + lender.Gold;
        }
    }
}
