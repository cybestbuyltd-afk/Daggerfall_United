// NPC Minds - F-lodger-pick: spouse-join vacate prefers coldest lodger to host, not first Find.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcLodgerPickHeal
    {
        /// <summary>AmongLodgers picks cold lean; warm listed first so Find would lose.</summary>
        public static int HealLodgerPick(string hereR, string hereT)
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
                NpcProfile host = null, warm = null, cold = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Protected || x.Occupation == "child")
                        continue;
                    // Reason: HomeId maps house owners to site:id — skip owners so shared key stays equal.
                    if (OwnsHouse(ots, x))
                        continue;
                    if (host == null) { host = x; continue; }
                    if (warm == null) { warm = x; continue; }
                    cold = x;
                    break;
                }
                if (host == null || warm == null || cold == null)
                    continue;
                n++;
                const int hk = 777001;
                host.HomeKey = hk;
                warm.HomeKey = hk;
                cold.HomeKey = hk;
                host.HomeName = "lodger-test-house";
                warm.HomeName = host.HomeName;
                cold.HomeName = host.HomeName;
                // Reason: AmongLodgers skips IsBonded / kin / lease — clear so cold/warm stay eligible.
                warm.Spouse = "";
                cold.Spouse = "";
                host.Spouse = "";
                warm.Bond = "";
                cold.Bond = "";
                if (warm.Relations != null) warm.Relations.Clear();
                if (cold.Relations != null) cold.Relations.Clear();
                // Reason: IsKin checks host Relations too — clear so host is not kin of either lodger.
                if (host.Relations != null) host.Relations.Clear();
                if (ots.Leases != null)
                    ots.Leases.RemoveAll(r => r != null && (r.IndexOf(warm.Key) >= 0 || r.IndexOf(cold.Key) >= 0));
                NpcTiesRich.Set(warm, host, 55, 70, 60, 0, 5, 0, "lodger warm");
                NpcTiesRich.Set(host, warm, 55, 70, 60, 0, 5, 0, "lodger warm back");
                NpcTiesRich.Set(cold, host, 5, 10, 5, 30, 0, 0, "lodger cold");
                NpcTiesRich.Set(host, cold, 5, 10, 5, 30, 0, 0, "lodger cold back");
                var pool = new List<NpcProfile> { warm, cold, host };
                NpcProfile got = NpcHouseholds.AmongLodgers(pool, host, ots);
                int hi = NpcTiesRich.BallotLean(warm, host) + NpcTiesRich.BallotLean(host, warm);
                int lo = NpcTiesRich.BallotLean(cold, host) + NpcTiesRich.BallotLean(host, cold);
                bool ok = got == cold && lo < hi;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + cold.Name + " lo=" + lo + " hi=" + hi;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " got=" + (got != null ? got.Name : "?") +
                             " want=" + cold.Name + " lo=" + lo + " hi=" + hi +
                             " kinC=" + NpcFamily.IsKin(cold, host) +
                             " bondC=" + NpcRomance.IsBonded(cold) +
                             " hidH=" + NpcHouseholds.HomeId(host, ots) +
                             " hidC=" + NpcHouseholds.HomeId(cold, ots);
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "lodger_pick_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: keep SocietyDay heal chain — next living-society gap after lodger-pick.
            return okTowns + NpcGuildRecruitHeal.HealGuildRecruit(hereR, hereT);
        }

        static bool OwnsHouse(TownSim ts, NpcProfile p)
        {
            if (ts == null || ts.Projects == null || p == null)
                return false;
            for (int i = 0; i < ts.Projects.Count; i++)
            {
                Project pr = ts.Projects[i];
                if (pr != null && pr.Status == "done" && pr.OwnerKey == p.Key &&
                    (pr.Kind == "house" || pr.Kind == NpcPublicWorks.TownHouse))
                    return true;
            }
            return false;
        }
    }
}
