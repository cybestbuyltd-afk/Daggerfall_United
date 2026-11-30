// NPC Minds - F-quest-aware: open-job + meet Truth keep commitments (D17).
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcQuestAwareHeal
    {
        /// <summary>F-quest-aware: plant meet + open-job Truth; assert recognition lines.</summary>
        public static int HealQuestAware(string hereR, string hereT)
        {
            int n = 0, aware = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null || NpcWorldStore.World == null)
                return 0;
            WorldState w = NpcWorldStore.World;
            string saveKey = w.DateKey, saveDest = w.DateDest, savePlace = w.DatePlace;
            int saveBuilding = w.DateBuilding, saveAt = w.DateAtMinute;
            bool saveMet = w.DateMet;
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 5)
                    continue;
                NpcProfile p = folk[0];
                if (p == null || string.IsNullOrEmpty(p.Key))
                    continue;
                n++;
                const string place = "heal-quest tavern";
                const string jobTitle = "heal fetch herbs";
                w.DateKey = p.Key;
                w.DateDest = NpcDates.MeetTavern;
                w.DatePlace = place;
                w.DateBuilding = 1;
                w.DateAtMinute = NpcProfileStore.CurrentMinute() + 120;
                w.DateMet = false;
                string meet = NpcDateTruth.Truth(p, "about our meeting at the tavern");
                List<string> titles = new List<string>();
                titles.Add(jobTitle);
                string job = NpcJobs.OpenAwareTruth(titles);
                bool meetOk = meet != null && meet.IndexOf(place) >= 0 &&
                              meet.IndexOf("agreed to meet") >= 0;
                bool jobOk = job != null && job.IndexOf(jobTitle) >= 0 &&
                             job.IndexOf("IS still on your open job") >= 0;
                if (meetOk && jobOk)
                {
                    aware++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " meet+job";
                }
                else if (sample.Length == 0)
                    sample = ots.Town + " meetOk=" + meetOk + " jobOk=" + jobOk;
            }
            w.DateKey = saveKey;
            w.DateDest = saveDest;
            w.DatePlace = savePlace;
            w.DateBuilding = saveBuilding;
            w.DateAtMinute = saveAt;
            w.DateMet = saveMet;
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "quest_aware_test.txt"),
                    "towns=" + n + " aware=" + aware + " sample=" + sample +
                    " ok=" + (aware > 0 && aware * 2 >= n));
            }
            catch { }
            // Reason: F-person-kin follows quest-aware on the society chord.
            return aware + NpcPersonKinHeal.HealPersonKin(hereR, hereT);
        }
    }
}
