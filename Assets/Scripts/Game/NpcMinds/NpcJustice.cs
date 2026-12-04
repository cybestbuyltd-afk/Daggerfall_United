// NPC Minds - justice process (T5.08): report → gather witnesses/evidence → charge → hearing →
// fine or jail or clear; appeal once. Suspicion (evidence) is not the same as Guilt or town standing.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcJustice
    {
        const int JailDays = 3, FineBase = 25, HearAfter = 1, ChargeNeed = 30;

        /// <summary>Advance open cases one stage per day.</summary>
        public static void Day(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null || folk == null)
                return;
            if (ts.Cases == null)
                ts.Cases = new List<CourtCase>();
            foreach (CourtCase c in ts.Cases)
            {
                if (c == null || c.Status == "fined" || c.Status == "jailed" || c.Status == "cleared" || c.Status == "appealed")
                    continue;
                if (c.Status == "reported" && day >= c.Day + HearAfter)
                    Charge(t, ts, c, folk, day);
                else if (c.Status == "charged" && day >= c.DueDay)
                    Hearing(t, ts, c, folk, day);
            }
            ts.Cases.RemoveAll(c => c != null && (c.Status == "cleared" || c.Status == "fined" || c.Status == "appealed") && day - c.Day > 40);
            NpcSimStore.MarkDirty();
        }

        /// <summary>Someone reports a crime: opens a case with optional witnesses.</summary>
        public static CourtCase Report(TownState t, TownSim ts, NpcProfile accuser, NpcProfile accused, string charge, List<NpcProfile> witnesses, int day)
        {
            if (t == null || ts == null || accused == null || string.IsNullOrEmpty(charge))
                return null;
            if (ts.Cases == null)
                ts.Cases = new List<CourtCase>();
            if (ts.Cases.Exists(x => x != null && x.AccusedKey == accused.Key && (x.Status == "reported" || x.Status == "charged" || x.Status == "hearing")))
                return null;
            var c = new CourtCase
            {
                Id = ts.NextCaseId++, AccusedKey = accused.Key ?? "", AccusedName = accused.Name,
                AccuserKey = accuser != null ? accuser.Key : "", AccuserName = accuser != null ? accuser.Name : "the watch",
                Charge = charge, Status = "reported", Day = day, DueDay = day + HearAfter + 1, Evidence = 15
            };
            if (witnesses != null)
                foreach (NpcProfile w in witnesses)
                    if (w != null && w != accused && c.Witnesses.Count < 4)
                    {
                        c.Witnesses.Add(w.Key);
                        c.Evidence += 20;
                        NpcProfileStore.AddMemory(w, "I will speak as a witness against " + accused.Name + " for " + charge + ".");
                    }
            // Reason: Living World Investigations - the region's book of evidence; a file already held weighs on the new case.
            c.Evidence += NpcEvidence.Reported(t, c, witnesses);
            c.Evidence = Mathf.Clamp(c.Evidence, 0, 100);
            ts.Cases.Add(c);
            NpcProfileStore.AddMemory(accused, c.AccuserName + " reported me for " + charge + ".");
            if (accuser != null)
                NpcProfileStore.AddMemory(accuser, "I reported " + accused.Name + " for " + charge + ".");
            NpcWorldStore.Record(t, c.AccuserName + " reported " + accused.Name + " for " + charge + " (case " + c.Id + ").");
            NpcHandover.Dbg("H216", "justice report", "{\"id\":" + c.Id + ",\"accused\":" + NpcHandover.Q(accused.Name) +
                ",\"charge\":" + NpcHandover.Q(charge) + ",\"evidence\":" + c.Evidence + "}");
            return c;
        }

        static void Charge(TownState t, TownSim ts, CourtCase c, List<NpcProfile> folk, int day)
        {
            if (c.Evidence < ChargeNeed)
            {
                c.Status = "cleared";
                c.Guilt = false;
                NpcWorldStore.Record(t, "The watch dropped the " + c.Charge + " case against " + c.AccusedName + " for lack of evidence.");
                NpcHandover.Dbg("H216", "justice drop", "{\"id\":" + c.Id + ",\"evidence\":" + c.Evidence + "}");
                return;
            }
            c.Status = "charged";
            c.DueDay = day + 1;
            NpcProfile accused = Find(folk, c.AccusedKey);
            if (accused != null)
                NpcProfileStore.AddMemory(accused, "I have been charged with " + c.Charge + " - a hearing is set.");
            NpcWorldStore.Record(t, c.AccusedName + " was charged with " + c.Charge + " (evidence " + c.Evidence + ").");
            NpcHandover.Dbg("H216", "justice charge", "{\"id\":" + c.Id + ",\"evidence\":" + c.Evidence + "}");
        }

        static void Hearing(TownState t, TownSim ts, CourtCase c, List<NpcProfile> folk, int day)
        {
            c.Status = "hearing";
            NpcProfile accused = Find(folk, c.AccusedKey);
            // Reason: guilt needs evidence; Honesty of witnesses and accused temper the roll.
            int score = c.Evidence;
            if (accused != null)
                score -= NpcSimStore.Life(accused).Honesty / 5;
            foreach (string wk in c.Witnesses)
            {
                NpcProfile w = Find(folk, wk);
                if (w != null)
                    score += NpcSimStore.Life(w).Honesty / 10;
            }
            c.Guilt = score >= 50;
            c.Fine = FineBase + c.Evidence / 2;
            if (!c.Guilt)
            {
                c.Status = "cleared";
                if (accused != null)
                {
                    NpcProfileStore.AddMemory(accused, "The hearing cleared me of " + c.Charge + ".");
                    NpcFeelings.Feel(accused, 10, 0, 0, 0, 0, "cleared in court");
                }
                NpcWorldStore.Record(t, c.AccusedName + " was cleared of " + c.Charge + " at hearing.");
                NpcHandover.Dbg("H216", "justice clear", "{\"id\":" + c.Id + ",\"score\":" + score + "}");
                return;
            }
            if (accused == null || accused.Status == "dead")
            {
                c.Status = "cleared";
                return;
            }
            // Reason: Living World Investigations - the region's courts weigh the deed; the book closes the case as exposed.
            int weight = NpcEvidence.Guilty(t, c);
            c.Fine = c.Fine * weight / 100;
            int jail = Mathf.Max(1, JailDays * weight / 100);
            // Reason: pay fine from purse if they can; else jail. Guilt is recorded separately from standing.
            if (accused.Gold >= c.Fine)
            {
                accused.Gold -= c.Fine;
                ts.Purse += c.Fine;
                c.Status = "fined";
                NpcProfileStore.AddMemory(accused, "I was found guilty of " + c.Charge + " and fined " + c.Fine + " gold.");
                NpcWorldStore.Record(t, c.AccusedName + " was fined " + c.Fine + " gold for " + c.Charge + ".");
                NpcHandover.Dbg("H216", "justice fine", "{\"id\":" + c.Id + ",\"fine\":" + c.Fine + "}");
            }
            else
            {
                accused.Status = "jailed";
                accused.StatusUntilDay = day + jail;
                c.Status = "jailed";
                NpcProfileStore.AddMemory(accused, "I was found guilty of " + c.Charge + " and jailed for " + jail + " days.");
                NpcWorldStore.Record(t, c.AccusedName + " was jailed for " + c.Charge + ".");
                NpcHandover.Dbg("H216", "justice jail", "{\"id\":" + c.Id + ",\"until\":" + accused.StatusUntilDay + "}");
            }
            // Reason: conviction hurts local standing a little; suspicion alone did not.
            t.Standing = Mathf.Clamp(t.Standing - 1, -100, 100);
        }

        /// <summary>One appeal: if Honesty is high and evidence weak, clear a fine/jail verdict.</summary>
        public static bool Appeal(TownState t, TownSim ts, CourtCase c, List<NpcProfile> folk, int day)
        {
            if (c == null || (c.Status != "fined" && c.Status != "jailed") || c.Evidence >= 70)
                return false;
            NpcProfile accused = Find(folk, c.AccusedKey);
            if (accused == null || NpcSimStore.Life(accused).Honesty < 55)
                return false;
            c.Status = "appealed";
            c.Guilt = false;
            if (accused.Status == "jailed")
            {
                accused.Status = "home";
                accused.StatusUntilDay = -1;
            }
            NpcProfileStore.AddMemory(accused, "My appeal against the " + c.Charge + " verdict succeeded.");
            NpcWorldStore.Record(t, c.AccusedName + " won an appeal and was cleared of " + c.Charge + ".");
            NpcHandover.Dbg("H216", "justice appeal", "{\"id\":" + c.Id + "}");
            return true;
        }

        static NpcProfile Find(List<NpcProfile> folk, string key)
        {
            if (string.IsNullOrEmpty(key))
                return null;
            return folk.Find(x => x != null && x.Key == key) ?? NpcProfileStore.FindByKey(key);
        }

        /// <summary>Force report→charge→hearing in one call for verification (T5.08).</summary>
        public static string TestCase(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null || folk == null || folk.Count < 3)
                return "need townsfolk";
            NpcProfile accused = folk.Find(p => p != null && SocietySim.CanAct(p));
            NpcProfile accuser = folk.Find(p => p != null && p != accused && SocietySim.CanAct(p));
            NpcProfile wit = folk.Find(p => p != null && p != accused && p != accuser && SocietySim.CanAct(p));
            if (accused == null || accuser == null)
                return "need pair";
            accused.Gold = 5;
            var wits = new List<NpcProfile>();
            if (wit != null) wits.Add(wit);
            CourtCase c = Report(t, ts, accuser, accused, "theft", wits, day);
            if (c == null)
                return "report failed";
            c.Evidence = 70;
            Charge(t, ts, c, folk, day);
            Hearing(t, ts, c, folk, day);
            NpcSimStore.MarkDirty();
            return "case " + c.Id + " " + c.AccusedName + " " + c.Charge + " status=" + c.Status +
                   " guilt=" + NpcHandover.B(c.Guilt) + " evidence=" + c.Evidence +
                   (c.Status == "jailed" ? " until=" + (accused.StatusUntilDay) : c.Status == "fined" ? " fine=" + c.Fine : "");
        }
    }
}
