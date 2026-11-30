// NPC Minds - F-join-kin: SoftKids / TryJoinKin prefer warm parent roof, not first Find.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcJoinKinHeal
    {
        /// <summary>AmongParents picks warm parent; cold listed first with room.</summary>
        public static int HealJoinKin(string hereR, string hereT)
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
                NpcProfile kid = null, cold = null, warm = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || x.Protected || x.Status == "dead" || x.Status == "exiled")
                        continue;
                    if (kid == null) { kid = x; continue; }
                    if (cold == null) { cold = x; continue; }
                    warm = x;
                    break;
                }
                if (kid == null || cold == null || warm == null)
                    continue;
                n++;
                int coldHome = 9200 + (n % 400);
                int warmHome = 9600 + (n % 400);
                kid.Occupation = "child";
                kid.HomeKey = 0;
                kid.HomeName = "";
                kid.Status = "home";
                cold.Occupation = "farmer";
                warm.Occupation = "farmer";
                cold.HomeKey = coldHome;
                warm.HomeKey = warmHome;
                cold.HomeName = cold.Name + "'s house";
                warm.HomeName = warm.Name + "'s house";
                cold.Status = "home";
                warm.Status = "home";
                NpcProfileStore.SetRelation(kid, "parent", cold.Name);
                NpcProfileStore.SetRelation(kid, "parent", warm.Name);
                NpcProfileStore.SetRelation(cold, "child", kid.Name);
                NpcProfileStore.SetRelation(warm, "child", kid.Name);
                NpcTiesRich.Set(kid, cold, 5, 10, 5, 30, 0, 0, "join cold");
                NpcTiesRich.Set(cold, kid, 5, 10, 5, 30, 0, 0, "join cold back");
                NpcTiesRich.Set(kid, warm, 55, 70, 60, 0, 20, 0, "join warm");
                NpcTiesRich.Set(warm, kid, 55, 70, 60, 0, 20, 0, "join warm back");
                var pool = new List<NpcProfile> { cold, warm, kid };
                NpcProfile got = NpcHomes.AmongParents(kid, pool);
                int moved = NpcHomes.SoftKids(pool);
                int hi = NpcTiesRich.BallotLean(kid, warm);
                int lo = NpcTiesRich.BallotLean(kid, cold);
                bool ok = got == warm && moved > 0 && kid.HomeKey == warmHome && hi > lo;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + kid.Name + "->" + warm.Name +
                                 " home=" + kid.HomeKey + " hi=" + hi + " lo=" + lo;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " got=" + (got != null ? got.Name : "?") +
                             " moved=" + moved + " home=" + kid.HomeKey +
                             " hi=" + hi + " lo=" + lo;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "join_kin_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            return okTowns + NpcGrowParentHeal.HealGrowParent(hereR, hereT);
        }
    }
}
