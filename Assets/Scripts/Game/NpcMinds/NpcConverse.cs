// NPC Minds - OT-F1: autonomous conversations with real participants, a topic, turns, duration and an ending.
// Contexts: street, home, shop, tavern, hall. Caps how many run so folk are not frozen in endless chat.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcConverse
    {
        public const string Active = "active", Ended = "ended";
        public const string Street = "street", Home = "home", Shop = "shop", Tavern = "tavern", Hall = "hall";
        const int MaxActive = 3, MaxStored = 24, DefaultTurns = 3, MaxTurns = 5;

        /// <summary>Each town hour: advance open chats; maybe start one suitable pair.</summary>
        public static void TickHour(TownState t, TownSim ts, List<NpcProfile> folk, int hour)
        {
            if (t == null || ts == null || folk == null)
                return;
            if (ts.Chats == null)
                ts.Chats = new List<TalkChat>();
            Advance(ts, folk);
            if (ActiveCount(ts) >= MaxActive)
                return;
            // Reason: not every hour — ~1 in 3 keeps streets moving (F1: avoid constant stoppage).
            var rng = new System.Random(unchecked(NpcWorldStore.Today() * 41 + hour * 13 + t.Town.GetHashCode()));
            if (rng.Next(3) != 0)
                return;
            if (NpcPublicWorks.SafeStreets(ts) < 0 && rng.Next(2) == 0)
                return;
            TryStart(t, ts, folk, hour, rng);
        }

        /// <summary>Street chatter can register the same structure when two walkers talk by the player.</summary>
        public static TalkChat RegisterVisible(TownSim ts, NpcProfile a, NpcProfile b, string topic)
        {
            if (ts == null || a == null || b == null)
                return null;
            if (ts.Chats == null)
                ts.Chats = new List<TalkChat>();
            if (Busy(ts, a.Key) || Busy(ts, b.Key))
                return null;
            var chat = NewChat(ts, Street, string.IsNullOrEmpty(topic) ? "town talk" : topic, a.Key, b.Key, 2);
            MarkTalking(a, b, chat);
            return chat;
        }

        static void TryStart(TownState t, TownSim ts, List<NpcProfile> folk, int hour, System.Random rng)
        {
            if (ActiveCount(ts) >= MaxActive)
                return;
            string place = PickPlace(ts, hour, rng);
            NpcProfile a, b;
            if (!PickPair(folk, ts, place, hour, rng, out a, out b))
                return;
            string topic = PickTopic(t, ts, a, b, place, rng);
            TalkChat chat = NewChat(ts, place, topic, a.Key, b.Key, DefaultTurns + rng.Next(0, 3));
            MarkTalking(a, b, chat);
            NpcWorldStore.AddEvent(t, a.Name + " and " + b.Name + " talk at the " + place + " about " + topic + ".");
        }

        static TalkChat NewChat(TownSim ts, string place, string topic, string aKey, string bKey, int turns)
        {
            var chat = new TalkChat
            {
                Id = ts.NextChatId++, Day = NpcWorldStore.Today(), StartMinute = NpcProfileStore.CurrentMinute(),
                Place = place, Topic = topic ?? "town talk", AKey = aKey, BKey = bKey,
                Turn = 0, MaxTurns = Mathf.Clamp(turns, 2, MaxTurns), Status = Active,
                // Reason: OT-F2 - homes are private; street/shop/tavern/hall can be overheard.
                Public = place != Home,
                Lines = new List<string>(),
                Listeners = new List<string>(),
                Joined = new List<string>(),
            };
            ts.Chats.Add(chat);
            while (ts.Chats.Count > MaxStored)
                ts.Chats.RemoveAt(0);
            NpcSimStore.MarkDirty();
            return chat;
        }

        static void Advance(TownSim ts, List<NpcProfile> folk)
        {
            foreach (TalkChat c in ts.Chats)
            {
                if (c == null || c.Status != Active)
                    continue;
                NpcProfile a = NpcProfileStore.FindByKey(c.AKey);
                NpcProfile b = NpcProfileStore.FindByKey(c.BKey);
                if (a == null || b == null || !SocietySim.CanAct(a) || !SocietySim.CanAct(b))
                {
                    End(ts, c, a, b, "broken off");
                    continue;
                }
                c.Turn++;
                string speaker = c.Turn % 2 == 1 ? a.Name : b.Name;
                string line = speaker + ": " + LineFor(c.Topic, c.Turn);
                if (c.Lines == null) c.Lines = new List<string>();
                c.Lines.Add(line);
                while (c.Lines.Count > 6)
                    c.Lines.RemoveAt(0);
                NpcProfileStore.AddChat(a, speaker, line);
                NpcProfileStore.AddChat(b, speaker, line);
                if (c.Turn >= c.MaxTurns)
                    End(ts, c, a, b, "finished");
            }
        }

        static void End(TownSim ts, TalkChat c, NpcProfile a, NpcProfile b, string why)
        {
            c.Status = Ended;
            if (a != null)
            {
                LifeState la = NpcSimStore.Life(a);
                if (la.Doing != null && la.Doing.IndexOf("talking") >= 0)
                    NpcEconomy.Doing(la, "back to the day's work", why);
            }
            if (b != null)
            {
                LifeState lb = NpcSimStore.Life(b);
                if (lb.Doing != null && lb.Doing.IndexOf("talking") >= 0)
                    NpcEconomy.Doing(lb, "back to the day's work", why);
            }
            // Reason: OT-F3 - ending talk leaves compact lessons / possible opinion nudges.
            NpcTalkLearn.OnEnded(ts, c);
            NpcSimStore.MarkDirty();
        }

        static void MarkTalking(NpcProfile a, NpcProfile b, TalkChat chat)
        {
            LifeState la = NpcSimStore.Life(a);
            LifeState lb = NpcSimStore.Life(b);
            la.Activity = "talking";
            lb.Activity = "talking";
            la.Place = chat.Place;
            lb.Place = chat.Place;
            NpcEconomy.Doing(la, "talking with " + b.Name + " about " + chat.Topic, "conversation");
            NpcEconomy.Doing(lb, "talking with " + a.Name + " about " + chat.Topic, "conversation");
        }

        static string PickPlace(TownSim ts, int hour, System.Random rng)
        {
            if (hour >= 18 || hour < 6)
                return rng.Next(2) == 0 ? Tavern : Home;
            if (NpcHallSession.HasHall(ts) && NpcHallSession.InSession(hour) && rng.Next(5) == 0)
                return Hall;
            if (hour >= 8 && hour < 17 && rng.Next(3) == 0)
                return Shop;
            if (hour >= 11 && hour < 14 && rng.Next(3) == 0)
                return Tavern;
            return rng.Next(4) == 0 ? Home : Street;
        }

        static bool PickPair(List<NpcProfile> folk, TownSim ts, string place, int hour, System.Random rng,
            out NpcProfile a, out NpcProfile b)
        {
            a = b = null;
            var pool = new List<NpcProfile>();
            foreach (NpcProfile p in folk)
            {
                if (p == null || !SocietySim.CanAct(p) || p.Occupation == "child")
                    continue;
                if (Busy(ts, p.Key))
                    continue;
                LifeState l = NpcSimStore.Life(p);
                if (l.Energy < 20 || l.Caution >= 85)
                    continue;
                // Reason: sleeping / hard work rarely pause for chat.
                if (l.Doing != null && (l.Doing.IndexOf("asleep") >= 0 || l.Doing.IndexOf("building") >= 0))
                    continue;
                if (place == Home && string.IsNullOrEmpty(p.HomeName) && p.HomeKey == 0)
                    continue;
                if (place == Shop && (p.WorkKey == 0 && (p.Occupation == null || p.Occupation.IndexOf("shop") < 0)))
                    continue;
                if (place == Hall && (ts.Council == null || !ts.Council.Contains(p.Key)))
                    continue;
                pool.Add(p);
            }
            if (pool.Count < 2)
                return false;
            a = pool[rng.Next(pool.Count)];
            // Reason: C# 5 forbids capturing out-params in lambdas — copy to a local.
            NpcProfile first = a;
            // Prefer a friend/kin/spouse for home; else any other adult.
            var prefs = new List<NpcProfile>();
            var others = new List<NpcProfile>();
            foreach (NpcProfile p in pool)
            {
                if (p.Key == first.Key) continue;
                others.Add(p);
                // Reason: kin under one roof are preferred for a talk at home. The copied plan's key is not the roof.
                if (place == Home && NpcHouseholds.SameRoof(first, p) && NpcFamily.IsKin(first, p))
                    prefs.Insert(0, p);
                else if (place == Home && (first.Spouse == p.Name || NpcFamily.IsKin(first, p)))
                    prefs.Add(p);
                else if (Tied(first, p.Name, "friend", "family", "sweetheart"))
                    prefs.Add(p);
            }
            List<NpcProfile> pick = prefs.Count > 0 ? prefs : others;
            if (pick.Count == 0)
                return false;
            b = pick[rng.Next(pick.Count)];
            return b != null;
        }

        static string PickTopic(TownState t, TownSim ts, NpcProfile a, NpcProfile b, string place, System.Random rng)
        {
            if (place == Hall && ts.Motions != null)
            {
                CouncilMotion m = ts.Motions.Find(x => x != null && (x.Status == "open" || x.Status == "saving"));
                if (m != null) return "the council matter: " + m.Text;
            }
            if (ts.Candidates != null && ts.Candidates.Count > 0 && rng.Next(3) == 0)
                return "who should sit on the council";
            if (t.Events != null && t.Events.Count > 0 && rng.Next(2) == 0)
                return Strip(t.Events[t.Events.Count - 1]);
            if (t.Gossip != null && t.Gossip.Count > 0 && rng.Next(2) == 0)
                return Strip(t.Gossip[t.Gossip.Count - 1]);
            if (place == Home)
                return "family and the household stores";
            if (place == Shop)
                return "prices and what customers want";
            if (place == Tavern)
                return "rumour over a mug";
            string need = NpcPolitics.TopNeed(ts);
            return string.IsNullOrEmpty(need) ? "the day's work" : "whether the town needs " + need;
        }

        static string LineFor(string topic, int turn)
        {
            if (turn <= 1)
                return "About " + topic + " — what do you make of it?";
            if (turn == 2)
                return "I have been thinking on that.";
            if (turn == 3)
                return "We shall see how it turns out.";
            return "Enough talk for now.";
        }

        static bool Busy(TownSim ts, string key)
        {
            if (ts.Chats == null || string.IsNullOrEmpty(key))
                return false;
            foreach (TalkChat c in ts.Chats)
                if (c != null && c.Status == Active && (c.AKey == key || c.BKey == key))
                    return true;
            return false;
        }

        static int ActiveCount(TownSim ts)
        {
            int n = 0;
            if (ts.Chats == null) return 0;
            foreach (TalkChat c in ts.Chats)
                if (c != null && c.Status == Active) n++;
            return n;
        }

        static bool Tied(NpcProfile p, string name, params string[] kinds)
        {
            if (p.Relations == null || string.IsNullOrEmpty(name))
                return false;
            foreach (string r in p.Relations)
                foreach (string k in kinds)
                    if (r != null && r.Equals(k + ": " + name, System.StringComparison.OrdinalIgnoreCase))
                        return true;
            return false;
        }

        static string Strip(string s)
        {
            if (string.IsNullOrEmpty(s)) return "town news";
            // Reason: the topic was the stored line with its day tag, cut at 80 letters - "talk at the tavern about
            // Day 363: Chrystyssa Hawkhouse and Elyzorya Buckingham talk at the street about w." A talk about a
            // talk is told by its own subject, and a long happening is cut at a word.
            s = NpcDays.Untagged(s).Trim().TrimEnd('.');
            int about = s.IndexOf(" about ", System.StringComparison.Ordinal);
            if (about > 0 && (s.Contains(" talk at the ") || s.Contains(" joined a talk ")))
                s = s.Substring(about + 7);
            if (s.Length > 110)
            {
                int cut = s.LastIndexOf(' ', 110);
                s = s.Substring(0, cut > 40 ? cut : 110).TrimEnd(',', ';', ':', ' ') + "...";
            }
            return s.Replace("|", "/");
        }

        /// <summary>OT-F1 chord: start a chat, advance turns to ending, caps and place rules.</summary>
        public static string Test(TownState t, TownSim ts, List<NpcProfile> folk)
        {
            if (t == null || ts == null || folk == null || folk.Count < 2)
                return "talk ok=False need folk";
            if (ts.Chats == null) ts.Chats = new List<TalkChat>();
            NpcProfile a = null, b = null;
            foreach (NpcProfile p in folk)
            {
                if (p == null || !SocietySim.CanAct(p) || p.Occupation == "child") continue;
                if (a == null) { a = p; continue; }
                if (b == null && p.Key != a.Key) { b = p; break; }
            }
            if (a == null || b == null)
                return "talk ok=False short";
            ts.Chats.RemoveAll(c => c != null && c.Status == Active &&
                (c.AKey == a.Key || c.BKey == a.Key || c.AKey == b.Key || c.BKey == b.Key));
            TalkChat chat = NewChat(ts, Street, "local news", a.Key, b.Key, 3);
            MarkTalking(a, b, chat);
            bool started = chat != null && chat.Status == Active && chat.AKey == a.Key && chat.BKey == b.Key;
            bool topicOk = !string.IsNullOrEmpty(chat.Topic);
            Advance(ts, folk);
            Advance(ts, folk);
            Advance(ts, folk);
            bool turns = chat.Turn >= 3;
            bool ended = chat.Status == Ended;
            bool hasLines = chat.Lines != null && chat.Lines.Count >= 2;
            bool participants = chat.AKey == a.Key && chat.BKey == b.Key;
            // Cap: fill MaxActive then TryStart must not add another.
            int before = ActiveCount(ts);
            while (ActiveCount(ts) < MaxActive)
            {
                var filler = NewChat(ts, Street, "filler", a.Key, b.Key, 2);
                filler.AKey = a.Key + "|fill|" + filler.Id;
                filler.BKey = b.Key + "|fill|" + filler.Id;
            }
            int atCap = ActiveCount(ts);
            var rng = new System.Random(1);
            TryStart(t, ts, folk, 10, rng);
            bool capped = ActiveCount(ts) == atCap;
            bool ok = started && topicOk && turns && ended && hasLines && participants && capped && atCap >= MaxActive;
            string result = "talk start=" + started + " topic=" + topicOk + " turns=" + turns + " end=" + ended +
                            " lines=" + hasLines + " pair=" + participants + " cap=" + capped + " ok=" + ok;
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(Path.Combine(dir, "talk_test.txt"), result);
            }
            catch { }
            return result;
        }
    }
}
