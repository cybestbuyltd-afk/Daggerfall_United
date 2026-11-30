// NPC Minds - F-cycle-curiosity: high Curiosity steers seek_advice despite Protector SelfImage.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcCycleCuriosityHeal
    {
        /// <summary>Protector + Curiosity≥70 → seeking advice (not tend / not private watch).</summary>
        public static int HealCycleCuriosity(string hereR, string hereT)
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
                // Reason: Protector alone would ask_help; Curiosity must force seek_advice.
                NpcSelfImage.Set(kin, NpcSelfImage.Protector, 80);
                lk.DriveValue = "";
                lk.DriveFear = "";
                lk.DriveAim = "";
                lk.Empathy = 40;
                lk.Loyalty = 40;
                lk.Generosity = 40;
                lk.Honesty = 40;
                lk.Courage = 50;
                lk.Caution = 40;
                lk.Sociability = 50;
                lk.Curiosity = 80;
                lk.Doing = "";
                List<ActionTemplate> mine = NpcHabits.Of(kin);
                for (int hi = mine.Count - 1; hi >= 0; hi--)
                {
                    ActionTemplate hx = mine[hi];
                    if (hx != null && hx.Source == "cycle")
                        NpcHabits.State.Habits.Remove(hx);
                }
                // Reason: care score high enough for WouldCare, but low oblig so DutyBound stays off.
                NpcTiesRich.Set(kin, hurt, 40, 40, 40, 5, 40, 20, "curiosity heal baseline");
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
                bool advised = lk.Doing != null && lk.Doing.IndexOf("seeking advice") >= 0;
                bool tended = lk.Doing != null && lk.Doing.IndexOf("tending injured") >= 0;
                bool watched = lk.Doing != null && lk.Doing.IndexOf("watching over") >= 0;
                if (stance == "seek_advice" && advised && !tended && !watched)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + kin.Name + " curiosity-advice " + hurt.Name;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " stance=" + stance + " curiosity=" + lk.Curiosity +
                             " advised=" + advised + " tended=" + tended + " watched=" + watched +
                             " doing=" + (lk.Doing ?? "");
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "cycle_curiosity_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-cycle-caution — chain Personality Caution → keep_private next.
            return okTowns + NpcCycleCautionHeal.HealCycleCaution(hereR, hereT);
        }
    }
}
