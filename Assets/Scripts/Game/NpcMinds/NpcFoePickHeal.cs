// NPC Minds - F-foe-pick: colder labeled foe is confronted first.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcFoePickHeal
    {
        /// <summary>Among picks cold lean over warm lean (both enemy-labeled).</summary>
        public static int HealFoePick(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            var rng = new System.Random(31);
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 3)
                    continue;
                NpcProfile a = null, cold = null, warm = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    // Reason: F-foe-pick — Among skips Protected; heal must too or only warm survives.
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child" || x.Protected)
                        continue;
                    if (a == null) { a = x; continue; }
                    if (cold == null) { cold = x; continue; }
                    warm = x;
                    break;
                }
                if (a == null || cold == null || warm == null)
                    continue;
                n++;
                // Reason: F-foe-pick — clear so SetRelation is not blocked by spouse/kin Bond on that name.
                if (a.Relations != null) a.Relations.Clear();
                // Reason: F-foe-pick — warm enemy listed first so RelationTo would pick warm; Among must take cold.
                NpcProfileStore.SetRelation(a, "enemy", warm.Name);
                NpcProfileStore.SetRelation(a, "rival", cold.Name);
                NpcTiesRich.Set(a, warm, 40, 45, 40, 5, 5, 0, "foe pick warm");
                NpcTiesRich.Set(a, cold, 0, 5, 0, 45, 0, 0, "foe pick cold");
                NpcProfile got = NpcFoePick.Among(a, new List<NpcProfile> { a, cold, warm }, rng);
                int lo = NpcTiesRich.BallotLean(a, cold);
                int hi = NpcTiesRich.BallotLean(a, warm);
                bool ok = got == cold && lo < hi;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + a.Name + "->" + cold.Name + " lo=" + lo + " hi=" + hi;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " got=" + (got != null ? got.Name : "?") + " lo=" + lo + " hi=" + hi;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "foe_pick_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-witch-foe — Accusation prefers cold labeled foe.
            return okTowns + NpcWitchFoeHeal.HealWitchFoe(hereR, hereT);
        }
    }
}
