// NPC Minds - kin OnDistress when Hunger crosses 90 (DayHunger).
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcKinStarveHeal
    {
        /// <summary>Plant sibling + Hunger 89→DayHunger; assert kin Feel/Need from starve.</summary>
        public static int HealKinStarve(string hereR, string hereT)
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
                NpcProfile starve = adults[0], kin = adults[1];
                EnsureRel(starve, "sibling: " + kin.Name);
                EnsureRel(kin, "sibling: " + starve.Name);
                NpcNeeds.Clear(kin);
                kin.Sadness = kin.Anger = kin.Fear = 0;
                NpcSelfImage.Set(kin, NpcSelfImage.Protector, 80);
                LifeState ls = NpcSimStore.Life(starve);
                ls.Hunger = 89;
                NpcDayLife.DayHunger(new List<NpcProfile> { starve });
                bool hung = ls.Hunger >= 90;
                bool felt = kin.Sadness > 0 || kin.Fear > 0 || kin.Anger > 0;
                bool need = NpcNeeds.Has(kin) && kin.NeedCause == NpcPersonKin.CausePrefix + starve.Key;
                // Reason: CONNECT §20 — protector with food + care need shares a meal.
                NpcSimStore.Life(kin).Food = 2;
                // Reason: weak baseline so shared_food Shift(+4 trust) is measurable.
                NpcTiesRich.Set(kin, starve, 20, 30, 40, 5, 20, 40, "kin starve share");
                int aff0, trust0, r0, f0, fam0, o0;
                NpcTiesRich.Get(kin, starve, out aff0, out trust0, out r0, out f0, out fam0, out o0);
                int hungBefore = ls.Hunger;
                int shared = NpcPersonCycle.Run(kin, starve, "kin_seen");
                LifeState after = NpcSimStore.Life(kin);
                int aff1, trust1, r1, f1, fam1, o1;
                NpcTiesRich.Get(kin, starve, out aff1, out trust1, out r1, out f1, out fam1, out o1);
                bool fed = shared > 0 && after.Doing != null && after.Doing.IndexOf("sharing food") >= 0 &&
                           ls.Hunger < hungBefore;
                bool cleared = !NpcNeeds.Has(kin);
                bool bonded = trust1 > trust0;
                if (hung && felt && need && fed && cleared && bonded)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " hunger=" + hungBefore + "->" + ls.Hunger +
                                 " shared cleared trust=" + trust0 + "->" + trust1;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " hung=" + hung + " felt=" + felt + " need=" + need +
                             " fed=" + fed + " cleared=" + cleared + " bonded=" + bonded;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "kin_starve_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            return okTowns;
        }

        static void EnsureRel(NpcProfile p, string line)
        {
            if (p.Relations == null)
                p.Relations = new List<string>();
            for (int i = 0; i < p.Relations.Count; i++)
                if (string.Equals(p.Relations[i], line, System.StringComparison.OrdinalIgnoreCase))
                    return;
            p.Relations.Add(line);
        }
    }
}
