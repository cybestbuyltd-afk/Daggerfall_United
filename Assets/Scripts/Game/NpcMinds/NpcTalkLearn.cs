// NPC Minds - OT-F3: significant talk leaves who-said / source / confidence / accepted records;
// may nudge political opinions from trust + evidence, never overwrite personality traits.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcTalkLearn
    {
        const string Tag = "|talk|learn|";
        const string KeySep = "|>|";
        const int MaxLearn = 12;

        /// <summary>When a chat ends, each participant and listener may keep one compact lesson.</summary>
        public static void OnEnded(TownSim ts, TalkChat c)
        {
            if (ts == null || c == null)
                return;
            NpcProfile a = NpcProfileStore.FindByKey(c.AKey);
            NpcProfile b = NpcProfileStore.FindByKey(c.BKey);
            if (a != null)
                Learn(a, b, c.Topic, 55, true);
            if (b != null)
                Learn(b, a, c.Topic, 55, true);
            // Reason: D21 - the talk itself is practice at speech, and a skill may pass from one to the other.
            if (a != null && b != null)
                NpcSkillTalk.OnChat(a, b);
            if (c.Listeners != null)
                foreach (string k in c.Listeners)
                {
                    NpcProfile L = NpcProfileStore.FindByKey(k);
                    if (L == null) continue;
                    // Reason: overheard claims are lower confidence until corroborated.
                    Learn(L, a != null ? a : b, c.Topic, 35, Accept(L, a != null ? a : b, 35));
                    MaybeShiftOpinion(L, a, b, c.Topic, 35);
                }
            if (c.Joined != null)
                foreach (string k in c.Joined)
                {
                    NpcProfile J = NpcProfileStore.FindByKey(k);
                    if (J == null) continue;
                    Learn(J, a != null ? a : b, c.Topic, 50, true);
                    MaybeShiftOpinion(J, a, b, c.Topic, 50);
                }
        }

        /// <summary>Store compact "who said / topic / confidence / accepted" — no full transcript spam.</summary>
        public static void Learn(NpcProfile listener, NpcProfile source, string topic, int confidence, bool accepted)
        {
            if (listener == null || string.IsNullOrEmpty(topic))
                return;
            LifeState l = NpcSimStore.Life(listener);
            if (l.Lessons == null)
                l.Lessons = new List<string>();
            string src = source != null ? source.Key : "unknown";
            string srcName = source != null ? source.Name : "someone";
            string tip = topic.Replace("|", "/");
            if (tip.Length > 60) tip = tip.Substring(0, 60);
            // Reason: drop older duplicate topics from the same source.
            l.Lessons.RemoveAll(x => x != null && x.IndexOf(Tag) >= 0 && x.IndexOf(tip) >= 0 && x.IndexOf(KeySep + src) >= 0);
            string row = NpcWorldStore.Today() + Tag + confidence + "|" + (accepted ? "yes" : "no") + "|" + tip + KeySep + src;
            l.Lessons.Add(row);
            int kept = 0;
            for (int i = l.Lessons.Count - 1; i >= 0; i--)
            {
                if (l.Lessons[i] == null || l.Lessons[i].IndexOf(Tag) < 0)
                    continue;
                kept++;
                if (kept > MaxLearn)
                    l.Lessons.RemoveAt(i);
            }
            if (accepted)
                NpcProfileStore.AddMemory(listener, srcName + " said: " + tip + " (I took it as worth heeding).");
            else
                NpcProfileStore.AddMemory(listener, srcName + " said: " + tip + " (I doubted it).");
            NpcSimStore.MarkDirty();
        }

        /// <summary>Trust + confidence gate acceptance; never flips honesty/ambition/etc.</summary>
        public static bool Accept(NpcProfile listener, NpcProfile source, int confidence)
        {
            if (listener == null)
                return false;
            int trust = 40;
            if (source != null)
            {
                if (listener.Spouse == source.Name || NpcFamily.IsKin(listener, source))
                    trust += 25;
                LifeState sl = NpcSimStore.Life(source);
                // Reason: D21 - a practised talker is believed a little more readily (up to +10).
                trust += sl.Honesty / 5 + NpcSkills.Level(source, "speak") / 10;
                if (NpcOfficial.Conduct(source) == NpcOfficial.Corrupt)
                    trust -= 20;
            }
            LifeState ll = NpcSimStore.Life(listener);
            trust += (ll.Loyalty - 50) / 5;
            return trust + confidence / 5 >= 55;
        }

        static void MaybeShiftOpinion(NpcProfile listener, NpcProfile a, NpcProfile b, string topic, int confidence)
        {
            if (listener == null || string.IsNullOrEmpty(topic) || !Accept(listener, a != null ? a : b, confidence))
                return;
            string low = topic.ToLowerInvariant();
            // Reason: only council/candidate talk nudges NpcOpinions — family chat stays social memory.
            if (low.IndexOf("council") < 0 && low.IndexOf("elect") < 0 && low.IndexOf("stand for") < 0 &&
                low.IndexOf("who should sit") < 0)
                return;
            NpcProfile about = a;
            if (b != null && (tsCouncil(listener, b) || low.IndexOf(b.Name.ToLowerInvariant()) >= 0))
                about = b;
            if (about == null || about.Key == listener.Key)
                return;
            int delta = confidence >= 50 ? 6 : 3;
            if (NpcOfficial.Conduct(about) == NpcOfficial.Corrupt)
                delta = -Mathf.Abs(delta);
            // Reason: small nudge only — personality traits are never written here.
            NpcOpinions.Hear(listener, about, delta, "from talk: " + topic);
        }

        static bool tsCouncil(NpcProfile listener, NpcProfile who)
        {
            TownSim ts = NpcSimStore.Town(listener.Region, listener.Town);
            return ts != null && ts.Council != null && ts.Council.Contains(who.Key);
        }

        public static bool HasLearn(NpcProfile p, string topicPart)
        {
            LifeState l = NpcSimStore.Life(p);
            if (l.Lessons == null || string.IsNullOrEmpty(topicPart))
                return false;
            foreach (string row in l.Lessons)
                if (row != null && row.IndexOf(Tag) >= 0 && row.IndexOf(topicPart) >= 0)
                    return true;
            return false;
        }

        /// <summary>OT-F3 chord: learn row stored; opinion can shift; honesty trait unchanged.</summary>
        public static string Test(TownState t, TownSim ts, List<NpcProfile> folk)
        {
            if (t == null || ts == null || folk == null || folk.Count < 3)
                return "learn ok=False need folk";
            NpcProfile a = null, b = null, L = null;
            // Reason: listeners rightly distrust a corrupt speaker, so the shift check needs an honest one.
            foreach (NpcProfile p in folk)
                if (p != null && SocietySim.CanAct(p) && p.Occupation != "child" && NpcOfficial.Conduct(p) != NpcOfficial.Corrupt)
                { a = p; break; }
            if (a == null)
                return "learn ok=False short";
            NpcOfficial.SetRepPublic(a, 70);
            LifeState la = NpcSimStore.Life(a);
            la.Honesty = 80;
            // Reason: a low-loyalty listener may doubt even an honest speaker; pick one who would heed them.
            foreach (NpcProfile p in folk)
            {
                if (p == null || p == a || !SocietySim.CanAct(p) || p.Occupation == "child") continue;
                if (L == null && Accept(p, a, 35)) { L = p; continue; }
                // Reason: a councillor partner would take the nudge instead of the speaker the test reads.
                if (b == null && !tsCouncil(p, p)) b = p;
                if (L != null && b != null) break;
            }
            if (b == null || L == null)
                return "learn ok=False short";
            LifeState lifeL = NpcSimStore.Life(L);
            int honesty0 = lifeL.Honesty;
            int ambition0 = lifeL.Ambition;
            var chat = new TalkChat
            {
                Id = ts.NextChatId++, Place = NpcConverse.Street, Topic = "who should sit on the council",
                AKey = a.Key, BKey = b.Key, Status = NpcConverse.Ended, Public = true, Turn = 3, MaxTurns = 3,
                Listeners = new List<string> { L.Key }, Joined = new List<string>(), Lines = new List<string>(),
            };
            if (ts.Chats == null) ts.Chats = new List<TalkChat>();
            ts.Chats.Add(chat);
            // Reason: a view already at the 120 cap cannot rise; seed a stored mid view (sandboxed chord) to observe the nudge.
            NpcOpinions.Hear(L, a, 1, "chord baseline");
            int seed = 50 - NpcOpinions.Score(L, a, ts);
            if (seed != 0)
                NpcOpinions.Hear(L, a, seed, "chord baseline");
            int before = NpcOpinions.Score(L, a, ts);
            OnEnded(ts, chat);
            bool learned = HasLearn(L, "who should sit");
            bool accepted = Accept(L, a, 55);
            int after = 0;
            // Score from stored opinion after Hear inside OnEnded.
            after = NpcOpinions.Score(L, a, ts);
            bool shifted = after != before;
            bool traitsSame = lifeL.Honesty == honesty0 && lifeL.Ambition == ambition0;
            bool ok = learned && accepted && shifted && traitsSame;
            string result = "learn stored=" + learned + " accept=" + accepted + " shift=" + shifted +
                            " traits=" + traitsSame + " scores=" + before + "/" + after + " ok=" + ok;
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(Path.Combine(dir, "learn_test.txt"), result);
            }
            catch { }
            return result;
        }
    }
}
