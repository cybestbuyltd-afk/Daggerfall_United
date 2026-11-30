// NPC Minds - F-aff-need: AffBound opens care Need even under Private SelfImage.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcAffNeedHeal
    {
        /// <summary>Private + aff≥70 + OnDistress → NeedKind care with kin: cause.</summary>
        public static int HealAffNeed(string hereR, string hereT)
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
                NpcProfile kin = null, hurt = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile a = folk[i];
                    if (a == null || !SocietySim.CanAct(a) || a.Occupation == "child")
                        continue;
                    if (NpcPlan.Of(a.Key) != null)
                        continue;
                    for (int j = 0; j < folk.Count; j++)
                    {
                        NpcProfile b = folk[j];
                        if (b == null || b == a || !NpcFamily.IsKin(a, b) || b.Occupation == "child")
                            continue;
                        if (NpcPlan.Of(b.Key) != null)
                            continue;
                        kin = a;
                        hurt = b;
                        break;
                    }
                    if (kin != null)
                        break;
                }
                if (kin == null || hurt == null)
                    continue;
                n++;
                NpcNeeds.Clear(kin);
                LifeState lk = NpcSimStore.Life(kin);
                NpcSelfImage.Set(kin, NpcSelfImage.Private, 80);
                lk.DriveValue = "";
                lk.DriveFear = "";
                lk.DriveAim = "";
                lk.Empathy = 40;
                lk.Loyalty = 40;
                lk.Generosity = 40;
                lk.Honesty = 40;
                lk.Ambition = 40;
                lk.Patience = 50;
                lk.Courage = 50;
                lk.Caution = 40;
                lk.Curiosity = 40;
                lk.Sociability = 50;
                // Reason: AffBound alone must open Need under Private — not Duty/Respect/Fam/Trust.
                NpcTiesRich.Set(kin, hurt, 80, 20, 20, 5, 10, 20, "aff need heal baseline");
                string stance = NpcSelfImage.ChooseKinStance(kin);
                bool aff = NpcTiesRich.AffBound(kin, hurt);
                bool ask = NpcTiesRich.AskCareBound(kin, hurt);
                // Reason: Strike(sev≥2) already runs OnDistress — do not call it twice.
                NpcAilment.Strike(hurt, NpcWorldStore.Today(), "injury", 3);
                bool hasNeed = NpcNeeds.Has(kin) && kin.NeedKind == "care" &&
                               kin.NeedCause == NpcPersonKin.CausePrefix + hurt.Key;
                if (stance == "keep_private" && aff && ask && hasNeed)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + kin.Name + " aff-need " + hurt.Name;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " stance=" + stance + " aff=" + aff +
                             " ask=" + ask + " need=" + hasNeed +
                             " kind=" + (kin.NeedKind ?? "") + " cause=" + (kin.NeedCause ?? "");
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "aff_need_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-loan-refuse — Bonds Meet lend must honor TiesRich.RefuseLoan.
            return okTowns + NpcLoanRefuseHeal.HealLoanRefuse(hereR, hereT);
        }
    }
}
