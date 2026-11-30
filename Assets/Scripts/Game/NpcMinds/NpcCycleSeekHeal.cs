// NPC Minds - F-cycle-seek-food: starve Perceive → found_food deed (Hunger drops).
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcCycleSeekHeal
    {
        /// <summary>Plant Hunger≥85 + Food; assert PersonCycle seek_food eats.</summary>
        public static int HealCycleSeek(string hereR, string hereT)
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
                NpcProfile p = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile c = folk[i];
                    if (c != null && SocietySim.CanAct(c) && c.Occupation != "child")
                    {
                        p = c;
                        break;
                    }
                }
                if (p == null)
                    continue;
                n++;
                NpcNeeds.Clear(p);
                LifeState l = NpcSimStore.Life(p);
                l.Hunger = 90;
                l.Food = 2;
                l.Doing = "";
                p.Skill = 40;
                int skill0 = p.Skill;
                int before = l.Hunger;
                int ran = NpcPersonCycle.Run(p, null, "starve");
                LifeState after = NpcSimStore.Life(p);
                bool fed = ran > 0 && after.Hunger < before &&
                           after.Doing != null && after.Doing.IndexOf("ate after seeking") >= 0 &&
                           p.Skill > skill0;
                if (fed)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " hunger=" + before + "->" + after.Hunger +
                                 " skill=" + skill0 + "->" + p.Skill;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " ran=" + ran + " hung=" + after.Hunger +
                             " doing=" + (after.Doing ?? "") + " skill=" + p.Skill;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "cycle_seek_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            return okTowns + HealCycleNeed(hereR, hereT);
        }

        /// <summary>F-cycle-need-cue: open care Need → DayTown resolves cue and can share food.</summary>
        public static int HealCycleNeed(string hereR, string hereT)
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
                if (folk == null || folk.Count < 4)
                    continue;
                List<NpcProfile> adults = new List<NpcProfile>();
                for (int i = 0; i < folk.Count && adults.Count < 2; i++)
                {
                    NpcProfile c = folk[i];
                    if (c != null && SocietySim.CanAct(c) && c.Occupation != "child")
                        adults.Add(c);
                }
                if (adults.Count < 2)
                    continue;
                n++;
                NpcProfile hurt = adults[0], kin = adults[1];
                // Reason: earlier person heals leave other care Needs — clear town so DayTown picks ours.
                for (int i = 0; i < folk.Count; i++)
                    if (folk[i] != null) NpcNeeds.Clear(folk[i]);
                if (kin.Relations == null) kin.Relations = new List<string>();
                if (hurt.Relations == null) hurt.Relations = new List<string>();
                string sk = "sibling: " + kin.Name, sh = "sibling: " + hurt.Name;
                if (!kin.Relations.Exists(r => string.Equals(r, sh, System.StringComparison.OrdinalIgnoreCase)))
                    kin.Relations.Add(sh);
                if (!hurt.Relations.Exists(r => string.Equals(r, sk, System.StringComparison.OrdinalIgnoreCase)))
                    hurt.Relations.Add(sk);
                NpcSelfImage.Set(kin, NpcSelfImage.Protector, 80);
                NpcTiesRich.Set(kin, hurt, 50, 60, 70, 5, 40, 70, "cycle need cue");
                NpcNeeds.Set(kin, "care", "", "My kin " + hurt.Name + " is badly hurt and cannot manage alone.");
                kin.NeedCause = NpcPersonKin.CausePrefix + hurt.Key;
                NpcSimStore.Life(kin).Food = 2;
                NpcSimStore.Life(hurt).Hunger = 95;
                NpcSimStore.Life(kin).Doing = "";
                int hung0 = NpcSimStore.Life(hurt).Hunger;
                int ran = NpcPersonCycle.DayTown(ots.Region, ots.Town);
                LifeState afterK = NpcSimStore.Life(kin);
                LifeState afterH = NpcSimStore.Life(hurt);
                bool fed = ran > 0 && afterH.Hunger < hung0 &&
                           afterK.Doing != null && afterK.Doing.IndexOf("sharing food") >= 0;
                if (fed)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + kin.Name + " cue-share " + hung0 + "->" + afterH.Hunger;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " ran=" + ran + " doing=" + (afterK.Doing ?? "") +
                             " hung=" + afterH.Hunger;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "cycle_need_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            return okTowns + HealCycleTend(hereR, hereT);
        }

        /// <summary>F-cycle-tend: injured kin + potion on protector → tended_kin via DayTown.</summary>
        public static int HealCycleTend(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            int day = NpcWorldStore.Today();
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 4)
                    continue;
                List<NpcProfile> adults = new List<NpcProfile>();
                for (int i = 0; i < folk.Count && adults.Count < 2; i++)
                {
                    NpcProfile c = folk[i];
                    // Reason: DayTown skips open Plans — plant only plan-free adults so kin_need can fire.
                    if (c != null && SocietySim.CanAct(c) && c.Occupation != "child" &&
                        NpcPlan.Of(c.Key) == null)
                        adults.Add(c);
                }
                if (adults.Count < 2)
                    continue;
                n++;
                NpcProfile hurt = adults[0], kin = adults[1];
                for (int i = 0; i < folk.Count; i++)
                    if (folk[i] != null) NpcNeeds.Clear(folk[i]);
                if (kin.Relations == null) kin.Relations = new List<string>();
                if (hurt.Relations == null) hurt.Relations = new List<string>();
                string sk = "sibling: " + kin.Name, sh = "sibling: " + hurt.Name;
                if (!kin.Relations.Exists(r => string.Equals(r, sh, System.StringComparison.OrdinalIgnoreCase)))
                    kin.Relations.Add(sh);
                if (!hurt.Relations.Exists(r => string.Equals(r, sk, System.StringComparison.OrdinalIgnoreCase)))
                    hurt.Relations.Add(sk);
                NpcSelfImage.Set(kin, NpcSelfImage.Protector, 80);
                NpcTiesRich.Set(kin, hurt, 50, 60, 70, 5, 40, 70, "cycle tend");
                NpcAilment.Strike(hurt, day, "injury", 3);
                // Reason: Strike OnDistress opens care on every sibling — only our potion-holder may keep Need.
                for (int i = 0; i < folk.Count; i++)
                    if (folk[i] != null) NpcNeeds.Clear(folk[i]);
                NpcNeeds.Set(kin, "care", "", "My kin " + hurt.Name + " is badly hurt and cannot manage alone.");
                kin.NeedCause = NpcPersonKin.CausePrefix + hurt.Key;
                NpcSimStore.Life(kin).Food = 0;
                NpcSimStore.Life(hurt).Hunger = 20;
                if (kin.Goods == null) kin.Goods = new List<string>();
                while (kin.Goods.Count >= NpcInventory.MaxUnits)
                    kin.Goods.RemoveAt(0);
                // Reason: alchemists already stock potions — plant exactly one or assert wrongly fails.
                while (NpcInventory.Count(kin, "potion") > 0)
                    NpcInventory.Take(kin, "potion", 1);
                // Reason: tend transfers potion onto hurt before Medicate — leave one Goods slot free.
                if (hurt.Goods == null) hurt.Goods = new List<string>();
                while (hurt.Goods.Count >= NpcInventory.MaxUnits)
                    hurt.Goods.RemoveAt(0);
                NpcInventory.Add(kin, "potion", 1);
                NpcSimStore.Life(kin).Doing = "";
                int pot0 = NpcInventory.Count(kin, "potion");
                string st0 = hurt.Status ?? "";
                int ran = NpcPersonCycle.DayTown(ots.Region, ots.Town);
                LifeState afterK = NpcSimStore.Life(kin);
                bool tended = ran > 0 && afterK.Doing != null && afterK.Doing.IndexOf("tending injured") >= 0 &&
                              pot0 > 0 && NpcInventory.Count(kin, "potion") == pot0 - 1;
                if (tended)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + kin.Name + " tended";
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " ran=" + ran + " doing=" + (afterK.Doing ?? "") +
                             " pot=" + NpcInventory.Count(kin, "potion") + " st=" + st0;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "cycle_tend_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            return okTowns + HealCycleAdvice(hereR, hereT);
        }

        /// <summary>F-cycle-advice: Provider stance → DayTown got_advice names a townsfolk + lesson.</summary>
        public static int HealCycleAdvice(string hereR, string hereT)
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
                if (folk == null || folk.Count < 4)
                    continue;
                List<NpcProfile> adults = new List<NpcProfile>();
                for (int i = 0; i < folk.Count && adults.Count < 3; i++)
                {
                    NpcProfile c = folk[i];
                    if (c != null && SocietySim.CanAct(c) && c.Occupation != "child" &&
                        NpcPlan.Of(c.Key) == null)
                        adults.Add(c);
                }
                if (adults.Count < 3)
                    continue;
                n++;
                NpcProfile hurt = adults[0], kin = adults[1];
                for (int i = 0; i < folk.Count; i++)
                    if (folk[i] != null) NpcNeeds.Clear(folk[i]);
                if (kin.Relations == null) kin.Relations = new List<string>();
                if (hurt.Relations == null) hurt.Relations = new List<string>();
                string sk = "sibling: " + kin.Name, sh = "sibling: " + hurt.Name;
                if (!kin.Relations.Exists(r => string.Equals(r, sh, System.StringComparison.OrdinalIgnoreCase)))
                    kin.Relations.Add(sh);
                if (!hurt.Relations.Exists(r => string.Equals(r, sk, System.StringComparison.OrdinalIgnoreCase)))
                    hurt.Relations.Add(sk);
                // Reason: Provider stance → ChooseKinStance seek_advice (not ask_help / keep_private).
                NpcPersonSelfHeal.Neutral(kin);
                NpcSelfImage.Set(kin, NpcSelfImage.Provider, 80);
                // Reason: respect or obligation of 70 now forces open care (D18 ties) before the stance is asked.
                NpcTiesRich.Set(kin, hurt, 50, 60, 60, 5, 40, 60, "cycle advice");
                NpcNeeds.Set(kin, "care", "", "My kin " + hurt.Name + " is badly hurt and cannot manage alone.");
                kin.NeedCause = NpcPersonKin.CausePrefix + hurt.Key;
                NpcSimStore.Life(kin).Food = 0;
                NpcSimStore.Life(hurt).Hunger = 20;
                NpcSimStore.Life(kin).Doing = "";
                kin.Skill = 40;
                int skill0 = kin.Skill;
                int ran = NpcPersonCycle.DayTown(ots.Region, ots.Town);
                LifeState afterK = NpcSimStore.Life(kin);
                bool advised = ran > 0 && afterK.Doing != null &&
                               afterK.Doing.IndexOf("seeking advice about kin from ") >= 0 &&
                               afterK.Lessons != null &&
                               afterK.Lessons.Exists(x => x != null && x.IndexOf("|Asked ") >= 0) &&
                               kin.Skill > skill0;
                if (advised)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + kin.Name + " skill=" + skill0 + "->" + kin.Skill +
                                 " " + afterK.Doing;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " ran=" + ran + " doing=" + (afterK.Doing ?? "") +
                             " skill=" + kin.Skill;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "cycle_advice_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
                File.WriteAllText(Path.Combine(dir, "cycle_mentor_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            return okTowns + HealCycleWatch(hereR, hereT);
        }

        /// <summary>F-cycle-watch: Private stance → DayTown kept_watch raises Caution + lesson.</summary>
        public static int HealCycleWatch(string hereR, string hereT)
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
                if (folk == null || folk.Count < 4)
                    continue;
                List<NpcProfile> adults = new List<NpcProfile>();
                for (int i = 0; i < folk.Count && adults.Count < 2; i++)
                {
                    NpcProfile c = folk[i];
                    if (c != null && SocietySim.CanAct(c) && c.Occupation != "child" &&
                        NpcPlan.Of(c.Key) == null)
                        adults.Add(c);
                }
                if (adults.Count < 2)
                    continue;
                n++;
                NpcProfile hurt = adults[0], kin = adults[1];
                for (int i = 0; i < folk.Count; i++)
                    if (folk[i] != null) NpcNeeds.Clear(folk[i]);
                if (kin.Relations == null) kin.Relations = new List<string>();
                if (hurt.Relations == null) hurt.Relations = new List<string>();
                string sk = "sibling: " + kin.Name, sh = "sibling: " + hurt.Name;
                if (!kin.Relations.Exists(r => string.Equals(r, sh, System.StringComparison.OrdinalIgnoreCase)))
                    kin.Relations.Add(sh);
                if (!hurt.Relations.Exists(r => string.Equals(r, sk, System.StringComparison.OrdinalIgnoreCase)))
                    hurt.Relations.Add(sk);
                NpcPersonSelfHeal.Neutral(kin);
                NpcSelfImage.Set(kin, NpcSelfImage.Private, 80);
                NpcTiesRich.Set(kin, hurt, 50, 60, 60, 5, 40, 60, "cycle watch"); // below the D18 "bound" 70s
                NpcNeeds.Set(kin, "care", "", "My kin " + hurt.Name + " is badly hurt and cannot manage alone.");
                kin.NeedCause = NpcPersonKin.CausePrefix + hurt.Key;
                NpcSimStore.Life(kin).Food = 0;
                NpcSimStore.Life(hurt).Hunger = 20;
                NpcSimStore.Life(kin).Caution = 40;
                NpcSimStore.Life(kin).Doing = "";
                int c0 = NpcSimStore.Life(kin).Caution;
                int ran = NpcPersonCycle.DayTown(ots.Region, ots.Town);
                LifeState afterK = NpcSimStore.Life(kin);
                bool watched = ran > 0 && afterK.Doing != null &&
                               afterK.Doing.IndexOf("watching over ") >= 0 &&
                               afterK.Doing.IndexOf("privately") >= 0 &&
                               afterK.Caution > c0 &&
                               afterK.Lessons != null &&
                               afterK.Lessons.Exists(x => x != null && x.IndexOf("|Kept private watch") >= 0);
                if (watched)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + kin.Name + " caution=" + c0 + "->" + afterK.Caution;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " ran=" + ran + " doing=" + (afterK.Doing ?? "") +
                             " caut=" + afterK.Caution;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "cycle_watch_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            return okTowns + HealCycleBond(hereR, hereT);
        }

        /// <summary>F-cycle-bond: tend_kin deed raises TiesRich trust toward injured kin.</summary>
        public static int HealCycleBond(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            int day = NpcWorldStore.Today();
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 4)
                    continue;
                List<NpcProfile> adults = new List<NpcProfile>();
                for (int i = 0; i < folk.Count && adults.Count < 2; i++)
                {
                    NpcProfile c = folk[i];
                    if (c != null && SocietySim.CanAct(c) && c.Occupation != "child" &&
                        NpcPlan.Of(c.Key) == null)
                        adults.Add(c);
                }
                if (adults.Count < 2)
                    continue;
                n++;
                NpcProfile hurt = adults[0], kin = adults[1];
                for (int i = 0; i < folk.Count; i++)
                    if (folk[i] != null) NpcNeeds.Clear(folk[i]);
                if (kin.Relations == null) kin.Relations = new List<string>();
                if (hurt.Relations == null) hurt.Relations = new List<string>();
                string sk = "sibling: " + kin.Name, sh = "sibling: " + hurt.Name;
                if (!kin.Relations.Exists(r => string.Equals(r, sh, System.StringComparison.OrdinalIgnoreCase)))
                    kin.Relations.Add(sh);
                if (!hurt.Relations.Exists(r => string.Equals(r, sk, System.StringComparison.OrdinalIgnoreCase)))
                    hurt.Relations.Add(sk);
                NpcSelfImage.Set(kin, NpcSelfImage.Protector, 80);
                // Reason: weak baseline trust so Shift(+5) is visible after tend.
                NpcTiesRich.Set(kin, hurt, 20, 30, 40, 5, 20, 40, "cycle bond");
                NpcAilment.Strike(hurt, day, "injury", 3);
                for (int i = 0; i < folk.Count; i++)
                    if (folk[i] != null) NpcNeeds.Clear(folk[i]);
                NpcNeeds.Set(kin, "care", "", "My kin " + hurt.Name + " is badly hurt and cannot manage alone.");
                kin.NeedCause = NpcPersonKin.CausePrefix + hurt.Key;
                NpcSimStore.Life(kin).Food = 0;
                NpcSimStore.Life(hurt).Hunger = 20;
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
                kin.Skill = 40;
                int skill0 = kin.Skill;
                int aff0, trust0, r0, f0, fam0, o0;
                NpcTiesRich.Get(kin, hurt, out aff0, out trust0, out r0, out f0, out fam0, out o0);
                int ran = NpcPersonCycle.DayTown(ots.Region, ots.Town);
                int aff1, trust1, r1, f1, fam1, o1;
                NpcTiesRich.Get(kin, hurt, out aff1, out trust1, out r1, out f1, out fam1, out o1);
                LifeState afterK = NpcSimStore.Life(kin);
                bool bonded = ran > 0 && afterK.Doing != null && afterK.Doing.IndexOf("tending injured") >= 0 &&
                              trust1 > trust0 && kin.Skill > skill0;
                if (bonded)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + kin.Name + " trust=" + trust0 + "->" + trust1 +
                                 " skill=" + skill0 + "->" + kin.Skill;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " ran=" + ran + " doing=" + (afterK.Doing ?? "") +
                             " trust=" + trust1 + " skill=" + kin.Skill;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "cycle_bond_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
                File.WriteAllText(Path.Combine(dir, "cycle_skill_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            return okTowns + NpcKinStarveHeal.HealKinStarve(hereR, hereT) +
                   NpcCycleSelfHeal.HealCycleSelf(hereR, hereT) +
                   NpcCycleVowHeal.HealCycleVow(hereR, hereT);
        }
    }
}
