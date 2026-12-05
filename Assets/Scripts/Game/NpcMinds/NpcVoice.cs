// NPC Minds - spoken lines: hands each line to the NPC Voices mod (if installed) with who says it and from where.
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace NpcMinds
{
    public static class NpcVoice
    {
        const string VoicesMod = "NPC Voices";

        /// <summary>The person in this talk says the line, from where they stand; it cuts off anything said before.</summary>
        public static void Say(NpcSession session, string text)
        {
            if (session == null || session.Profile == null)
                return;
            Say(text, session.Profile.Key, session.Profile.Gender, SourceOf(session.Target), true, false);
        }

        /// <summary>The next sentence of a reply that is still being written; it waits behind the one being said.</summary>
        public static void SayMore(NpcSession session, string text)
        {
            if (session == null || session.Profile == null)
                return;
            Say(text, session.Profile.Key, session.Profile.Gender, SourceOf(session.Target), false, false);
        }

        /// <summary>
        /// The finished reply. If its opening was already spoken while it was being written, only the rest is said,
        /// and that rest waits its turn instead of cutting the opening off.
        /// </summary>
        public static void SayReply(NpcSession session, NpcReply reply)
        {
            if (session == null || session.Profile == null || reply == null)
                return;
            string say = reply.Say ?? "";
            string early = reply.AlreadySaid ?? "";
            if (early.Length == 0)
            {
                Say(session, say);
                return;
            }
            // Reason: the finished line is cleaned after the opening was already spoken. A small change used to
            // fail the prefix check, cut the voice off, and read the whole line again from the first word.
            string rest = Unsaid(say, early);
            if (rest.Length > 0)
                Say(rest, session.Profile.Key, session.Profile.Gender, SourceOf(session.Target), false, false);
        }

        /// <summary>Sentences of the finished line that were not already spoken. Empty when they were.</summary>
        static string Unsaid(string say, string early)
        {
            string heard = Flat(early);
            if (heard.Length == 0)
                return say ?? "";
            string[] parts = System.Text.RegularExpressions.Regex.Split(say ?? "", @"(?<=[.!?])\s+");
            var fresh = new List<string>();
            for (int i = 0; i < parts.Length; i++)
            {
                string piece = parts[i].Trim();
                if (piece.Length == 0)
                    continue;
                string flat = Flat(piece);
                if (flat.Length > 0 && heard.IndexOf(flat) >= 0)
                    continue;
                fresh.Add(piece);
            }
            if (fresh.Count == 0)
                return "";
            return string.Join(" ", fresh.ToArray());
        }

        static string Flat(string s)
        {
            if (string.IsNullOrEmpty(s))
                return "";
            var sb = new System.Text.StringBuilder();
            bool gap = false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (char.IsWhiteSpace(c) || c == '"' || c == '\'' || c == '`')
                {
                    gap = sb.Length > 0;
                    continue;
                }
                if (gap)
                {
                    sb.Append(' ');
                    gap = false;
                }
                sb.Append(char.ToLowerInvariant(c));
            }
            return sb.ToString();
        }

        /// <summary>
        /// The person in the talk window says a plain (not AI) line: a topic answer or greeting. Also works for
        /// people NPC Minds keeps no session for, using who the talk window is open with.
        /// </summary>
        public static void SayInTalk(string text)
        {
            NpcSession session = NpcSession.Current;
            if (session != null)
            {
                Say(session, text);
                return;
            }
            NpcTarget target = NpcTarget.FromTalkManager();
            if (target != null)
                Say(text, target.Key, target.Gender, SourceOf(target), true, false);
        }

        /// <summary>A walker's overheard line in the street; waits for the previous line to finish.</summary>
        public static void Chatter(MobilePersonNPC npc, string key, string text)
        {
            if (npc == null)
                return;
            Say(text, key, npc.Gender.ToString(), npc.transform, false, true);
        }

        public static void Say(string text, string key, string gender, Transform source, bool interrupt, bool chatter)
        {
            if (string.IsNullOrEmpty(text) || ModManager.Instance == null)
                return;
            // Reason: the microphone is open while the player holds the voice key; a line spoken now (the greeting
            // of a talk opened with that key, mostly) would come out of the speakers into the recording and be
            // taken for the player's words. The line is still shown as text.
            if (NpcListen.Listening)
                return;
            int age;
            bool child;
            string feeling;
            Feel(key, out age, out child, out feeling);
            var data = new Dictionary<string, object>
            {
                { "text", text },
                { "key", key ?? "" },
                { "gender", gender ?? "" },
                { "source", source },
                { "interrupt", interrupt },
                { "chatter", chatter },
                { "age", age },
                { "child", child },
                { "feeling", feeling },
                { "voice", NpcVoiceLock.Of(key) },
            };
            string who = key;
            ModManager.Instance.SendModMessage(VoicesMod, "Speak", data, (message, result) =>
            {
                string held = result as string;
                if (!string.IsNullOrEmpty(held))
                    NpcVoiceLock.Keep(who, held);
            });
        }

        /// <summary>True while NPC Voices is still saying (or preparing) a line.</summary>
        public static bool Speaking
        {
            get
            {
                if (ModManager.Instance == null)
                    return false;
                bool busy = false;
                ModManager.Instance.SendModMessage(VoicesMod, "IsSpeaking", null, (message, data) =>
                {
                    if (data is bool)
                        busy = (bool)data;
                });
                return busy;
            }
        }

        // Reason: the voice follows what this person feels and whether they are a child; the words stay their own
        static void Feel(string key, out int age, out bool child, out string feeling)
        {
            age = -1;
            child = false;
            feeling = "";
            NpcProfile p = NpcProfileStore.FindByKey(key);
            if (p == null)
                return;
            age = p.Age;
            child = NpcLifeStage.IsChild(p);
            int best = p.Anger;
            feeling = "angry";
            if (p.Fear > best)
            {
                best = p.Fear;
                feeling = "afraid";
            }
            if (p.Sadness > best)
            {
                best = p.Sadness;
                feeling = "sad";
            }
            if (p.Joy > best)
            {
                best = p.Joy;
                feeling = "glad";
            }
            if (best >= 20)
                return;
            string mood = p.Mood == null ? "" : p.Mood.ToLowerInvariant();
            if (mood.IndexOf("ang") >= 0 || mood.IndexOf("irrit") >= 0)
                feeling = "angry";
            else if (mood.IndexOf("fear") >= 0 || mood.IndexOf("afraid") >= 0 || mood.IndexOf("uneas") >= 0)
                feeling = "afraid";
            else if (mood.IndexOf("sad") >= 0 || mood.IndexOf("grie") >= 0)
                feeling = "sad";
            else if (mood.IndexOf("glad") >= 0 || mood.IndexOf("cheer") >= 0 || mood.IndexOf("happ") >= 0)
                feeling = "glad";
            else
                feeling = "";
        }

        static Transform SourceOf(NpcTarget target)
        {
            if (target == null)
                return null;
            if (target.Mobile != null)
                return target.Mobile.transform;
            return target.Static != null ? target.Static.transform : null;
        }
    }
}
