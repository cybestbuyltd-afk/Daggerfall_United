// NPC Minds - F-cycle-generosity: Generosity steers ChooseKinStance to ask_help (D18 Personality).
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcCycleGenerosityHeal
    {
        /// <summary>Private SelfImage + Generosity≥70 → ask_help tend.</summary>
        public static int HealCycleGenerosity(string hereR, string hereT)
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
                NpcAilment.Strike(hurt, NpcWorldStore.Today(), "injury", 3);
                NpcNeeds.Clear(kin);
                LifeState lk = NpcSimStore.Life(kin);
                if (lk.Vows != null) lk.Vows.Clear();
                NpcSelfImage.Set(kin, NpcSelfImage.Private, 80);
                lk.DriveValue = "";
                lk.DriveFear = "";
                lk.DriveAim = "";
                lk.Empathy = 40;
                lk.Loyalty = 40;
                lk.Generosity = 80;
                lk.Courage = 50;
                lk.Sociability = 50;
                lk.Doing = "";
                List<ActionTemplate> mine = NpcHabits.Of(kin);
                for (int hi = mine.Count - 1; hi >= 0; hi--)
                {
                    ActionTemplate hx = mine[hi];
                    if (hx != null && hx.Source == "cycle")
                        NpcHabits.State.Habits.Remove(hx);
                }
                NpcTiesRich.Shift(kin, hurt, 10, 10, 5, 0, 5, 10, "generosity heal baseline");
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
                        sample = ots.Town + " " + kin.Name + " generosity-tend " + hurt.Name;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " stance=" + stance + " generosity=" + lk.Generosity +
                             " tended=" + tended + " doing=" + (lk.Doing ?? "");
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "cycle_generosity_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            return okTowns + NpcCycleDutyHeal.HealCycleDuty(hereR, hereT);
        }
    }
}
