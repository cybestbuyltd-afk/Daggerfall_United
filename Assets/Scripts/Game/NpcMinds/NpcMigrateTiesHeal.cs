// NPC Minds - F-migrate-ties: PickDest tipped by TiesRich to folk in destination.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcMigrateTiesHeal
    {
        /// <summary>Same migrant: high-tie town DestScore &gt; low-tie town DestScore.</summary>
        public static int HealMigrateTies(string hereR, string hereT)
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
                if (folk == null || folk.Count < 1)
                    continue;
                NpcProfile migrant = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child")
                        continue;
                    migrant = x;
                    break;
                }
                if (migrant == null)
                    continue;
                List<NpcWorldMap.Town> map = NpcWorldMap.Near(ots.Region, ots.Town, 12, 80);
                if (map == null || map.Count < 1)
                    continue;
                NpcWorldMap.Town dest = null;
                NpcProfile friend = null;
                for (int i = 0; i < map.Count; i++)
                {
                    NpcWorldMap.Town c = map[i];
                    if (c == null || (c.Region == ots.Region && c.Name == ots.Town))
                        continue;
                    List<NpcProfile> df = NpcProfileStore.AllInTown(c.Region, c.Name);
                    if (df == null || df.Count < 1) continue;
                    dest = c;
                    friend = df[0];
                    break;
                }
                if (dest == null || friend == null)
                    continue;
                n++;
                // Reason: wipe prior heal ties in dest so max BallotLean is only the friend under test.
                List<NpcProfile> destFolk = NpcProfileStore.AllInTown(dest.Region, dest.Name);
                if (destFolk != null)
                {
                    for (int j = 0; j < destFolk.Count; j++)
                    {
                        NpcProfile o = destFolk[j];
                        if (o == null || o.Key == migrant.Key) continue;
                        NpcTiesRich.Set(migrant, o, 0, 0, 0, 0, 0, 0, "migrate ties heal clear");
                    }
                }
                // Reason: same destination — only TiesRich changes so town purse/distance cannot mask the tip.
                NpcTiesRich.Set(migrant, friend, 20, 70, 80, 0, 10, 5, "migrate ties heal high");
                int hi = NpcMigration.DestScore(migrant, dest, "work", 0);
                NpcTiesRich.Set(migrant, friend, 0, 15, 10, 20, 0, 0, "migrate ties heal low");
                int lo = NpcMigration.DestScore(migrant, dest, "work", 0);
                if (hi > lo)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + migrant.Name + "->" + dest.Name +
                                 " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "migrate_ties_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-court-ties — Courtship picks by TiesRich, not random.
            return okTowns + NpcCourtTiesHeal.HealCourtTies(hereR, hereT);
        }
    }
}
