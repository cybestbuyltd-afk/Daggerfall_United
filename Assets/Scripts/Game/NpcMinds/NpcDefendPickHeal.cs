// NPC Minds - F-defend-close: second warm friend defends over first cold friend.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcDefendPickHeal
    {
        /// <summary>Among prefers warm second friend; RelationTo still names the cold first.</summary>
        public static int HealDefendClose(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            var rng = new System.Random(44);
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 3)
                    continue;
                NpcProfile p = null, cold = null, warm = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Protected || x.Occupation == "child")
                        continue;
                    if (p == null) { p = x; continue; }
                    if (cold == null) { cold = x; continue; }
                    warm = x;
                    break;
                }
                if (p == null || cold == null || warm == null)
                    continue;
                n++;
                if (p.Relations != null) p.Relations.Clear();
                // Reason: F-defend-close — cold listed first so RelationTo returns cold; Among must take warm.
                NpcProfileStore.SetRelation(p, "friend", cold.Name);
                NpcProfileStore.SetRelation(p, "friend", warm.Name);
                NpcTiesRich.Set(p, cold, 5, 10, 5, 20, 0, 0, "defend cold");
                NpcTiesRich.Set(cold, p, 5, 10, 5, 20, 0, 0, "defend cold back");
                NpcTiesRich.Set(p, warm, 55, 70, 60, 0, 10, 5, "defend warm");
                NpcTiesRich.Set(warm, p, 55, 70, 60, 0, 10, 5, "defend warm back");
                NpcProfile got = NpcDefendPick.Among(p, new List<NpcProfile> { p, cold, warm }, rng);
                string only = SocietySim.RelationTo(p, "friend");
                int hi = NpcTiesRich.BallotLean(p, warm) + NpcTiesRich.BallotLean(warm, p);
                int lo = NpcTiesRich.BallotLean(p, cold) + NpcTiesRich.BallotLean(cold, p);
                bool ok = got == warm && only == cold.Name && hi > lo;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + "->" + warm.Name + " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " got=" + (got != null ? got.Name : "?") +
                             " only=" + only + " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "defend_close_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-avenge-close — second family row still mourns the dead.
            return okTowns + NpcAvengeCloseHeal.HealAvengeClose(hereR, hereT);
        }
    }
}
