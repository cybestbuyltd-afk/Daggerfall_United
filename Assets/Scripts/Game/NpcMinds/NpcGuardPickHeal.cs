// NPC Minds - F-guard-pick: warmer friend defends first.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcGuardPickHeal
    {
        /// <summary>Defender prefers warm lean over cold lean (both Close+brave).</summary>
        public static int HealGuardPick(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            int day = NpcWorldStore.Today();
            var rng = new System.Random(11);
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 4)
                    continue;
                NpcProfile bully = null, victim = null, warm = null, cold = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child")
                        continue;
                    if (bully == null) { bully = x; continue; }
                    if (victim == null) { victim = x; continue; }
                    if (warm == null) { warm = x; continue; }
                    cold = x;
                    break;
                }
                if (bully == null || victim == null || warm == null || cold == null)
                    continue;
                n++;
                NpcProfileStore.SetRelation(warm, "friend", victim.Name);
                NpcProfileStore.SetRelation(cold, "friend", victim.Name);
                // Reason: F-guard-pick — earlier heals mark LastBondDay; probe a free day.
                int probe = day + 1000;
                NpcSimStore.Life(warm).Courage = 70;
                NpcSimStore.Life(cold).Courage = 70;
                NpcSimStore.Life(warm).LastBondDay = 0;
                NpcSimStore.Life(cold).LastBondDay = 0;
                NpcTiesRich.Set(warm, victim, 55, 60, 50, 0, 10, 5, "guard pick warm");
                NpcTiesRich.Set(victim, warm, 55, 60, 50, 0, 10, 5, "guard pick warm back");
                NpcTiesRich.Set(cold, victim, 5, 10, 5, 20, 0, 0, "guard pick cold");
                NpcTiesRich.Set(victim, cold, 5, 10, 5, 20, 0, 0, "guard pick cold back");
                var live = new List<NpcProfile> { bully, victim, warm, cold };
                NpcProfile got = NpcGuardPick.Defender(bully, victim, live, probe, rng);
                int hi = NpcTiesRich.BallotLean(warm, victim) + NpcTiesRich.BallotLean(victim, warm);
                int lo = NpcTiesRich.BallotLean(cold, victim) + NpcTiesRich.BallotLean(victim, cold);
                bool ok = got == warm && hi > lo;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + warm.Name + "->" + victim.Name + " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " got=" + (got != null ? got.Name : "?") + " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "guard_pick_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-witch-any — cold lean when no odd marks.
            return okTowns + NpcWitchAnyHeal.HealWitchAny(hereR, hereT);
        }
    }
}
