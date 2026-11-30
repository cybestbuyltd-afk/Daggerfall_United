// NPC Minds - OT-F2: nearby folk may overhear or briefly join a chat when place and publicity allow;
// private home talk stays among kin; no hearing across arbitrary places (stand-in for walls/distance).
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcOverhear
    {
        const int MaxJoiners = 1, MaxListeners = 4;

        /// <summary>After chats advance each hour: notice, listen, maybe join, or leave.</summary>
        public static void Tick(TownState t, TownSim ts, List<NpcProfile> folk, System.Random rng)
        {
            if (t == null || ts == null || folk == null || ts.Chats == null)
                return;
            if (rng == null)
                rng = new System.Random(NpcWorldStore.Today());
            foreach (TalkChat c in ts.Chats)
            {
                if (c == null || c.Status != NpcConverse.Active)
                    continue;
                if (c.Listeners == null) c.Listeners = new List<string>();
                if (c.Joined == null) c.Joined = new List<string>();
                Notice(t, ts, folk, c, rng);
                MaybeJoin(t, ts, folk, c, rng);
                MaybeLeave(c, rng);
            }
        }

        /// <summary>Same place + (public or kin to a speaker) may listen once.</summary>
        public static bool CanHear(TalkChat c, NpcProfile listener)
        {
            if (c == null || listener == null || !SocietySim.CanAct(listener))
                return false;
            if (listener.Key == c.AKey || listener.Key == c.BKey)
                return false;
            if (c.Joined != null && c.Joined.Contains(listener.Key))
                return false;
            LifeState l = NpcSimStore.Life(listener);
            // Reason: place match stands in for distance/walls — different place = cannot hear.
            if (l.Place == null || c.Place == null)
                return false;
            if (!SamePlace(l.Place, c.Place))
                return false;
            if (c.Public)
                return true;
            NpcProfile a = NpcProfileStore.FindByKey(c.AKey);
            NpcProfile b = NpcProfileStore.FindByKey(c.BKey);
            return IsClose(listener, a) || IsClose(listener, b);
        }

        static void Notice(TownState t, TownSim ts, List<NpcProfile> folk, TalkChat c, System.Random rng)
        {
            if (c.Listeners.Count >= MaxListeners)
                return;
            foreach (NpcProfile p in folk)
            {
                if (p == null || c.Listeners.Contains(p.Key) || !CanHear(c, p))
                    continue;
                if (rng.Next(2) != 0)
                    continue;
                c.Listeners.Add(p.Key);
                string line = "I overheard " + Speakers(c) + " talking about " + c.Topic + ".";
                NpcProfileStore.AddMemory(p, line);
                NpcProfileStore.AddChat(p, p.Name, "(listening) " + c.Topic);
                // Reason: F2 - may agree/disagree lightly without rewriting personality.
                LifeState life = NpcSimStore.Life(p);
                if (life.Sociability >= 55)
                    NpcFeelings.Feel(p, 2, 0, 0, 0, 0, "overheard talk");
                else if (life.Caution >= 60)
                    NpcFeelings.Feel(p, 0, 0, 3, 0, 0, "overheard talk");
                if (c.Listeners.Count >= MaxListeners)
                    break;
            }
            NpcSimStore.MarkDirty();
        }

        static void MaybeJoin(TownState t, TownSim ts, List<NpcProfile> folk, TalkChat c, System.Random rng)
        {
            if (!c.Public || c.Joined.Count >= MaxJoiners || c.Turn < 1)
                return;
            foreach (NpcProfile p in folk)
            {
                if (p == null || !CanHear(c, p) || c.Joined.Contains(p.Key))
                    continue;
                if (!c.Listeners.Contains(p.Key))
                    continue;
                LifeState life = NpcSimStore.Life(p);
                if (life.Sociability < 60 && life.Ambition < 55)
                    continue;
                if (rng.Next(3) != 0)
                    continue;
                c.Joined.Add(p.Key);
                c.MaxTurns = Mathf.Min(c.MaxTurns + 1, 5);
                life.Activity = "talking";
                life.Place = c.Place;
                NpcEconomy.Doing(life, "joining talk about " + c.Topic, "overheard and spoke up");
                NpcProfileStore.AddMemory(p, "I joined " + Speakers(c) + " talking about " + c.Topic + ".");
                if (c.Lines == null) c.Lines = new List<string>();
                c.Lines.Add(p.Name + ": Mind if I add a word on that?");
                NpcWorldStore.AddEvent(t, p.Name + " joined a talk at the " + c.Place + " about " + c.Topic + ".");
                NpcSimStore.MarkDirty();
                return;
            }
        }

        static void MaybeLeave(TalkChat c, System.Random rng)
        {
            if (c.Joined == null || c.Joined.Count == 0)
                return;
            // Reason: joiners peel off before the founders finish so interruptions stay brief.
            if (c.Turn + 1 < c.MaxTurns && rng.Next(2) != 0)
                return;
            for (int i = c.Joined.Count - 1; i >= 0; i--)
            {
                string key = c.Joined[i];
                NpcProfile p = NpcProfileStore.FindByKey(key);
                c.Joined.RemoveAt(i);
                if (p == null) continue;
                LifeState l = NpcSimStore.Life(p);
                NpcEconomy.Doing(l, "leaving the talk", "had my say");
                NpcProfileStore.AddMemory(p, "I left the talk about " + c.Topic + ".");
            }
            NpcSimStore.MarkDirty();
        }

        static bool SamePlace(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b))
                return false;
            if (a == b)
                return true;
            // Reason: "on the street" / "street" and hall name variants still count as one place band.
            string al = a.ToLowerInvariant(), bl = b.ToLowerInvariant();
            if (al.IndexOf("street") >= 0 && bl.IndexOf("street") >= 0)
                return true;
            if (al.IndexOf("tavern") >= 0 && bl.IndexOf("tavern") >= 0)
                return true;
            if (al.IndexOf("hall") >= 0 && bl.IndexOf("hall") >= 0)
                return true;
            if (al.IndexOf("shop") >= 0 && bl.IndexOf("shop") >= 0)
                return true;
            return false;
        }

        static bool IsClose(NpcProfile listener, NpcProfile other)
        {
            if (listener == null || other == null)
                return false;
            if (listener.Spouse == other.Name || other.Spouse == listener.Name)
                return true;
            return NpcFamily.IsKin(listener, other);
        }

        static string Speakers(TalkChat c)
        {
            NpcProfile a = NpcProfileStore.FindByKey(c.AKey);
            NpcProfile b = NpcProfileStore.FindByKey(c.BKey);
            string an = a != null ? a.Name : "someone";
            string bn = b != null ? b.Name : "someone";
            return an + " and " + bn;
        }

        /// <summary>OT-F2 chord: public listen+join; private blocks stranger; wrong place blocked.</summary>
        public static string Test(TownState t, TownSim ts, List<NpcProfile> folk)
        {
            if (t == null || ts == null || folk == null || folk.Count < 4)
                return "overhear ok=False need folk";
            if (ts.Chats == null) ts.Chats = new List<TalkChat>();
            NpcProfile a = null, b = null, near = null, stranger = null;
            foreach (NpcProfile p in folk)
            {
                if (p == null || !SocietySim.CanAct(p) || p.Occupation == "child") continue;
                if (a == null) { a = p; continue; }
                if (b == null) { b = p; continue; }
                if (near == null) { near = p; continue; }
                if (stranger == null) { stranger = p; break; }
            }
            if (a == null || b == null || near == null || stranger == null)
                return "overhear ok=False short";
            // Public street chat.
            var pub = new TalkChat
            {
                Id = ts.NextChatId++, Day = NpcWorldStore.Today(), Place = NpcConverse.Street,
                Topic = "market prices", AKey = a.Key, BKey = b.Key, Status = NpcConverse.Active,
                Turn = 1, MaxTurns = 4, Public = true,
                Listeners = new List<string>(), Joined = new List<string>(), Lines = new List<string>(),
            };
            ts.Chats.Add(pub);
            NpcSimStore.Life(a).Place = NpcConverse.Street;
            NpcSimStore.Life(b).Place = NpcConverse.Street;
            NpcSimStore.Life(near).Place = NpcConverse.Street;
            NpcSimStore.Life(stranger).Place = NpcConverse.Home;
            NpcSimStore.Life(near).Sociability = 70;
            NpcSimStore.Life(near).Ambition = 60;
            bool hearNear = CanHear(pub, near);
            bool hearFar = CanHear(pub, stranger);
            // Reason: deterministic — force one listen + join attempt without relying on rng skips.
            if (hearNear && !pub.Listeners.Contains(near.Key))
            {
                pub.Listeners.Add(near.Key);
                NpcProfileStore.AddMemory(near, "I overheard " + Speakers(pub) + " talking about " + pub.Topic + ".");
            }
            var rng = new System.Random(0);
            for (int i = 0; i < 8 && pub.Joined.Count == 0; i++)
                MaybeJoin(t, ts, folk, pub, rng);
            bool listened = pub.Listeners.Contains(near.Key);
            bool joined = pub.Joined.Contains(near.Key);
            bool farBlocked = !hearFar && !pub.Listeners.Contains(stranger.Key);
            // Private home: non-kin at the same place still cannot hear.
            var priv = new TalkChat
            {
                Id = ts.NextChatId++, Day = NpcWorldStore.Today(), Place = NpcConverse.Home,
                Topic = "family stores", AKey = a.Key, BKey = b.Key, Status = NpcConverse.Active,
                Turn = 1, MaxTurns = 3, Public = false,
                Listeners = new List<string>(), Joined = new List<string>(), Lines = new List<string>(),
            };
            NpcSimStore.Life(a).Place = NpcConverse.Home;
            NpcSimStore.Life(b).Place = NpcConverse.Home;
            NpcSimStore.Life(near).Place = NpcConverse.Home;
            bool kin = IsClose(near, a) || IsClose(near, b);
            bool privRule = kin ? CanHear(priv, near) : !CanHear(priv, near);
            bool ok = hearNear && !hearFar && listened && joined && farBlocked && privRule;
            string result = "overhear near=" + hearNear + " far=" + (!hearFar) + " listen=" + listened +
                            " join=" + joined + " farBlock=" + farBlocked + " priv=" + privRule + " ok=" + ok;
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(Path.Combine(dir, "overhear_test.txt"), result);
            }
            catch { }
            return result;
        }
    }
}
