// NPC Minds - F-close-scan: second friend row still counts as Close.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcCloseHeal
    {
        /// <summary>Is true for second friend when RelationTo would only see the first.</summary>
        public static int HealClose(string hereR, string hereT)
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
                NpcProfile a = null, first = null, second = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child")
                        continue;
                    if (a == null) { a = x; continue; }
                    if (first == null) { first = x; continue; }
                    second = x;
                    break;
                }
                if (a == null || first == null || second == null)
                    continue;
                n++;
                if (a.Relations != null) a.Relations.Clear();
                // Reason: F-close-scan — RelationTo(friend) returns first; Is must still see second.
                NpcProfileStore.SetRelation(a, "friend", first.Name);
                NpcProfileStore.SetRelation(a, "friend", second.Name);
                string onlyFirst = SocietySim.RelationTo(a, "friend");
                bool seesSecond = NpcClose.Is(a, second);
                bool foeOk = !NpcClose.Foe(a, second);
                NpcProfileStore.SetRelation(a, "enemy", second.Name);
                bool foeNow = NpcClose.Foe(a, second);
                bool ok = onlyFirst == first.Name && seesSecond && foeOk && foeNow;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + a.Name + " first=" + first.Name + " second=" + second.Name;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " only=" + onlyFirst + " sees2=" + seesSecond + " foe=" + foeNow;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "close_scan_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-tell-close — TellFamily reaches second friend.
            return okTowns + NpcTellCloseHeal.HealTellClose(hereR, hereT);
        }
    }
}
