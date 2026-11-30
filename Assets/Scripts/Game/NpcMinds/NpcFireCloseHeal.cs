// NPC Minds - F-fire-close: second friend still counts as close to a fire victim.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcFireCloseHeal
    {
        /// <summary>SoftBondName sees second friend; RelationTo still names first.</summary>
        public static int HealFireClose(string hereR, string hereT)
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
                NpcProfile p = null, first = null, victim = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || !SocietySim.CanAct(x) || x.Occupation == "child")
                        continue;
                    if (p == null) { p = x; continue; }
                    if (first == null) { first = x; continue; }
                    victim = x;
                    break;
                }
                if (p == null || first == null || victim == null)
                    continue;
                n++;
                if (p.Relations != null) p.Relations.Clear();
                // Reason: F-fire-close — first friend listed first; victim is second friend only.
                NpcProfileStore.SetRelation(p, "friend", first.Name);
                NpcProfileStore.SetRelation(p, "friend", victim.Name);
                string only = SocietySim.RelationTo(p, "friend");
                bool soft = NpcClose.SoftBondName(p, victim.Name);
                bool ok = soft && only == first.Name && only != victim.Name;
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + "->" + victim.Name + " soft=True";
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " soft=" + soft + " only=" + only;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "fire_close_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-wed-feel — second friend shares wedding joy.
            return okTowns + NpcWedFeelHeal.HealWedFeel(hereR, hereT);
        }
    }
}
