// NPC Minds - F-person-cycle: plant kin cue; assert no-LLM cycle Act+Reflect.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcPersonCycleHeal
    {
        /// <summary>F-person-cycle: injured brother + protector sibling → ask_help cycle without LLM.</summary>
        public static int HealPersonCycle(string hereR, string hereT)
        {
            int n = 0, okTowns = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            int day = NpcWorldStore.Today();
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 6)
                    continue;
                List<NpcProfile> adults = new List<NpcProfile>();
                for (int i = 0; i < folk.Count && adults.Count < 2; i++)
                {
                    NpcProfile c = folk[i];
                    if (c != null && c.Status != "dead" && c.Occupation != "child")
                        adults.Add(c);
                }
                if (adults.Count < 2)
                    continue;
                n++;
                NpcProfile hurt = adults[0], kin = adults[1];
                EnsureRel(hurt, "sibling: " + kin.Name);
                EnsureRel(kin, "sibling: " + hurt.Name);
                NpcNeeds.Clear(kin);
                if (kin.Memories != null)
                    kin.Memories.RemoveAll(m => m != null && m.IndexOf("I chose to") >= 0);
                if (kin.MemoryRecords != null)
                    kin.MemoryRecords.RemoveAll(r => r != null && r.Source == "cycle");
                NpcSelfImage.Set(kin, NpcSelfImage.Protector, 80);
                NpcTiesRich.Set(kin, hurt, 50, 60, 70, 5, 40, 70, "heal cycle duty");
                // Reason: Strike also runs OnDistress; clear need then run cycle explicitly.
                NpcAilment.Strike(hurt, day, "injury", 3);
                NpcNeeds.Clear(kin);
                LifeState before = NpcSimStore.Life(kin);
                before.Doing = "";
                before.Why = "";
                // Reason: share_food steals ask_help when Food>0 and Hunger≥70 — plant a bare plea case.
                before.Food = 0;
                NpcSimStore.Life(hurt).Hunger = 0;
                // Reason: call Run directly — earlier chord heals may leave other kin_needs that steal DayTown.
                int ran = NpcPersonCycle.Run(kin, hurt, "kin_seen");
                LifeState after = NpcSimStore.Life(kin);
                bool doing = after.Doing != null && after.Doing.IndexOf("asking help") >= 0;
                bool mem = false;
                if (kin.MemoryRecords != null)
                    for (int r = 0; r < kin.MemoryRecords.Count; r++)
                        if (kin.MemoryRecords[r] != null && kin.MemoryRecords[r].Source == "cycle")
                            mem = true;
                bool need = NpcNeeds.Has(kin);
                if (ran > 0 && doing && mem && need)
                {
                    okTowns++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + kin.Name + " " + after.Doing;
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " ran=" + ran + " doing=" + doing + " mem=" + mem + " need=" + need;
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "person_cycle_test.txt"),
                    "towns=" + n + " ok=" + okTowns + " sample=" + sample +
                    " pass=" + (okTowns > 0 && okTowns * 2 >= n));
            }
            catch { }
            return okTowns + NpcCycleSeekHeal.HealCycleSeek(hereR, hereT);
        }

        static void EnsureRel(NpcProfile p, string line)
        {
            if (p.Relations == null)
                p.Relations = new List<string>();
            for (int i = 0; i < p.Relations.Count; i++)
                if (string.Equals(p.Relations[i], line, System.StringComparison.OrdinalIgnoreCase))
                    return;
            p.Relations.Add(line);
        }
    }
}
