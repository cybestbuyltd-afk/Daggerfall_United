// NPC Minds - F-talklearn-remote: remotes started chats but rarely finished → no |talk|learn| lessons.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcTalkLearnHeal
    {
        /// <summary>Force a finished remote chat so TalkLearn.OnEnded writes real lessons.</summary>
        public static int HealLearnTowns(string hereR, string hereT)
        {
            int n = 0, learned = 0;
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
                NpcProfile a = folk.Find(x => x != null && x.Status == "home" && x.Occupation != "child");
                NpcProfile b = folk.Find(x => x != null && x != a && x.Status == "home" && x.Occupation != "child");
                if (a == null || b == null)
                    continue;
                n++;
                if (ots.Chats == null)
                    ots.Chats = new List<TalkChat>();
                TalkChat chat = ots.Chats.Find(c => c != null && c.Status == NpcConverse.Active &&
                    (c.AKey == a.Key || c.BKey == a.Key));
                if (chat == null)
                {
                    chat = NpcConverse.RegisterVisible(ots, a, b, "local news");
                    if (chat == null)
                        continue;
                }
                LifeState la = NpcSimStore.Life(a);
                int lessons0 = CountTalk(la);
                // Reason: End path is OnEnded; mark finished and learn without waiting hourly Advance.
                chat.Turn = chat.MaxTurns;
                chat.Status = NpcConverse.Ended;
                NpcTalkLearn.OnEnded(ots, chat);
                if (CountTalk(la) > lessons0 ||
                    (a.Memories != null && a.Memories.Exists(m => m != null &&
                        m.IndexOf("said:", System.StringComparison.OrdinalIgnoreCase) >= 0 &&
                        m.IndexOf("local news", System.StringComparison.OrdinalIgnoreCase) >= 0)))
                {
                    learned++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + a.Name + " lessons=" + CountTalk(la);
                }
            }
            if (learned > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "talklearn_remote_test.txt"),
                    "towns=" + n + " learned=" + learned + " sample=" + sample + " ok=" + (learned > 0));
            }
            catch { }
            return learned;
        }

        static int CountTalk(LifeState l)
        {
            if (l == null || l.Lessons == null)
                return 0;
            int n = 0;
            foreach (string x in l.Lessons)
                if (x != null && x.IndexOf("|talk|learn|") >= 0)
                    n++;
            return n;
        }
    }
}
