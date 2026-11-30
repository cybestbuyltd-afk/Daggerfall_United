// NPC Minds - F-works-news: bandit ForNews raises WatchNeedScore when watchhouse is missing.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcWorksNewsHeal
    {
        /// <summary>F-works-news: bandit ForNews raises WatchNeedScore when watchhouse is missing.</summary>
        public static int HealWorksNews(string hereR, string hereT)
        {
            int n = 0, tipped = 0;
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
                NpcProfile p = folk.Find(x => x != null && x.Occupation != "child" &&
                    x.Status != "dead" && x.Status != "exiled" && SocietySim.CanAct(x));
                if (p == null)
                    continue;
                n++;
                var stripped = new List<Project>();
                if (ots.Projects != null)
                    foreach (Project pr in ots.Projects)
                        if (pr != null && pr.Kind == NpcPublicWorks.Watchhouse && pr.Status == "done")
                        {
                            pr.Status = "held";
                            stripped.Add(pr);
                        }
                LifeState l = NpcSimStore.Life(p);
                if (l != null && l.Lessons != null)
                    l.Lessons.RemoveAll(m => m != null &&
                        (m.IndexOf("needs more of the watch") >= 0 ||
                         m.IndexOf("willing to stand with it") >= 0));
                if (p.Memories != null)
                    p.Memories.RemoveAll(m => m != null && m.IndexOf("city watch") >= 0);
                if (p.MemoryRecords != null)
                    p.MemoryRecords.RemoveAll(r => r != null && r.Text != null &&
                        r.Text.IndexOf("city watch") >= 0);
                int before = NpcWorksPick.WatchNeedScore(ots, folk);
                NpcAlarm.Reset();
                TownTalkAct.Do(p, "tell the watch", "bandits on the road", true);
                int after = NpcWorksPick.WatchNeedScore(ots, folk);
                bool ok = after > before && after > 0 && NpcLessonChoice.WantsWatch(l);
                foreach (Project pr in stripped)
                    pr.Status = "done";
                if (ok)
                {
                    tipped++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " score=" + before + "->" + after;
                }
            }
            if (tipped > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "works_news_test.txt"),
                    "towns=" + n + " tipped=" + tipped + " sample=" + sample + " ok=" + (tipped > 0));
            }
            catch { }
            return tipped + NpcCouncilHeal.HealGuardsNews(hereR, hereT) +
                   NpcCouncilHeal.HealWarGranary(hereR, hereT);
        }
    }
}
