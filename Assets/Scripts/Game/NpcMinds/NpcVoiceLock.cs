// NPC Minds - a person's voice, written the first time they speak and never replaced.
// The same voice may be given to other people. Only a blank part is filled in later (a clip not installed yet).
using UnityEngine;

namespace NpcMinds
{
    public static class NpcVoiceLock
    {
        public static string Of(string key)
        {
            NpcProfile p = NpcProfileStore.FindByKey(key);
            return p != null && p.VoiceHeld != null ? p.VoiceHeld : "";
        }

        public static void Keep(string key, string held)
        {
            if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(held))
                return;
            NpcProfile p = NpcProfileStore.FindByKey(key);
            if (p == null)
                return;
            string next = string.IsNullOrEmpty(p.VoiceHeld) ? held : Merge(p.VoiceHeld, held);
            if (next == p.VoiceHeld)
                return;
            bool first = string.IsNullOrEmpty(p.VoiceHeld);
            p.VoiceHeld = next;
            NpcProfileStore.MarkDirty();
            if (first)
                Debug.Log("NPC Voices: " + p.Name + " keeps this voice for the game: " + next);
        }

        // Reason: a part already chosen stays; a part that was blank (no Chatterbox clips yet) can be filled once.
        static string Merge(string kept, string fresh)
        {
            string[] oldParts = kept.Split('|');
            string[] neu = fresh.Split('|');
            int n = oldParts.Length > neu.Length ? oldParts.Length : neu.Length;
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < n; i++)
            {
                if (i > 0)
                    sb.Append('|');
                string have = i < oldParts.Length ? oldParts[i] : "";
                string add = i < neu.Length ? neu[i] : "";
                sb.Append(have.Length > 0 ? have : add);
            }
            return sb.ToString();
        }
    }
}
