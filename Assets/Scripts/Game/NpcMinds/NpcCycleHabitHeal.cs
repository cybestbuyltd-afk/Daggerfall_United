// NPC Minds - F-cycle-habit: PersonCycle tend writes a reusable cycle habit (Wins).
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcCycleHabitHeal
    {
        /// <summary>Plant injured kin + potion; tend; assert cycle habit Wins rose.</summary>
        public static int HealCycleHabit(string hereR, string hereT)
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
                NpcTiesRich.Shift(kin, hurt, 15, 15, 5, 0, 5, 10, "habit heal baseline");
                // Reason: drop prior cycle tend habits so Wins starts known.
                List<ActionTemplate> mine = NpcHabits.Of(kin);
                for (int hi = mine.Count - 1; hi >= 0; hi--)
                {
                    ActionTemplate hx = mine[hi];
                    if (hx != null && hx.Source == "cycle" &&
                        hx.Goal != null && hx.Goal.IndexOf("tend injured") >= 0)
                        NpcHabits.State.Habits.Remove(hx);
                }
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
                ActionTemplate got = null;
                mine = NpcHabits.Of(kin);
                for (int hi = 0; hi < mine.Count; hi++)
                {
                    ActionTemplate hx = mine[hi];
                    if (hx != null && hx.Source == "cycle" && hx.Wins > 0 &&
                        hx.Goal != null && hx.Goal.IndexOf("tend injured") >= 0)
                    {
                        got = hx;
                        break;
                    }
                }
                if (tended && got != null && got.Wins >= 1)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + kin.Name + " habit wins=" + got.Uses + "/" + got.Wins;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " tended=" + tended + " habit=" + (got != null) +
                             " doing=" + (lk.Doing ?? "");
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "cycle_habit_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            return okTowns + HealCycleHabitReuse(hereR, hereT);
        }

        /// <summary>F-cycle-habit-reuse: Private + prior tend habit + potion → tend again.</summary>
        public static int HealCycleHabitReuse(string hereR, string hereT)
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
                // Reason: Private alone → watch; plant winning tend habit to force ask_help.
                NpcSelfImage.Set(kin, NpcSelfImage.Private, 80);
                lk.DriveValue = "";
                lk.Doing = "";
                List<ActionTemplate> mine = NpcHabits.Of(kin);
                for (int hi = mine.Count - 1; hi >= 0; hi--)
                {
                    ActionTemplate hx = mine[hi];
                    if (hx != null && hx.Source == "cycle")
                        NpcHabits.State.Habits.Remove(hx);
                }
                NpcHabits.FromCycle(kin, "kin injured", "tend injured kin", true, true);
                NpcTiesRich.Shift(kin, hurt, 10, 10, 5, 0, 5, 10, "habit reuse baseline");
                if (kin.Goods == null) kin.Goods = new List<string>();
                while (kin.Goods.Count >= NpcInventory.MaxUnits)
                    kin.Goods.RemoveAt(0);
                while (NpcInventory.Count(kin, "potion") > 0)
                    NpcInventory.Take(kin, "potion", 1);
                if (hurt.Goods == null) hurt.Goods = new List<string>();
                while (hurt.Goods.Count >= NpcInventory.MaxUnits)
                    hurt.Goods.RemoveAt(0);
                NpcInventory.Add(kin, "potion", 1);
                bool had = NpcHabits.HasCycleWin(kin, "tend injured");
                NpcPersonCycle.Run(kin, hurt, "kin_seen");
                bool tended = lk.Doing != null && lk.Doing.IndexOf("tending injured") >= 0;
                if (had && tended)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + kin.Name + " reuse-tend " + hurt.Name;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " had=" + had + " tended=" + tended +
                             " doing=" + (lk.Doing ?? "");
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "cycle_habit_reuse_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            return okTowns + HealCycleMem(hereR, hereT);
        }

        /// <summary>F-cycle-mem: tend Note must leave a structured MemoryRecord (source=cycle).</summary>
        public static int HealCycleMem(string hereR, string hereT)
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
                NpcTiesRich.Shift(kin, hurt, 15, 15, 5, 0, 5, 10, "mem heal baseline");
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
                bool structured = false;
                string src = "";
                if (kin.MemoryRecords != null)
                {
                    for (int r = 0; r < kin.MemoryRecords.Count; r++)
                    {
                        MemoryRecord rec = kin.MemoryRecords[r];
                        if (rec == null || rec.Text == null) continue;
                        if (rec.Text.IndexOf("tended", System.StringComparison.OrdinalIgnoreCase) < 0)
                            continue;
                        if (string.Equals(rec.Source, "cycle", System.StringComparison.OrdinalIgnoreCase))
                        {
                            structured = true;
                            src = rec.Source;
                            break;
                        }
                    }
                }
                if (tended && structured)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + kin.Name + " mem source=" + src;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " tended=" + tended + " structured=" + structured +
                             " doing=" + (lk.Doing ?? "");
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "cycle_mem_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            return okTowns + NpcCycleGratHeal.HealCycleGrat(hereR, hereT);
        }
    }
}
