// NPC Minds - F-meet-starter: warm-partner folk start meets.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcMeetStartHeal
    {
        /// <summary>Starter prefers the person with a warmer free partner.</summary>
        public static int HealMeetStart(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "", bad = "";   // bad: the first town that did not pass, and why
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            int day = NpcWorldStore.Today();
            var rng = new System.Random(23);
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 4)
                    continue;
                NpcProfile eager = null, lonely = null, warm = null, cold = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child")
                        continue;
                    if (eager == null) { eager = x; continue; }
                    if (lonely == null) { lonely = x; continue; }
                    if (warm == null) { warm = x; continue; }
                    cold = x;
                    break;
                }
                if (eager == null || lonely == null || warm == null || cold == null)
                    continue;
                n++;
                int probe = day + 2000;
                NpcSimStore.Life(eager).LastBondDay = 0;
                NpcSimStore.Life(lonely).LastBondDay = 0;
                NpcSimStore.Life(warm).LastBondDay = 0;
                NpcSimStore.Life(cold).LastBondDay = 0;
                NpcTiesRich.Set(eager, warm, 55, 60, 50, 0, 10, 5, "meet start warm");
                NpcTiesRich.Set(warm, eager, 55, 60, 50, 0, 10, 5, "meet start warm back");
                NpcTiesRich.Set(lonely, cold, 5, 10, 5, 20, 0, 0, "meet start cold");
                NpcTiesRich.Set(cold, lonely, 5, 10, 5, 20, 0, 0, "meet start cold back");
                var live = new List<NpcProfile> { eager, lonely, warm, cold };
                NpcProfile got = NpcMeetStart.Starter(live, probe, rng);
                int hi = NpcTiesRich.BallotLean(eager, warm) + NpcTiesRich.BallotLean(warm, eager);
                int lo = NpcTiesRich.BallotLean(lonely, cold) + NpcTiesRich.BallotLean(cold, lonely);
                // Reason: F-meet-starter — either end of a warm pair may start the meet.
                bool ok = (got == eager || got == warm) && hi > lo;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + got.Name + " hi=" + hi + " lo=" + lo;
                }
                else if (bad.Length == 0)
                    bad = ots.Town + " got=" + (got != null ? got.Name : "?") + " hi=" + hi + " lo=" + lo +
                          " eager=" + eager.Name + " warm=" + warm.Name;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "meet_start_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample + " bad=" + bad +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-suspect-pick — cold lean from victim looks guiltier.
            return okTowns + NpcSuspectPickHeal.HealSuspectPick(hereR, hereT);
        }
    }
}
