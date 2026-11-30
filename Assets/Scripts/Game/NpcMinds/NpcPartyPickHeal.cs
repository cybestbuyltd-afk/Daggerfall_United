// NPC Minds - F-party-pick: warmer companion preferred; chance rises with lean.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcPartyPickHeal
    {
        /// <summary>Mate picks warm; Chance(warm) &gt; Chance(cold).</summary>
        public static int HealPartyPick(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            var rng = new System.Random(21);
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 3)
                    continue;
                NpcProfile lead = null, warm = null, cold = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child")
                        continue;
                    if (lead == null) { lead = x; continue; }
                    if (warm == null) { warm = x; continue; }
                    cold = x;
                    break;
                }
                if (lead == null || warm == null || cold == null)
                    continue;
                n++;
                NpcTiesRich.Set(lead, warm, 55, 60, 50, 0, 10, 5, "party pick warm");
                NpcTiesRich.Set(warm, lead, 55, 60, 50, 0, 10, 5, "party pick warm back");
                NpcTiesRich.Set(lead, cold, 5, 10, 5, 20, 0, 0, "party pick cold");
                NpcTiesRich.Set(cold, lead, 5, 10, 5, 20, 0, 0, "party pick cold back");
                NpcProfile got = NpcPartyPick.Mate(lead, new List<NpcProfile> { cold, warm }, rng);
                int hi = NpcPartyPick.Chance(lead, warm);
                int lo = NpcPartyPick.Chance(lead, cold);
                bool ok = got == warm && hi > lo;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + warm.Name + "->" + lead.Name + " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " got=" + (got != null ? got.Name : "?") + " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "party_pick_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-meet-starter — warm-partner folk start meets.
            return okTowns + NpcMeetStartHeal.HealMeetStart(hereR, hereT);
        }
    }
}
