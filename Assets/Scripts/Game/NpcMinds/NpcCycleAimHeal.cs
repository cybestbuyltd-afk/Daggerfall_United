// NPC Minds - F-cycle-aim: DriveAim protect/heal steers ChooseKinStance to ask_help (D18 Values).
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcCycleAimHeal
    {
        /// <summary>Private SelfImage + DriveAim protect kin → ask_help tend (aim biases choose).</summary>
        public static int HealCycleAim(string hereR, string hereT)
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
                // Reason: Private SelfImage + empty DriveValue would keep_watch; DriveAim must force care.
                NpcSelfImage.Set(kin, NpcSelfImage.Private, 80);
                lk.DriveValue = "";
                lk.DriveFear = "";
                lk.DriveAim = "protect my kin and heal the hurt";
                lk.Doing = "";
                // Reason: prior chord heals leave cycle Wins that would force tend without testing Aim.
                List<ActionTemplate> mine = NpcHabits.Of(kin);
                for (int hi = mine.Count - 1; hi >= 0; hi--)
                {
                    ActionTemplate hx = mine[hi];
                    if (hx != null && hx.Source == "cycle")
                        NpcHabits.State.Habits.Remove(hx);
                }
                NpcTiesRich.Shift(kin, hurt, 10, 10, 5, 0, 5, 10, "aim heal baseline");
                if (kin.Goods == null) kin.Goods = new List<string>();
                while (kin.Goods.Count >= NpcInventory.MaxUnits)
                    kin.Goods.RemoveAt(0);
                while (NpcInventory.Count(kin, "potion") > 0)
                    NpcInventory.Take(kin, "potion", 1);
                if (hurt.Goods == null) hurt.Goods = new List<string>();
                while (hurt.Goods.Count >= NpcInventory.MaxUnits)
                    hurt.Goods.RemoveAt(0);
                NpcInventory.Add(kin, "potion", 1);
                string stance = NpcSelfImage.ChooseKinStance(kin);
                NpcPersonCycle.Run(kin, hurt, "kin_seen");
                bool tended = lk.Doing != null && lk.Doing.IndexOf("tending injured") >= 0;
                if (stance == "ask_help" && tended)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + kin.Name + " aim-protect tend " + hurt.Name;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " stance=" + stance + " tended=" + tended +
                             " doing=" + (lk.Doing ?? "");
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "cycle_aim_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            return okTowns + NpcCycleTraitHeal.HealCycleTrait(hereR, hereT);
        }
    }
}
