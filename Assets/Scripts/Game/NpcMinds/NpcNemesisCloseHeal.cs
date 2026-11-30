// NPC Minds - F-nemesis-close: warm second friend is the avenger, not cold first.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcNemesisCloseHeal
    {
        /// <summary>Among prefers warm second friend; RelationTo still names the cold first.</summary>
        public static int HealNemesisClose(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            var rng = new System.Random(46);
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 3)
                    continue;
                NpcProfile victim = null, cold = null, warm = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Protected || x.Occupation == "child")
                        continue;
                    if (NpcRomance.IsBonded(x))
                        continue;
                    if (victim == null) { victim = x; continue; }
                    if (cold == null) { cold = x; continue; }
                    warm = x;
                    break;
                }
                if (victim == null || cold == null || warm == null)
                    continue;
                n++;
                if (victim.Relations != null) victim.Relations.Clear();
                // Reason: F-nemesis-close — cold first so RelationTo/last-loop would miss warm.
                NpcProfileStore.SetRelation(cold, "friend", victim.Name);
                NpcProfileStore.SetRelation(warm, "friend", victim.Name);
                NpcProfileStore.SetRelation(victim, "friend", cold.Name);
                NpcProfileStore.SetRelation(victim, "friend", warm.Name);
                NpcTiesRich.Set(victim, cold, 5, 10, 5, 20, 0, 0, "nemesis cold");
                NpcTiesRich.Set(cold, victim, 5, 10, 5, 20, 0, 0, "nemesis cold back");
                NpcTiesRich.Set(victim, warm, 55, 70, 60, 0, 10, 5, "nemesis warm");
                NpcTiesRich.Set(warm, victim, 55, 70, 60, 0, 10, 5, "nemesis warm back");
                NpcProfile got = NpcNemesisPick.Among(victim, new List<NpcProfile> { victim, cold, warm }, rng);
                string only = SocietySim.RelationTo(victim, "friend");
                int hi = NpcTiesRich.BallotLean(victim, warm) + NpcTiesRich.BallotLean(warm, victim);
                int lo = NpcTiesRich.BallotLean(victim, cold) + NpcTiesRich.BallotLean(cold, victim);
                bool ok = got == warm && only == cold.Name && hi > lo;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + victim.Name + "->" + warm.Name + " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " got=" + (got != null ? got.Name : "?") +
                             " only=" + only + " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "nemesis_close_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-where-close — second friend still knows whereabouts.
            return okTowns + NpcWhereCloseHeal.HealWhereClose(hereR, hereT);
        }
    }
}
