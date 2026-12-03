// NPC Voices - the voice a person is given the first time they speak, kept for the rest of this game.
// Several people may be given the same voice. Mood, age and a child's higher pitch change the delivery only.
using System;
using System.Collections.Generic;
using System.IO;

namespace NpcVoices
{
    public static class VoiceHeld
    {
        // Reason: the same lists the engines already use, so the first saved choice is the voice they have now.
        static readonly string[] CloudWomen =
        {
            "Kore", "Leda", "Aoede", "Zephyr", "Callirrhoe", "Despina", "Erinome", "Achernar",
            "Gacrux", "Sulafat", "Laomedeia", "Vindemiatrix"
        };
        static readonly string[] CloudMen =
        {
            "Charon", "Fenrir", "Orus", "Puck", "Enceladus", "Iapetus", "Umbriel", "Algieba",
            "Algenib", "Rasalgethi", "Schedar", "Achird"
        };
        static readonly string[] KokoroWomen =
        {
            "af_heart", "af_bella", "af_nicole", "bf_emma", "af_aoede", "af_kore", "af_sarah", "bf_isabella"
        };
        static readonly string[] KokoroMen = { "am_michael", "am_fenrir", "am_puck", "bm_george", "bm_fable" };

        public static string Piper = "";
        public static string Cloud = "";
        public static string Kokoro = "";
        public static string Clip = "";

        public static void Clear()
        {
            Piper = Cloud = Kokoro = Clip = "";
        }

        /// <summary>The saved choice for the line about to be spoken. Empty parts are not used.</summary>
        public static void Use(string held)
        {
            string[] p = Parts(held);
            Piper = At(p, 0);
            Cloud = At(p, 1);
            Kokoro = At(p, 2).Length > 0 && At(p, 3).Length > 0 && At(p, 4).Length > 0
                ? At(p, 2) + "|" + At(p, 3) + "|" + At(p, 4) : "";
            Clip = At(p, 5);
        }

        /// <summary>
        /// Fills any part not already chosen. A part that is set is kept, so a later sex, age or list never moves them.
        /// </summary>
        public static string Resolve(string saved, string key, string gender)
        {
            string[] p = Parts(saved);
            string piper = At(p, 0);
            string cloud = At(p, 1);
            string first = At(p, 2);
            string second = At(p, 3);
            string weight = At(p, 4);
            string clip = At(p, 5);
            string who = string.IsNullOrEmpty(key) ? "someone" : key;
            if (piper.Length == 0)
                piper = VoiceCatalog.Speaker(PiperEngine.PreferredModel, 109, who, gender).ToString();
            if (cloud.Length == 0)
                cloud = CloudOf(who, gender);
            if (first.Length == 0 || second.Length == 0 || weight.Length == 0)
            {
                string[] blend = KokoroBlend(who, gender).Split('|');
                first = blend[0];
                second = blend[1];
                weight = blend[2];
            }
            if (clip.Length == 0)
                clip = ChatterClip(who, gender);
            return piper + "|" + cloud + "|" + first + "|" + second + "|" + weight + "|" + clip;
        }

        /// <summary>The cloud voice for this line: the one kept for them, else the one their key falls on.</summary>
        public static string CloudName(string key, string gender)
        {
            return Cloud.Length > 0 ? Cloud : CloudOf(string.IsNullOrEmpty(key) ? "someone" : key, gender);
        }

        public static string CloudOf(string key, string gender)
        {
            string[] pool = Pool(CloudWomen, CloudMen, gender);
            int n = CloudHash(key + "|voice");
            if (n < 0)
                n = -n;
            return pool[n % pool.Length];
        }

        /// <summary>Test help: the same person keeps one voice, and another person may be given that voice too.</summary>
        public static string Test()
        {
            string a = Resolve("", "voice-lock-a", "Female");
            string again = Resolve("", "voice-lock-a", "Female");
            string kept = Resolve(a, "voice-lock-a", "Male");
            string other = Resolve("", "voice-lock-b", "Female");
            string custom = Resolve("4|Kore|af_heart|af_bella|80|f0.wav", "voice-lock-a", "Male");
            bool same = a == again;
            bool held = a == kept;
            bool untouched = custom == "4|Kore|af_heart|af_bella|80|f0.wav";
            string piperA = a.Split('|')[0];
            string piperB = other.Split('|')[0];
            return "same=" + same + " kept=" + held + " untouched=" + untouched +
                   " voice=" + a + " otherPiper=" + piperB + " shared=" + (piperA == piperB);
        }

        static string KokoroBlend(string key, string gender)
        {
            string[] pool = Pool(KokoroWomen, KokoroMen, gender);
            int h = VoiceCatalog.Hash(key);
            string first = pool[h % pool.Length];
            var same = new List<string>();
            for (int i = 0; i < pool.Length; i++)
                if (pool[i].Length > 0 && pool[i][0] == first[0] && pool[i] != first)
                    same.Add(pool[i]);
            if (same.Count == 0)
                same.Add(first);
            string second = same[(h / 7) % same.Count];
            int weight = 70 + ((h / 49) % 21);
            return first + "|" + second + "|" + weight.ToString();
        }

        static string ChatterClip(string key, string gender)
        {
            string dir = Path.Combine(NeuralEngine.FolderOf(NeuralEngine.ChatterboxKind), "voices");
            if (!Directory.Exists(dir))
                return "";
            string[] files = Directory.GetFiles(dir, "*.wav");
            Array.Sort(files, StringComparer.Ordinal);
            bool woman = Female(gender);
            bool man = Male(gender);
            var pool = new List<string>();
            for (int i = 0; i < files.Length; i++)
            {
                string name = Path.GetFileName(files[i]).ToLowerInvariant();
                if ((woman && name.StartsWith("f")) || (man && name.StartsWith("m")) || (!woman && !man))
                    pool.Add(Path.GetFileName(files[i]));
            }
            if (pool.Count == 0)
                return "";
            return pool[VoiceCatalog.Hash(key) % pool.Count];
        }

        static string[] Pool(string[] women, string[] men, string gender)
        {
            if (Female(gender))
                return women;
            if (Male(gender))
                return men;
            var all = new string[women.Length + men.Length];
            Array.Copy(women, 0, all, 0, women.Length);
            Array.Copy(men, 0, all, women.Length, men.Length);
            return all;
        }

        static bool Female(string gender)
        {
            return !string.IsNullOrEmpty(gender) && gender.Trim().ToLowerInvariant().StartsWith("f");
        }

        static bool Male(string gender)
        {
            return !string.IsNullOrEmpty(gender) && gender.Trim().ToLowerInvariant().StartsWith("m");
        }

        // Reason: the same sum the cloud voice used before this was saved, so an adult keeps the voice they had.
        static int CloudHash(string text)
        {
            unchecked
            {
                int h = 23;
                for (int i = 0; text != null && i < text.Length; i++)
                    h = h * 31 + text[i];
                return h;
            }
        }

        static string[] Parts(string saved)
        {
            return string.IsNullOrEmpty(saved) ? new string[0] : saved.Split('|');
        }

        static string At(string[] parts, int i)
        {
            return parts != null && i < parts.Length && parts[i] != null ? parts[i] : "";
        }
    }
}
