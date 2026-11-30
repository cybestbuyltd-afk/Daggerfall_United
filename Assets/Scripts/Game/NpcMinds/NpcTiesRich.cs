// NPC Minds - F-person-ties / D18: respect/fear/familiarity/obligation on Ties (save-compatible).
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcTiesRich
    {
        /// <summary>Read full tie; old aff|trust rows get default respect=50 fear=0 fam=0 oblig=0.</summary>
        public static void Get(NpcProfile from, NpcProfile to,
            out int affinity, out int trust, out int respect, out int fear, out int familiarity, out int obligation)
        {
            affinity = 0;
            trust = 50;
            respect = 50;
            fear = 0;
            familiarity = 0;
            obligation = 0;
            if (from == null || to == null)
                return;
            LifeState l = NpcSimStore.Life(from);
            if (l.Ties == null)
                return;
            string row = FindRow(l.Ties, from.Key, to.Key);
            if (row == null)
                return;
            Parse(row, out affinity, out trust, out respect, out fear, out familiarity, out obligation);
        }

        /// <summary>Write full tie; preserves packing of same-town keys.</summary>
        public static void Set(NpcProfile from, NpcProfile to,
            int affinity, int trust, int respect, int fear, int familiarity, int obligation, string why)
        {
            if (from == null || to == null || from.Key == to.Key)
                return;
            LifeState l = NpcSimStore.Life(from);
            if (l.Ties == null)
                l.Ties = new List<string>();
            affinity = Mathf.Clamp(affinity, -100, 100);
            trust = Mathf.Clamp(trust, 0, 100);
            respect = Mathf.Clamp(respect, 0, 100);
            fear = Mathf.Clamp(fear, 0, 100);
            familiarity = Mathf.Clamp(familiarity, 0, 100);
            obligation = Mathf.Clamp(obligation, 0, 100);
            RemoveRow(l.Ties, from.Key, to.Key);
            l.Ties.Add(Pack(from.Key, to.Key) + "|" + affinity + "|" + trust + "|" + respect + "|" +
                       fear + "|" + familiarity + "|" + obligation);
            while (l.Ties.Count > 8)
                l.Ties.RemoveAt(0);
            NpcHandover.Dbg("H280", "tie rich", "{\"from\":" + NpcHandover.Q(from.Name) +
                ",\"to\":" + NpcHandover.Q(to.Name) + ",\"oblig\":" + obligation + ",\"fear\":" + fear +
                ",\"why\":" + NpcHandover.Q(NpcProfileStore.Clip(why ?? "", 60)) + "}");
        }

        /// <summary>Nudge rich dimensions (and optionally aff/trust).</summary>
        public static void Shift(NpcProfile from, NpcProfile to,
            int dAff, int dTrust, int dRespect, int dFear, int dFam, int dOblig, string why)
        {
            int aff, trust, respect, fear, fam, oblig;
            Get(from, to, out aff, out trust, out respect, out fear, out fam, out oblig);
            Set(from, to, aff + dAff, trust + dTrust, respect + dRespect, fear + dFear,
                fam + dFam, oblig + dOblig, why);
        }

        /// <summary>Will they step up for this person's crisis (care / ask neighbour)?</summary>
        public static bool WouldCare(NpcProfile from, NpcProfile hurt)
        {
            if (from == null || hurt == null)
                return false;
            int aff, trust, respect, fear, fam, oblig;
            Get(from, hurt, out aff, out trust, out respect, out fear, out fam, out oblig);
            int score = oblig + respect / 2 + fam / 2 + aff / 2 + trust / 4 - fear;
            return score >= 40;
        }

        /// <summary>True when obligation alone is strong enough to force a care attempt.</summary>
        public static bool DutyBound(NpcProfile from, NpcProfile hurt)
        {
            if (from == null || hurt == null)
                return false;
            int aff, trust, respect, fear, fam, oblig;
            Get(from, hurt, out aff, out trust, out respect, out fear, out fam, out oblig);
            return oblig >= 70;
        }

        /// <summary>True when fear alone is strong enough to block a care attempt.</summary>
        public static bool FearBound(NpcProfile from, NpcProfile hurt)
        {
            if (from == null || hurt == null)
                return false;
            int aff, trust, respect, fear, fam, oblig;
            Get(from, hurt, out aff, out trust, out respect, out fear, out fam, out oblig);
            return fear >= 70;
        }

        /// <summary>True when respect alone is strong enough to force a care attempt.</summary>
        public static bool RespectBound(NpcProfile from, NpcProfile hurt)
        {
            if (from == null || hurt == null)
                return false;
            int aff, trust, respect, fear, fam, oblig;
            Get(from, hurt, out aff, out trust, out respect, out fear, out fam, out oblig);
            return respect >= 70;
        }

        /// <summary>True when family closeness alone is strong enough to force a care attempt.</summary>
        public static bool FamBound(NpcProfile from, NpcProfile hurt)
        {
            if (from == null || hurt == null)
                return false;
            int aff, trust, respect, fear, fam, oblig;
            Get(from, hurt, out aff, out trust, out respect, out fear, out fam, out oblig);
            return fam >= 70;
        }

        /// <summary>True when trust alone is strong enough to force a care attempt.</summary>
        public static bool TrustBound(NpcProfile from, NpcProfile hurt)
        {
            if (from == null || hurt == null)
                return false;
            int aff, trust, respect, fear, fam, oblig;
            Get(from, hurt, out aff, out trust, out respect, out fear, out fam, out oblig);
            return trust >= 70;
        }

        /// <summary>True when affinity alone is strong enough to force a care attempt.</summary>
        public static bool AffBound(NpcProfile from, NpcProfile hurt)
        {
            if (from == null || hurt == null)
                return false;
            int aff, trust, respect, fear, fam, oblig;
            Get(from, hurt, out aff, out trust, out respect, out fear, out fam, out oblig);
            return aff >= 70;
        }

        /// <summary>Any positive tie that should open care Need / ask_help under Private.</summary>
        public static bool AskCareBound(NpcProfile from, NpcProfile hurt)
        {
            return DutyBound(from, hurt) || RespectBound(from, hurt) || FamBound(from, hurt) ||
                   TrustBound(from, hurt) || AffBound(from, hurt);
        }

        /// <summary>Refuse a peer loan when fear/low-trust dominate; asker Reliable tips the score.</summary>
        public static bool RefuseLoan(NpcProfile lender, NpcProfile asker)
        {
            if (lender == null || asker == null)
                return true;
            int aff, trust, respect, fear, fam, oblig;
            Get(lender, asker, out aff, out trust, out respect, out fear, out fam, out oblig);
            // Reason: CONNECT §23 — remembered reliability changes who gets coin (default 50 is neutral).
            int askReli = NpcSimStore.Life(asker).Reliable;
            if (askReli <= 0)
                askReli = 50;
            int score = trust + oblig / 2 + aff / 2 - fear - (100 - respect) / 3 + (askReli - 50) / 2;
            return score < 35;
        }

        /// <summary>How willing both parties are to accept this mediator (CONNECT §24).</summary>
        public static int MediateScore(NpcProfile mediator, NpcProfile a, NpcProfile b)
        {
            if (mediator == null || a == null || b == null)
                return 0;
            int aAff, aTrust, aRespect, aFear, aFam, aOblig;
            int bAff, bTrust, bRespect, bFear, bFam, bOblig;
            Get(a, mediator, out aAff, out aTrust, out aRespect, out aFear, out aFam, out aOblig);
            Get(b, mediator, out bAff, out bTrust, out bRespect, out bFear, out bFam, out bOblig);
            // Reason: respect for the mediator + trust that they are fair; fear of them still helps compliance.
            return (aRespect + bRespect) / 2 + (aTrust + bTrust) / 4 + (aFear + bFear) / 8;
        }

        /// <summary>True when both parties respect the mediator enough to settle without a fight.</summary>
        public static bool WillMediate(NpcProfile mediator, NpcProfile a, NpcProfile b)
        {
            return MediateScore(mediator, a, b) >= 55;
        }

        /// <summary>Stochastic accept using MediateScore (defaults near old 0.7 when ties are middling).</summary>
        public static bool AcceptMediation(NpcProfile mediator, NpcProfile a, NpcProfile b, System.Random rng)
        {
            int score = MediateScore(mediator, a, b);
            // Reason: score 30→~0.25, 55→~0.56, 70→~0.75, 90→~1.0 — ties steer justice.
            double odds = (double)Mathf.Clamp(score - 10, 5, 90) / 100.0;
            if (rng == null)
                return score >= 55;
            return rng.NextDouble() < odds;
        }

        /// <summary>How ready two parties are to quarrel after failed mediation (CONNECT §24).</summary>
        public static int EscalateScore(NpcProfile a, NpcProfile b)
        {
            if (a == null || b == null)
                return 0;
            int aAff, aTrust, aRespect, aFear, aFam, aOblig;
            int bAff, bTrust, bRespect, bFear, bFam, bOblig;
            Get(a, b, out aAff, out aTrust, out aRespect, out aFear, out aFam, out aOblig);
            Get(b, a, out bAff, out bTrust, out bRespect, out bFear, out bFam, out bOblig);
            // Reason: mutual distrust + fear push to quarrel; affinity cools it.
            return (100 - aTrust) / 2 + (100 - bTrust) / 2 + (aFear + bFear) / 2 - (aAff + bAff) / 4;
        }

        /// <summary>True when low trust / high fear make a quarrel likely after failed mediate.</summary>
        public static bool WillEscalate(NpcProfile a, NpcProfile b)
        {
            return EscalateScore(a, b) >= 55;
        }

        /// <summary>Stochastic escalate (middling ties near old 0.25).</summary>
        public static bool AcceptEscalate(NpcProfile a, NpcProfile b, System.Random rng)
        {
            int score = EscalateScore(a, b);
            // Reason: score 30→~0.15, 55→~0.40, 80→~0.65 — distrust steers fights.
            double odds = (double)Mathf.Clamp(score - 15, 5, 85) / 100.0;
            if (rng == null)
                return score >= 55;
            return rng.NextDouble() < odds;
        }

        /// <summary>True when obligation/trust make the borrower hand coin over when they can.</summary>
        public static bool WillRepay(NpcProfile borrower, NpcProfile lender)
        {
            if (borrower == null || lender == null)
                return false;
            int aff, trust, respect, fear, fam, oblig;
            Get(borrower, lender, out aff, out trust, out respect, out fear, out fam, out oblig);
            // Reason: F-repay-oblig — CONNECT §23; duty to the lender beats keeping spare gold.
            int score = oblig + trust / 2 + respect / 3 + fam / 3 + aff / 4 - fear / 2;
            return score >= 40;
        }

        /// <summary>True when affinity/trust make a gift feel right (beyond Generosity alone).</summary>
        public static bool WillGift(NpcProfile from, NpcProfile to)
        {
            if (from == null || to == null)
                return false;
            int aff, trust, respect, fear, fam, oblig;
            Get(from, to, out aff, out trust, out respect, out fear, out fam, out oblig);
            // Reason: F-gift-aff — warm ties tip giving; fear blocks it.
            int score = aff + trust / 2 + fam / 2 + oblig / 3 - fear;
            return score >= 35;
        }

        /// <summary>True when the teller trusts the listener enough to pass a lesson or know-how.</summary>
        public static bool WillShareTale(NpcProfile teller, NpcProfile listener)
        {
            if (teller == null || listener == null)
                return false;
            int aff, trust, respect, fear, fam, oblig;
            Get(teller, listener, out aff, out trust, out respect, out fear, out fam, out oblig);
            // Reason: F-tale-trust — private know-how stays with people you trust.
            int score = trust + aff / 2 + fam / 3 - fear;
            return score >= 40;
        }

        /// <summary>True when the buyer trusts the seller enough to hand over coin.</summary>
        public static bool WillBuy(NpcProfile buyer, NpcProfile seller)
        {
            if (buyer == null || seller == null)
                return false;
            int aff, trust, respect, fear, fam, oblig;
            Get(buyer, seller, out aff, out trust, out respect, out fear, out fam, out oblig);
            // Reason: F-sell-trust — CONNECT §27 reputation; fear of a seller blocks the sale.
            int score = trust + respect / 2 + aff / 3 - fear;
            return score >= 35;
        }

        /// <summary>Ballot/permit tip from rich ties (same scale as Form).</summary>
        public static int BallotLean(NpcProfile from, NpcProfile toward)
        {
            if (from == null || toward == null)
                return 0;
            int aff, trust, respect, fear, fam, oblig;
            Get(from, toward, out aff, out trust, out respect, out fear, out fam, out oblig);
            // Reason: F-council-respect / F-permit-trust — respect and trust tip yes votes.
            return respect / 5 + trust / 8 + aff / 10 - fear / 6;
        }

        static void Parse(string row, out int aff, out int trust, out int respect, out int fear, out int fam, out int oblig)
        {
            aff = 0;
            trust = 50;
            respect = 50;
            fear = 0;
            fam = 0;
            oblig = 0;
            string[] p = row.Split('|');
            int n = 0;
            for (int i = p.Length - 1; i >= 0; i--)
            {
                int v;
                if (!int.TryParse(p[i], out v))
                    break;
                n++;
            }
            if (n >= 6)
            {
                int.TryParse(p[p.Length - 6], out aff);
                int.TryParse(p[p.Length - 5], out trust);
                int.TryParse(p[p.Length - 4], out respect);
                int.TryParse(p[p.Length - 3], out fear);
                int.TryParse(p[p.Length - 2], out fam);
                int.TryParse(p[p.Length - 1], out oblig);
            }
            else if (n >= 2)
            {
                // Reason: legacy "…|aff|trust" rows stay valid.
                int.TryParse(p[p.Length - 2], out aff);
                int.TryParse(p[p.Length - 1], out trust);
            }
            aff = Mathf.Clamp(aff, -100, 100);
            trust = Mathf.Clamp(trust, 0, 100);
            respect = Mathf.Clamp(respect, 0, 100);
            fear = Mathf.Clamp(fear, 0, 100);
            fam = Mathf.Clamp(fam, 0, 100);
            oblig = Mathf.Clamp(oblig, 0, 100);
        }

        static string Pack(string ownerKey, string targetKey)
        {
            if (string.IsNullOrEmpty(targetKey))
                return "";
            string pre = TownPrefix(ownerKey);
            if (pre.Length > 0 && targetKey.StartsWith(pre))
                return "~|" + targetKey.Substring(pre.Length);
            return targetKey;
        }

        static string TownPrefix(string key)
        {
            if (string.IsNullOrEmpty(key))
                return "";
            int a = key.IndexOf('|');
            if (a < 0)
                return "";
            int b = key.IndexOf('|', a + 1);
            if (b < 0)
                return key + "|";
            return key.Substring(0, b + 1);
        }

        static string FindRow(List<string> ties, string ownerKey, string targetKey)
        {
            string packed = Pack(ownerKey, targetKey) + "|";
            string full = targetKey + "|";
            for (int i = 0; i < ties.Count; i++)
            {
                string row = ties[i];
                if (row != null && (row.StartsWith(packed) || row.StartsWith(full)))
                    return row;
            }
            return null;
        }

        static void RemoveRow(List<string> ties, string ownerKey, string targetKey)
        {
            string packed = Pack(ownerKey, targetKey) + "|";
            string full = (targetKey ?? "") + "|";
            ties.RemoveAll(r => r != null && (r.StartsWith(packed) || r.StartsWith(full)));
        }
    }
}
