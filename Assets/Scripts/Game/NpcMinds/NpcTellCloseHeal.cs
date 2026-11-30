// NPC Minds - F-tell-close: TellFamily reaches a second friend row.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcTellCloseHeal
    {
        /// <summary>Second friend gets TellFamily memory while RelationTo only names the first.</summary>
        public static int HealTellClose(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "", bad = "";   // bad: the first town that did not pass, and why
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 3)
                    continue;
                NpcProfile p = null, first = null, second = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || x.Status == "dead" || x.Occupation == "child")
                        continue;
                    if (p == null) { p = x; continue; }
                    if (first == null) { first = x; continue; }
                    second = x;
                    break;
                }
                if (p == null || first == null || second == null)
                    continue;
                n++;
                if (p.Relations != null) p.Relations.Clear();
                if (first.Relations != null) first.Relations.Clear();
                if (second.Relations != null) second.Relations.Clear();
                // Reason: F-tell-close — friends list p; RelationTo on them is first-only for other ties.
                NpcProfileStore.SetRelation(first, "friend", p.Name);
                NpcProfileStore.SetRelation(second, "friend", "OtherTownsperson");
                NpcProfileStore.SetRelation(second, "friend", p.Name);
                string marker = "tell-close-" + ots.Town;
                if (first.Memories != null) first.Memories.RemoveAll(m => m != null && m.Contains("tell-close-"));
                if (second.Memories != null) second.Memories.RemoveAll(m => m != null && m.Contains("tell-close-"));
                SocietySim.TellFamily(p, new List<NpcProfile> { p, first, second }, marker);
                bool got1 = first.Memories != null && first.Memories.Exists(m => m != null && m.Contains(marker));
                bool got2 = second.Memories != null && second.Memories.Exists(m => m != null && m.Contains(marker));
                string only = SocietySim.RelationTo(second, "friend");
                bool ok = got1 && got2 && only == "OtherTownsperson";
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " ->" + first.Name + "+" + second.Name;
                }
                else if (bad.Length == 0)
                    bad = ots.Town + " g1=" + got1 + " g2=" + got2 + " only=" + only +
                          " p=" + p.Status + " first=" + first.Status + " second=" + second.Status;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "tell_close_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample + " bad=" + bad +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-healer-pick — warm healer sought first.
            return okTowns + NpcHealerPickHeal.HealHealerPick(hereR, hereT);
        }
    }
}
