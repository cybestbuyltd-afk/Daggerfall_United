// NPC Minds - F-lease-host: evidence Reli/Ambition ranks the spare-roof landlord ahead of list-first.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcLeaseHostHeal
    {
        public static int HealLeaseHost(string hereR, string hereT)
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
                NpcProfile cold = null, warm = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || x.Occupation == "child")
                        continue;
                    if (cold == null) { cold = x; continue; }
                    warm = x;
                    break;
                }
                if (cold == null || warm == null)
                    continue;
                n++;
                Roof(cold, 40, 20);
                Roof(warm, 70, 80);
                List<string> saved = ots.Leases;
                ots.Leases = new List<string>();
                var pool = new List<NpcProfile> { cold, warm };
                NpcProfile host = NpcLeaseHostPick.Among(pool, ots);
                ots.Leases = saved;
                int hi = NpcLeaseHostPick.Score(warm);
                int lo = NpcLeaseHostPick.Score(cold);
                bool ok = host == warm && hi > lo;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + warm.Name + " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " host=" + (host != null ? host.Name : "?") + " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "lease_host_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            return okTowns;
        }

        static void Roof(NpcProfile p, int reli, int ambition)
        {
            p.Status = "home";
            p.HomeKey = p.HomeKey != 0 ? p.HomeKey : 5;
            LifeState l = NpcSimStore.Life(p);
            l.Reliable = reli;
            l.Ambition = ambition;
        }
    }
}
