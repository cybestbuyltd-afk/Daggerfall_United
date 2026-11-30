// NPC Minds - F-cycle-vow: ask_help opens a vow; tend keeps it.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcCycleVowHeal
    {
        /// <summary>Plant kin crisis; Run ask_help then tend; assert vow open then kept.</summary>
        public static int HealCycleVow(string hereR, string hereT)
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
                LifeState lk = NpcSimStore.Life(kin);
                if (lk.Vows != null) lk.Vows.Clear();
                NpcSelfImage.Set(kin, NpcSelfImage.Protector, 80);
                NpcTiesRich.Shift(kin, hurt, 20, 20, 10, 0, 10, 20, "vow heal baseline");
                lk.Doing = "";
                // First pass: ask_help opens vow (no potion → cannot tend yet).
                int open0 = NpcVow.OpenCount(kin);
                NpcPersonCycle.Run(kin, hurt, "kin_seen");
                bool vowed = NpcVow.OpenCount(kin) > open0;
                // Second pass: potion → tend keeps vow.
                if (kin.Goods == null) kin.Goods = new List<string>();
                while (kin.Goods.Count >= NpcInventory.MaxUnits)
                    kin.Goods.RemoveAt(0);
                while (NpcInventory.Count(kin, "potion") > 0)
                    NpcInventory.Take(kin, "potion", 1);
                if (hurt.Goods == null) hurt.Goods = new List<string>();
                while (hurt.Goods.Count >= NpcInventory.MaxUnits)
                    hurt.Goods.RemoveAt(0);
                NpcInventory.Add(kin, "potion", 1);
                hurt.Status = "injured";
                lk.Doing = "";
                NpcPersonCycle.Run(kin, hurt, "kin_seen");
                bool kept = NpcVow.HasKept(kin, "help");
                if (vowed && kept)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + kin.Name + " vowed+kept help " + hurt.Name;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " vowed=" + vowed + " kept=" + kept +
                             " doing=" + (NpcSimStore.Life(kin).Doing ?? "");
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "cycle_vow_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            return okTowns + HealCycleVowBreak(hereR, hereT);
        }

        /// <summary>F-cycle-vow-break: plant open vow due yesterday; BreakOverdue marks broken + lesson.</summary>
        public static int HealCycleVowBreak(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            int today = NpcWorldStore.Today();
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
                LifeState lk = NpcSimStore.Life(kin);
                if (lk.Vows != null) lk.Vows.Clear();
                else lk.Vows = new List<string>();
                // Reason: plant open vow already past due — BreakOverdue must close it as broken.
                string aboutKey = hurt.Key ?? "";
                lk.Vows.Add("help " + hurt.Name + " who is in trouble|" + (today - 1) + "|0|" + aboutKey);
                int prot0 = NpcSelfImage.Strength(kin, "protector");
                if (prot0 < 30)
                {
                    NpcSelfImage.Set(kin, NpcSelfImage.Protector, 40);
                    prot0 = 40;
                }
                int broke = NpcVow.BreakOverdue(kin, today);
                bool broken = NpcVow.HasBroken(kin, "help");
                bool lesson = false;
                if (lk.Lessons != null)
                {
                    for (int li = 0; li < lk.Lessons.Count; li++)
                        if (lk.Lessons[li] != null && lk.Lessons[li].IndexOf("|Broke vow:") >= 0)
                        {
                            lesson = true;
                            break;
                        }
                }
                int prot1 = NpcSelfImage.Strength(kin, "protector");
                if (broke > 0 && broken && lesson && prot1 < prot0)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + kin.Name + " broke help " + hurt.Name +
                                 " protector=" + prot0 + "->" + prot1;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " broke=" + broke + " has=" + broken + " lesson=" + lesson +
                             " prot=" + prot0 + "->" + prot1;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "cycle_vow_break_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            return okTowns + HealCycleVowAct(hereR, hereT);
        }

        /// <summary>F-cycle-vow-act: Private stance + open help vow + potion → tend (vow biases choose).</summary>
        public static int HealCycleVowAct(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            int today = NpcWorldStore.Today();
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
                else lk.Vows = new List<string>();
                // Reason: Private would keep_watch; open vow must force ask_help→tend.
                NpcSelfImage.Set(kin, NpcSelfImage.Private, 80);
                NpcTiesRich.Shift(kin, hurt, 10, 10, 5, 0, 5, 10, "vow act baseline");
                lk.Doing = "";
                string aboutKey = hurt.Key ?? "";
                lk.Vows.Add("help " + hurt.Name + " who is in trouble|" + (today + 3) + "|0|" + aboutKey);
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
                bool kept = NpcVow.HasKept(kin, "help");
                bool tended = lk.Doing != null && lk.Doing.IndexOf("tending injured") >= 0;
                if (kept && tended)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + kin.Name + " vowed-act tend " + hurt.Name;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " kept=" + kept + " tended=" + tended +
                             " doing=" + (lk.Doing ?? "");
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "cycle_vow_act_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            return okTowns + HealCycleDrive(hereR, hereT);
        }

        /// <summary>F-cycle-drive: Private SelfImage + DriveValue family → ask_help tend (Values bias).</summary>
        public static int HealCycleDrive(string hereR, string hereT)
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
                // Reason: Private SelfImage alone would keep_watch; family DriveValue must force ask_help.
                NpcSelfImage.Set(kin, NpcSelfImage.Private, 80);
                lk.DriveValue = "family and kin first";
                lk.DriveFear = "";
                lk.Doing = "";
                NpcTiesRich.Shift(kin, hurt, 10, 10, 5, 0, 5, 10, "drive heal baseline");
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
                        sample = ots.Town + " " + kin.Name + " drive-family tend " + hurt.Name;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " stance=" + stance + " tended=" + tended +
                             " doing=" + (lk.Doing ?? "");
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "cycle_drive_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            return okTowns + HealCycleBelief(hereR, hereT);
        }

        /// <summary>F-cycle-belief: false beyond_help belief clears when tend proves kin can recover.</summary>
        public static int HealCycleBelief(string hereR, string hereT)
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
                NpcTiesRich.Shift(kin, hurt, 15, 15, 5, 0, 5, 10, "belief heal baseline");
                SocietyDrama.SetBelief(kin, "beyond_help", hurt.Name, 80, "rumour");
                SocietyDrama.SetBelief(kin, "can_recover", hurt.Name, 0);
                if (kin.Goods == null) kin.Goods = new List<string>();
                while (kin.Goods.Count >= NpcInventory.MaxUnits)
                    kin.Goods.RemoveAt(0);
                while (NpcInventory.Count(kin, "potion") > 0)
                    NpcInventory.Take(kin, "potion", 1);
                if (hurt.Goods == null) hurt.Goods = new List<string>();
                while (hurt.Goods.Count >= NpcInventory.MaxUnits)
                    hurt.Goods.RemoveAt(0);
                NpcInventory.Add(kin, "potion", 1);
                int false0 = SocietyDrama.GetBelief(kin, "beyond_help", hurt.Name);
                NpcPersonCycle.Run(kin, hurt, "kin_seen");
                int false1 = SocietyDrama.GetBelief(kin, "beyond_help", hurt.Name);
                int true1 = SocietyDrama.GetBelief(kin, "can_recover", hurt.Name);
                bool tended = lk.Doing != null && lk.Doing.IndexOf("tending injured") >= 0;
                if (false0 > 0 && false1 == 0 && true1 >= 50 && tended)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + kin.Name + " beyond=" + false0 + "->0 recover=" + true1;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " beyond=" + false0 + "->" + false1 + " recover=" + true1 +
                             " tended=" + tended + " doing=" + (lk.Doing ?? "");
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "cycle_belief_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            int habitOk = NpcCycleHabitHeal.HealCycleHabit(hereR, hereT);
            // Reason: PersonCycle FromCycle defers Save; flush once after the whole cycle-habit chain.
            NpcHabits.FlushDirty();
            return okTowns + habitOk;
        }
    }
}
