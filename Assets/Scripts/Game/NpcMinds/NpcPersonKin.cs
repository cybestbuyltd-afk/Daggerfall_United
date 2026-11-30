// NPC Minds - F-person-kin / D18: kin distress → Feel + Need + Memory + Truth (no amnesia).
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcPersonKin
    {
        public const string CausePrefix = "kin:";

        /// <summary>When someone is badly hurt or starving, adult kin in town feel it and may need help.</summary>
        public static int OnDistress(NpcProfile hurt)
        {
            if (hurt == null || hurt.Status == "dead" || hurt.Occupation == "child")
                return 0;
            if (!IsDistressed(hurt))
                return 0;
            List<NpcProfile> folk = NpcProfileStore.AllInTown(hurt.Region, hurt.Town);
            if (folk == null)
                return 0;
            int n = 0;
            string cause = CausePrefix + hurt.Key;
            string why = hurt.Name + " is in distress";
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile kin = folk[i];
                if (kin == null || kin == hurt || kin.Status == "dead" || kin.Occupation == "child")
                    continue;
                if (!NpcFamily.IsKin(kin, hurt))
                    continue;
                // Reason: one open kin-need per hurt person; still Feel if they already plead for them.
                if (NpcNeeds.Has(kin) && kin.NeedCause == cause)
                    continue;
                LifeState life = NpcSimStore.Life(kin);
                int empathy = life.Empathy < 0 ? 50 : life.Empathy;
                int loyalty = life.Loyalty < 0 ? 50 : life.Loyalty;
                int courage = life.Courage < 0 ? 50 : life.Courage;
                // Reason: same hurt brother, different traits → different Feel (three-fisher proof).
                int sad = Mathf.Clamp(8 + empathy / 5, 8, 40);
                int ang = Mathf.Clamp(4 + loyalty / 10, 4, 24);
                int fear = Mathf.Clamp(2 + (100 - courage) / 20, 2, 20);
                NpcFeelings.Feel(kin, 0, ang, fear, sad, 0, why);
                NpcMemory.Note(kin, "My kin " + hurt.Name + " is hurt and needs help.", "kin", 90, "", hurt.Town);
                NpcSelfImage.Ensure(kin);
                string stance = NpcSelfImage.ChooseKinStance(kin);
                // Reason: F-person-self — private self-image still feels kin pain but may not open a public need.
                // Reason: D18 — Duty/Respect/Fam/Trust/Aff bounds still plant a care Need under Private.
                bool askCare = NpcTiesRich.AskCareBound(kin, hurt);
                if (!NpcNeeds.Has(kin) && (stance != "keep_private" || askCare))
                {
                    NpcNeeds.Set(kin, "care", "",
                        "My kin " + hurt.Name + " is badly hurt and cannot manage alone.");
                    NpcQuestClaim.Bind(kin, cause);
                }
                n++;
            }
            if (n > 0)
                NpcProfileStore.MarkDirty();
            return n;
        }

        /// <summary>Injured status, severe ailment, or starving body.</summary>
        public static bool IsDistressed(NpcProfile p)
        {
            if (p == null)
                return false;
            if (p.Status == "injured")
                return true;
            LifeState l = NpcSimStore.Life(p);
            if (l.Hunger >= 90)
                return true;
            if (string.IsNullOrEmpty(l.Ailment))
                return false;
            string kind;
            int sev, until, treated, lasting;
            string carer;
            return NpcAilment.Parse(l.Ailment, out kind, out sev, out until, out carer, out treated, out lasting) &&
                   sev >= 2;
        }

        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            if (p == null || !NpcNeeds.Has(p) || p.NeedCause == null || !p.NeedCause.StartsWith(CausePrefix))
                return;
            sb.Append("Your kin is in real distress: ").Append(p.NeedText)
              .Append(" Do not deny it; ask for help if the stranger seems able.\n");
        }

        /// <summary>Truth beside player words so dialogue cannot deny the planted kin crisis.</summary>
        public static string Truth(NpcProfile p, string playerLine)
        {
            if (p == null || !NpcNeeds.Has(p) || p.NeedCause == null || !p.NeedCause.StartsWith(CausePrefix))
                return "";
            return "\n(The truth the game knows: " + p.NeedText +
                   " Recognise follow-up about your hurt kin; do not act puzzled or deny it. " +
                   NpcBrain.GameTag + ")";
        }
    }
}
