// NPC Minds - F-liar-pick: warmer lean covers for the culprit.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcLiarPickHeal
    {
        /// <summary>Protector prefers warm lean over cold lean.</summary>
        public static int HealLiarPick(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            var rng = new System.Random(19);
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 3)
                    continue;
                NpcProfile culprit = null, warm = null, cold = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child")
                        continue;
                    if (culprit == null) { culprit = x; continue; }
                    if (warm == null) { warm = x; continue; }
                    cold = x;
                    break;
                }
                if (culprit == null || warm == null || cold == null)
                    continue;
                n++;
                NpcTiesRich.Set(warm, culprit, 55, 60, 50, 0, 10, 5, "liar pick warm");
                NpcTiesRich.Set(culprit, warm, 55, 60, 50, 0, 10, 5, "liar pick warm back");
                NpcTiesRich.Set(cold, culprit, 5, 10, 5, 20, 0, 0, "liar pick cold");
                NpcTiesRich.Set(culprit, cold, 5, 10, 5, 20, 0, 0, "liar pick cold back");
                NpcProfile got = NpcLiarPick.Protector(culprit, new List<NpcProfile> { cold, warm }, rng);
                int hi = NpcTiesRich.BallotLean(warm, culprit) + NpcTiesRich.BallotLean(culprit, warm);
                int lo = NpcTiesRich.BallotLean(cold, culprit) + NpcTiesRich.BallotLean(culprit, cold);
                bool ok = got == warm && hi > lo;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + warm.Name + "->" + culprit.Name + " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " got=" + (got != null ? got.Name : "?") + " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "liar_pick_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-party-pick — warmer companion; chance rises with lean.
            return okTowns + NpcPartyPickHeal.HealPartyPick(hereR, hereT);
        }
    }
}
