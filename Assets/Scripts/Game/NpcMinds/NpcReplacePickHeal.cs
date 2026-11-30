// NPC Minds - F-replace-pick: essential succession prefers ambitious warm-to-dead, not first Find.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcReplacePickHeal
    {
        /// <summary>AmongReplacers picks warm ambitious; cold idle listed first so Find would lose.</summary>
        public static int HealReplacePick(string hereR, string hereT)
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
                NpcProfile dead = null, cold = null, warm = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Protected || x.Occupation == "child")
                        continue;
                    if (dead == null) { dead = x; continue; }
                    if (cold == null) { cold = x; continue; }
                    warm = x;
                    break;
                }
                if (dead == null || cold == null || warm == null)
                    continue;
                n++;
                dead.Occupation = "guard";
                cold.Occupation = "labourer";
                warm.Occupation = "labourer";
                cold.Status = "home";
                warm.Status = "home";
                LifeState lc = NpcSimStore.Life(cold);
                LifeState lw = NpcSimStore.Life(warm);
                lc.Ambition = 30;
                lw.Ambition = 80;
                lc.IdleDays = 3;
                lw.IdleDays = 3;
                NpcTiesRich.Set(cold, dead, 5, 10, 5, 30, 0, 0, "replace cold");
                NpcTiesRich.Set(dead, cold, 5, 10, 5, 30, 0, 0, "replace cold back");
                NpcTiesRich.Set(warm, dead, 55, 70, 60, 0, 5, 0, "replace warm");
                NpcTiesRich.Set(dead, warm, 55, 70, 60, 0, 5, 0, "replace warm back");
                var pool = new List<NpcProfile> { cold, warm, dead };
                NpcProfile got = NpcSuccession.AmongReplacers(dead, pool);
                int hi = NpcTiesRich.BallotLean(warm, dead);
                int lo = NpcTiesRich.BallotLean(cold, dead);
                bool ok = got == warm && lw.Ambition > lc.Ambition && hi > lo;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + warm.Name + " amb=" + lw.Ambition +
                                 " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " got=" + (got != null ? got.Name : "?") +
                             " ambW=" + lw.Ambition + " ambC=" + lc.Ambition +
                             " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "replace_pick_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: keep SocietyDay heal chain — next living-society gap after replace-pick.
            return okTowns + NpcFoodLevyHeal.HealFoodLevy(hereR, hereT);
        }
    }
}
