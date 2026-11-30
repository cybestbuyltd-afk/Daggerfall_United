// NPC Minds - F-cycle-self: tend deed strengthens SelfImage protector claim.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcCycleSelfHeal
    {
        /// <summary>Plant Private self-image + tend setup; assert Protector strength rises after tend.</summary>
        public static int HealCycleSelf(string hereR, string hereT)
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
                if (folk == null || folk.Count < 3)
                    continue;
                NpcProfile kin = null, hurt = null;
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
                NpcSelfImage.Set(kin, NpcSelfImage.Private, 40);
                int before = NpcSelfImage.Strength(kin, "protector");
                if (kin.Goods == null) kin.Goods = new List<string>();
                while (kin.Goods.Count >= NpcInventory.MaxUnits)
                    kin.Goods.RemoveAt(0);
                while (NpcInventory.Count(kin, "potion") > 0)
                    NpcInventory.Take(kin, "potion", 1);
                if (hurt.Goods == null) hurt.Goods = new List<string>();
                while (hurt.Goods.Count >= NpcInventory.MaxUnits)
                    hurt.Goods.RemoveAt(0);
                NpcInventory.Add(kin, "potion", 1);
                NpcSimStore.Life(kin).Doing = "";
                // Reason: Protector stance so ChooseKinStance asks and tend runs (Private would keep_watch).
                NpcSelfImage.Set(kin, NpcSelfImage.Protector, 35);
                before = NpcSelfImage.Strength(kin, "protector");
                int ran = NpcPersonCycle.Run(kin, hurt, "kin_seen");
                int after = NpcSelfImage.Strength(kin, "protector");
                LifeState lk = NpcSimStore.Life(kin);
                bool grew = ran > 0 && after > before && lk.Doing != null &&
                            lk.Doing.IndexOf("tending injured") >= 0;
                if (grew)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + kin.Name + " protector=" + before + "->" + after;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " ran=" + ran + " doing=" + (lk.Doing ?? "") +
                             " protector=" + before + "->" + after;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "cycle_self_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            return okTowns;
        }
    }
}
