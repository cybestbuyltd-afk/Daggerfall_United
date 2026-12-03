// NPC Voices - picks a Piper speaker for each person: the same person always gets the same voice,
// and men and women get voices of their own sex where the voice model allows it.
using UnityEngine;

namespace NpcVoices
{
    public static class VoiceCatalog
    {
        // Reason: Piper's voice files carry no speaker sex, so en_GB-vctk-medium was sorted by measured pitch
        // (median F0 below / above 165 Hz; 47 male and 62 female, as in the VCTK corpus); borderline voices are left out.
        static readonly int[] VctkMale =
        {
            4, 5, 7, 9, 10, 12, 13, 16, 20, 23, 24, 25, 26, 28, 29, 32, 38, 47, 50, 55, 57, 60, 61, 62, 64, 67, 69, 70,
            71, 75, 76, 79, 81, 82, 92, 93, 95, 96, 97, 98, 102, 104, 105, 106,
        };
        static readonly int[] VctkFemale =
        {
            0, 1, 2, 3, 6, 8, 11, 14, 15, 17, 18, 21, 22, 27, 30, 31, 33, 34, 35, 36, 37, 39, 40, 41, 42, 43, 44, 45, 46,
            48, 49, 51, 52, 53, 54, 56, 58, 59, 63, 65, 66, 72, 73, 74, 77, 78, 85, 86, 87, 88, 89, 90, 91, 94, 99,
            100, 101, 103, 107, 108,
        };

        /// <summary>Speaker id for a person, stable across sessions (hash of their key).</summary>
        public static int Speaker(string modelName, int speakerCount, string key, string gender)
        {
            if (speakerCount <= 1)
                return 0;
            int hash = Hash(string.IsNullOrEmpty(key) ? "someone" : key);
            bool vctk = modelName != null && modelName.ToLowerInvariant().Contains("vctk");
            if (vctk && IsFemale(gender))
                return VctkFemale[hash % VctkFemale.Length];
            if (vctk && IsMale(gender))
                return VctkMale[hash % VctkMale.Length];
            return hash % speakerCount;
        }

        /// <summary>Small per-person pitch shift (0.95 - 1.05) so two people sharing a speaker still differ.</summary>
        public static float Pitch(string key)
        {
            int hash = Hash((key ?? "") + "#pitch");
            return 0.95f + (hash % 11) * 0.01f;
        }

        static bool IsFemale(string gender)
        {
            return !string.IsNullOrEmpty(gender) && gender.Trim().ToLowerInvariant().StartsWith("f");
        }

        static bool IsMale(string gender)
        {
            return !string.IsNullOrEmpty(gender) && gender.Trim().ToLowerInvariant().StartsWith("m");
        }

        // Reason: string.GetHashCode differs between runtimes and runs, which would change voices between sessions
        public static int Hash(string text)
        {
            if (text == null)
                text = "";
            unchecked
            {
                uint hash = 2166136261;
                foreach (char c in text)
                {
                    hash ^= c;
                    hash *= 16777619;
                }
                return (int)(hash & 0x7fffffff);
            }
        }
    }
}
