// NPC Minds - F-neighbour-ties: WorldEvents pair labels deepen TiesRich.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcNeighbourTiesHeal
    {
        /// <summary>Friend pair raises aff; rival pair raises fear.</summary>
        public static int HealNeighbourTies(string hereR, string hereT)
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
                if (folk == null || folk.Count < 2)
                    continue;
                NpcProfile a = null, b = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child")
                        continue;
                    if (a == null) { a = x; continue; }
                    b = x;
                    break;
                }
                if (a == null || b == null)
                    continue;
                n++;
                NpcTiesRich.Set(a, b, 10, 20, 20, 5, 0, 0, "neighbour ties heal base");
                NpcTiesRich.Set(b, a, 10, 20, 20, 5, 0, 0, "neighbour ties heal base back");
                int aff0, trust0, respect0, fear0, fam0, oblig0;
                NpcTiesRich.Get(a, b, out aff0, out trust0, out respect0, out fear0, out fam0, out oblig0);
                WorldEvents.ApplyNeighbour("friend", a, b, new System.Random(n * 13));
                int affF, trustF, respectF, fearF, famF, obligF;
                NpcTiesRich.Get(a, b, out affF, out trustF, out respectF, out fearF, out famF, out obligF);
                NpcTiesRich.Set(a, b, 10, 20, 20, 5, 0, 0, "neighbour ties heal rival base");
                NpcTiesRich.Set(b, a, 10, 20, 20, 5, 0, 0, "neighbour ties heal rival back");
                int fearR0, junk;
                NpcTiesRich.Get(a, b, out junk, out junk, out junk, out fearR0, out junk, out junk);
                WorldEvents.ApplyNeighbour("rival", a, b, new System.Random(n * 17));
                int fearR;
                NpcTiesRich.Get(a, b, out junk, out junk, out junk, out fearR, out junk, out junk);
                bool ok = affF > aff0 && fearR > fearR0;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + a.Name + "+" + b.Name +
                                 " friendAff=" + aff0 + "->" + affF + " rivalFear=" + fearR0 + "->" + fearR;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " friendAff=" + aff0 + "->" + affF + " rivalFear=" + fearR0 + "->" + fearR;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "neighbour_ties_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-party-ties — adventure return deepens TiesRich both ways.
            return okTowns + NpcPartyTiesHeal.HealPartyTies(hereR, hereT);
        }
    }
}
