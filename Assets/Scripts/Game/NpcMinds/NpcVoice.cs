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
            var data = new Dictionary<string, object>
            {
                { "text", text },
                { "key", key ?? "" },
                { "gender", gender ?? "" },
                { "source", source },
                { "interrupt", interrupt },
                { "chatter", chatter },
            };
            ModManager.Instance.SendModMessage(VoicesMod, "Speak", data);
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
