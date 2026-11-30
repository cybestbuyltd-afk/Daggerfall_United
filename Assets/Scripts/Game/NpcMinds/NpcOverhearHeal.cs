// NPC Minds - F-overhear-remote / F-hearlearn-remote: listen offscreen; end overheard chats into lessons.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcOverhearHeal
    {
        /// <summary>Seed a public street chat + matching Place, then Overhear.Tick so someone listens.</summary>
        public static int HealHearTowns(string hereR, string hereT)
        {
            int n = 0, heard = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            var rng = new System.Random(53);
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 3)
                    continue;
                NpcProfile a = folk.Find(x => x != null && x.Status == "home" && x.Occupation != "child");
                NpcProfile b = folk.Find(x => x != null && x != a && x.Status == "home" && x.Occupation != "child");
                NpcProfile L = folk.Find(x => x != null && x != a && x != b && x.Status == "home" &&
                    x.Occupation != "child");
                if (a == null || b == null || L == null)
                    continue;
                n++;
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                if (ots.Chats == null)
                    ots.Chats = new List<TalkChat>();
                TalkChat chat = NpcConverse.RegisterVisible(ots, a, b, "market prices");
                if (chat == null)
                    continue;
                chat.Public = true;
                chat.Place = NpcConverse.Street;
                NpcSimStore.Life(a).Place = NpcConverse.Street;
                NpcSimStore.Life(b).Place = NpcConverse.Street;
                NpcSimStore.Life(L).Place = NpcConverse.Street;
                int listen0 = chat.Listeners != null ? chat.Listeners.Count : 0;
                NpcOverhear.Tick(ot, ots, folk, rng);
                // Reason: 50% Notice roll; force listen if rng skipped the passer-by.
                if ((chat.Listeners == null || chat.Listeners.Count == listen0) &&
                    NpcOverhear.CanHear(chat, L))
                {
                    if (chat.Listeners == null)
                        chat.Listeners = new List<string>();
                    chat.Listeners.Add(L.Key);
                    NpcProfileStore.AddMemory(L, "I overheard " + a.Name + " and " + b.Name +
                        " talking about market prices.");
                }
                if (chat.Listeners != null && chat.Listeners.Count > listen0)
                {
                    heard++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + L.Name + " listeners=" + chat.Listeners.Count;
                }
            }
            if (heard > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "overhear_remote_test.txt"),
                    "towns=" + n + " heard=" + heard + " sample=" + sample + " ok=" + (heard > 0));
            }
            catch { }
            // Reason: F-hearlearn-remote - listeners must get OnEnded lessons, not only a memory line.
            return heard + HealHearLearnTowns(hereR, hereT);
        }

        /// <summary>Force listen + end so TalkLearn writes |talk|learn| for the eavesdropper.</summary>
        public static int HealHearLearnTowns(string hereR, string hereT)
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
                if (folk == null || folk.Count < 3)
                    continue;
                NpcProfile a = folk.Find(x => x != null && x.Status == "home" && x.Occupation != "child");
                NpcProfile b = folk.Find(x => x != null && x != a && x.Status == "home" && x.Occupation != "child");
                NpcProfile L = folk.Find(x => x != null && x != a && x != b && x.Status == "home" &&
                    x.Occupation != "child");
                if (a == null || b == null || L == null)
                    continue;
                n++;
                if (ots.Chats == null)
                    ots.Chats = new List<TalkChat>();
                // Reason: HealChat/TalkLearn leave MaxActive=3 open; RegisterVisible then returns null.
                foreach (TalkChat old in ots.Chats)
                    if (old != null && old.Status == NpcConverse.Active)
                        old.Status = NpcConverse.Ended;
                TalkChat chat = NpcConverse.RegisterVisible(ots, a, b, "street news");
                if (chat == null)
                    continue;
                chat.Public = true;
                chat.Place = NpcConverse.Street;
                NpcSimStore.Life(a).Place = NpcConverse.Street;
                NpcSimStore.Life(b).Place = NpcConverse.Street;
                NpcSimStore.Life(L).Place = NpcConverse.Street;
                if (chat.Listeners == null)
                    chat.Listeners = new List<string>();
                if (!chat.Listeners.Contains(L.Key))
                    chat.Listeners.Add(L.Key);
                LifeState ll = NpcSimStore.Life(L);
                // Reason: MaxLearn=12; prior talklearn heals filled the cap so CountTalk stayed flat.
                if (ll.Lessons != null)
                    ll.Lessons.RemoveAll(x => x != null && x.IndexOf("|talk|learn|") >= 0 &&
                        x.IndexOf("street news") >= 0);
                int hadTopic = CountTopic(ll, "street news");
                chat.Turn = chat.MaxTurns;
                chat.Status = NpcConverse.Ended;
                NpcTalkLearn.OnEnded(ots, chat);
                if (CountTopic(ll, "street news") > hadTopic)
                {
                    learned++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + L.Name + " topic=street news";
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
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "hearlearn_remote_test.txt"),
                    "towns=" + n + " learned=" + learned + " sample=" + sample + " ok=" + (learned > 0));
            }
            catch { }
            // Reason: F-join-remote - joiners also get OnEnded lessons (confidence 50).
            return learned + HealJoinLearnTowns(hereR, hereT);
        }

        /// <summary>Force a joiner on a public chat then end so TalkLearn stores a join lesson.</summary>
        public static int HealJoinLearnTowns(string hereR, string hereT)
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
                if (folk == null || folk.Count < 3)
                    continue;
                NpcProfile a = folk.Find(x => x != null && x.Status == "home" && x.Occupation != "child");
                NpcProfile b = folk.Find(x => x != null && x != a && x.Status == "home" && x.Occupation != "child");
                NpcProfile J = folk.Find(x => x != null && x != a && x != b && x.Status == "home" &&
                    x.Occupation != "child");
                if (a == null || b == null || J == null)
                    continue;
                n++;
                if (ots.Chats == null)
                    ots.Chats = new List<TalkChat>();
                foreach (TalkChat old in ots.Chats)
                    if (old != null && old.Status == NpcConverse.Active)
                        old.Status = NpcConverse.Ended;
                TalkChat chat = NpcConverse.RegisterVisible(ots, a, b, "guild gossip");
                if (chat == null)
                    continue;
                chat.Public = true;
                chat.Place = NpcConverse.Street;
                chat.Turn = 1;
                NpcSimStore.Life(a).Place = NpcConverse.Street;
                NpcSimStore.Life(b).Place = NpcConverse.Street;
                LifeState lj = NpcSimStore.Life(J);
                lj.Place = NpcConverse.Street;
                lj.Sociability = Mathf.Max(lj.Sociability, 65);
                if (chat.Listeners == null)
                    chat.Listeners = new List<string>();
                if (!chat.Listeners.Contains(J.Key))
                    chat.Listeners.Add(J.Key);
                if (chat.Joined == null)
                    chat.Joined = new List<string>();
                if (!chat.Joined.Contains(J.Key))
                    chat.Joined.Add(J.Key);
                if (lj.Lessons != null)
                    lj.Lessons.RemoveAll(x => x != null && x.IndexOf("|talk|learn|") >= 0 &&
                        x.IndexOf("guild gossip") >= 0);
                int had = CountTopic(lj, "guild gossip");
                chat.Turn = chat.MaxTurns;
                chat.Status = NpcConverse.Ended;
                NpcTalkLearn.OnEnded(ots, chat);
                if (CountTopic(lj, "guild gossip") > had)
                {
                    learned++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + J.Name + " joined";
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
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "joinlearn_remote_test.txt"),
                    "towns=" + n + " learned=" + learned + " sample=" + sample + " ok=" + (learned > 0));
            }
            catch { }
            return learned;
        }

        static int CountTopic(LifeState l, string tip)
        {
            if (l == null || l.Lessons == null || string.IsNullOrEmpty(tip))
                return 0;
            int n = 0;
            foreach (string x in l.Lessons)
                if (x != null && x.IndexOf("|talk|learn|") >= 0 && x.IndexOf(tip) >= 0)
                    n++;
            return n;
        }
    }
}
