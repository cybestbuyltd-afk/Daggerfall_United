// NPC Minds - F-bonds-ties-rich: Bonds Feed keeps TiesRich dimensions.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcBondsTiesHeal
    {
        /// <summary>Hungry kin + helper meal → rich respect/fam/oblig survive Feed Shift.</summary>
        public static int HealBondsTies(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            int day = NpcWorldStore.Today();
            System.Random rng = new System.Random(day + 17);
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 2)
                    continue;
                NpcProfile helper = null, hungry = null;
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
                        if (!SocietySim.CanAct(b))
                            continue;
                        helper = a;
                        hungry = b;
                        break;
                    }
                    if (helper != null)
                        break;
                }
                if (helper == null || hungry == null)
                    continue;
                n++;
                LifeState lh = NpcSimStore.Life(helper);
                LifeState lb = NpcSimStore.Life(hungry);
                lh.LastBondDay = day - 1;
                lb.LastBondDay = day - 1;
                lh.Food = 5;
                lh.Generosity = 70;
                lh.Empathy = 60;
                helper.Gold = 50;
                lb.Food = 0;
                lb.Hunger = 80;
                hungry.Gold = 5;
                NpcTiesRich.Set(hungry, helper, 40, 70, 65, 5, 55, 40, "bonds ties heal baseline");
                NpcTiesRich.Set(helper, hungry, 30, 60, 60, 5, 50, 35, "bonds ties heal helper");
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                List<NpcProfile> live = new List<NpcProfile>();
                live.Add(helper);
                live.Add(hungry);
                NpcBonds.HealFeedOnce(ot, hungry, live, day, rng);
                int aff, trust, respect, fear, fam, oblig;
                NpcTiesRich.Get(hungry, helper, out aff, out trust, out respect, out fear, out fam, out oblig);
                bool fed = lb.Hunger < 80 || lh.Food < 5 || hungry.Gold > 5;
                bool richKept = respect >= 60 && fam >= 50 && oblig >= 35;
                if (fed && richKept)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + helper.Name + " fed " + hungry.Name +
                                 " r=" + respect + " f=" + fam + " o=" + oblig;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " fed=" + fed + " r=" + respect + " f=" + fam +
                             " o=" + oblig + " hung=" + lb.Hunger;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "bonds_ties_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-reliable-loan — asker Reliable must tip RefuseLoan.
            return okTowns + NpcReliableLoanHeal.HealReliableLoan(hereR, hereT);
        }
    }
}
