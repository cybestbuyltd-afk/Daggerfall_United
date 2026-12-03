// NPC Voices - how a line is said: a child's voice, and an adult's feeling.
using UnityEngine;

namespace NpcVoices
{
    public static class VoiceFeel
    {
        /// <summary>Playback pitch. Offline children are raised, because those engines have no child voice.</summary>
        public static float Pitch(string key, bool child, int age, string feeling, bool cloud)
        {
            if (child)
            {
                // Reason: the cloud model is already told to sound like a child, so a second big lift turns it squeaky
                if (cloud)
                    return 1.04f;
                int years = age < 4 ? 8 : Mathf.Min(age, 15);
                return Mathf.Clamp(1.16f + (16 - years) * 0.02f, 1.18f, 1.42f);
            }
            float person = VoiceCatalog.Pitch(key);
            float mood = 1f;
            if (feeling == "angry")
                mood = 0.96f;
            else if (feeling == "afraid")
                mood = 1.05f;
            else if (feeling == "sad")
                mood = 0.97f;
            else if (feeling == "glad")
                mood = 1.03f;
            return Mathf.Clamp(person * mood, 0.9f, 1.1f);
        }

        /// <summary>Speed for engines that can change it per line. Piper cannot, and ignores this.</summary>
        public static float Rate(string feeling, bool child)
        {
            float rate = 1f;
            if (feeling == "angry")
                rate = 1.06f;
            else if (feeling == "afraid")
                rate = 1.1f;
            else if (feeling == "sad")
                rate = 0.88f;
            else if (feeling == "glad")
                rate = 1.04f;
            if (child)
                rate *= 1.05f;
            return rate;
        }

        /// <summary>Chatterbox exaggeration: the settings slider, then a rise from what the person feels.</summary>
        public static float Exaggerate(string feeling, bool child, float slider)
        {
            float x = slider < 0.2f ? 0.5f : slider;
            if (feeling == "angry" || feeling == "afraid")
                x += 0.4f;
            else if (feeling == "glad")
                x += 0.25f;
            else if (feeling == "sad")
                x += 0.1f;
            else
                x += 0.15f;
            if (child)
                x = Mathf.Min(x, 0.75f);
            return Mathf.Clamp(x, 0.25f, 1.35f);
        }

        /// <summary>Delivery note for the cheap cloud voice. It steers tone; it is not extra spoken words.</summary>
        public static string Instruction(bool child, int age, string feeling)
        {
            if (child)
            {
                int years = age < 4 ? 8 : age;
                return "You are a child of " + years +
                       ". Speak higher and lighter, in short plain words, like a child, with a little feeling. Do not sound like an adult.";
            }
            return "You are an adult. Speak with real feeling, " + Tone(feeling) +
                   ". Not flat and not theatrical. Do not add words.";
        }

        static string Tone(string feeling)
        {
            if (feeling == "angry")
                return "irritated and a little sharper";
            if (feeling == "afraid")
                return "uneasy and a little quicker";
            if (feeling == "sad")
                return "quieter and slower";
            if (feeling == "glad")
                return "warmer";
            return "with a natural rise and fall";
        }
    }
}
