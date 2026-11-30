// NPC Minds - F-avenge-close: second family row still gets avenge need.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcAvengeCloseHeal
    {
        /// <summary>Avenge sets Need when dead is second family; RelationTo still names first.</summary>
        public static int HealAvengeClose(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            var rng = new System.Random(45);
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 3)
                    continue;
                NpcProfile dead = null, kin = null, decoy = null;
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x == null || x.Occupation == "child")
                        continue;
                    if (dead == null) { dead = x; continue; }
                    if (decoy == null) { decoy = x; continue; }
                    kin = x;
                    break;
                }
                if (dead == null || kin == null || decoy == null)
                    continue;
                n++;
                if (kin.Relations != null) kin.Relations.Clear();
                // Reason: F-avenge-close — decoy listed first so RelationTo misses dead; Is must still see kin.
                NpcProfileStore.SetRelation(kin, "family", decoy.Name);
                NpcProfileStore.SetRelation(kin, "family", dead.Name);
                kin.NeedKind = "";
                kin.NeedText = "";
                kin.NeedFoe = "";
                kin.NeedQuest = "";
                kin.Status = "home";
                string only = SocietySim.RelationTo(kin, "family");
                NpcNeeds.Avenge(dead, new List<NpcProfile> { dead, decoy, kin }, "the wilds", rng);
                bool ok = NpcNeeds.Has(kin) && only == decoy.Name && NpcClose.Is(kin, dead);
                if (ok)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + kin.Name + " need=" + kin.NeedKind + " for=" + dead.Name;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " has=" + NpcNeeds.Has(kin) + " only=" + only +
                             " close=" + NpcClose.Is(kin, dead);
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "avenge_close_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            // Reason: F-nemesis-close — warmest close becomes the hunter.
            return okTowns + NpcNemesisCloseHeal.HealNemesisClose(hereR, hereT);
        }
    }
}
