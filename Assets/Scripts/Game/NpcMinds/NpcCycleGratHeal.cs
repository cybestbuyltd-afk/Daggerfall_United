// NPC Minds - F-cycle-gratitude: tended kin gains respect/trust toward the carer (reciprocal Ties).
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcCycleGratHeal
    {
        /// <summary>Plant tend; assert hurt→kin respect rose more than kin→hurt (T5.01 gratitude).</summary>
        public static int HealCycleGrat(string hereR, string hereT)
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
                hurt.Status = "injured";
                NpcNeeds.Clear(kin);
                LifeState lk = NpcSimStore.Life(kin);
                if (lk.Vows != null) lk.Vows.Clear();
                NpcSelfImage.Set(kin, NpcSelfImage.Protector, 80);
                lk.DriveValue = "";
                lk.Doing = "";
                // Reason: low baseline both ways so respect delta is measurable after tend.
                NpcTiesRich.Set(kin, hurt, 20, 30, 20, 5, 20, 30, "grat heal carer");
                NpcTiesRich.Set(hurt, kin, 20, 30, 20, 5, 20, 20, "grat heal patient");
                int r0c, r0p, aff0, trust0, fear0, fam0, oblig0;
                NpcTiesRich.Get(hurt, kin, out aff0, out trust0, out r0p, out fear0, out fam0, out oblig0);
                NpcTiesRich.Get(kin, hurt, out aff0, out trust0, out r0c, out fear0, out fam0, out oblig0);
                if (kin.Goods == null) kin.Goods = new List<string>();
                while (kin.Goods.Count >= NpcInventory.MaxUnits)
                    kin.Goods.RemoveAt(0);
                while (NpcInventory.Count(kin, "potion") > 0)
                    NpcInventory.Take(kin, "potion", 1);
                if (hurt.Goods == null) hurt.Goods = new List<string>();
                while (hurt.Goods.Count >= NpcInventory.MaxUnits)
                    hurt.Goods.RemoveAt(0);
                NpcInventory.Add(kin, "potion", 1);
                NpcPersonCycle.Run(kin, hurt, "kin_seen");
                bool tended = lk.Doing != null && lk.Doing.IndexOf("tending injured") >= 0;
                int r1c, r1p, trustP, aff, fear, fam, oblig;
                NpcTiesRich.Get(hurt, kin, out aff, out trustP, out r1p, out fear, out fam, out oblig);
                NpcTiesRich.Get(kin, hurt, out aff, out trustP, out r1c, out fear, out fam, out oblig);
                // Reason: patient respect must rise; gratitude respect delta ≥ carer's respect delta.
                int dPatient = r1p - r0p;
                int dCarer = r1c - r0c;
                if (tended && dPatient >= 10 && dPatient >= dCarer)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + hurt.Name + "->" + kin.Name +
                                 " respect " + r0p + "->" + r1p;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " tended=" + tended + " dP=" + dPatient +
                             " dC=" + dCarer + " doing=" + (lk.Doing ?? "");
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "cycle_grat_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            return okTowns + NpcCycleAimHeal.HealCycleAim(hereR, hereT);
        }
    }
}
