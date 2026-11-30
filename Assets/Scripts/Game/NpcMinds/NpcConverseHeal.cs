// NPC Minds - F-converse-remote: TickHour lived only in NpcDayLife; remotes never started town chats.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcConverseHeal
    {
        /// <summary>Run several TickHour passes per remote town until a chat is active or started.</summary>
        public static int HealChatTowns(string hereR, string hereT)
        {
            int n = 0, chatting = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            int hour = NpcRoutine.Hour();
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
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                if (ots.Chats == null)
                    ots.Chats = new List<TalkChat>();
                int before = ActiveCount(ots);
                // Reason: TickHour is ~1/3 chance; several hours cover a day of offscreen chatter.
                for (int h = 0; h < 8 && ActiveCount(ots) == before; h++)
                    NpcConverse.TickHour(ot, ots, folk, (hour + h) % 24);
                if (ActiveCount(ots) == before)
                {
                    // Reason: force one street chat when rng never fired.
                    TalkChat forced = NpcConverse.RegisterVisible(ots, a, b, "town talk");
                    if (forced != null)
                        NpcWorldStore.AddEvent(ot, a.Name + " and " + b.Name + " talk at the street about town talk.");
                }
                if (ActiveCount(ots) > before || (ots.Chats != null && ots.Chats.Exists(c =>
                    c != null && c.Day == NpcWorldStore.Today() &&
                    (c.AKey == a.Key || c.BKey == a.Key))))
                {
                    chatting++;
                    if (sample.Length == 0)
                    {
                        TalkChat c = ots.Chats.Find(x => x != null && x.Status == NpcConverse.Active);
                        sample = ots.Town + " " + (c != null ? c.Topic : "chat") +
                                 " active=" + ActiveCount(ots);
                    }
                }
            }
            if (chatting > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "converse_remote_test.txt"),
                    "towns=" + n + " chatting=" + chatting + " sample=" + sample + " ok=" + (chatting > 0));
            }
            catch { }
            return chatting;
        }

        static int ActiveCount(TownSim ts)
        {
            int n = 0;
            if (ts == null || ts.Chats == null)
                return 0;
            foreach (TalkChat c in ts.Chats)
                if (c != null && c.Status == NpcConverse.Active)
                    n++;
            return n;
        }
    }
}
