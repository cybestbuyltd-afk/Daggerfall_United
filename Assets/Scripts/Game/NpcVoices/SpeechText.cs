// NPC Voices - keeps only the words a person says out loud.
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace NpcVoices
{
    public static class SpeechText
    {
        const int MaxChars = 700;

        /// <summary>Removes stage directions (*smiles*, (laughs), [notes]), tips and markup; empty if nothing is left to say.</summary>
        public static string Clean(string text)
        {
            if (string.IsNullOrEmpty(text))
                return "";
            string s = text.Replace('\n', ' ').Replace('\r', ' ');
            s = Regex.Replace(s, @"\*[^*]*\*", " ");
            s = Regex.Replace(s, @"\([^)]*\)", " ");
            s = Regex.Replace(s, @"\[[^\]]*\]", " ");
            s = Regex.Replace(s, @"<[^>]*>", " ");
            s = s.Replace("\"", "").Replace("_", " ");
            s = Regex.Replace(s, @"\s+", " ").Trim();
            if (s.Length > MaxChars)
            {
                // Reason: cut at a sentence end so the voice does not stop mid-word
                int cut = s.LastIndexOfAny(new[] { '.', '!', '?' }, MaxChars - 1);
                s = cut > MaxChars / 2 ? s.Substring(0, cut + 1) : s.Substring(0, MaxChars);
            }
            return Regex.IsMatch(s, @"[A-Za-z0-9]") ? s : "";
        }

        /// <summary>
        /// Splits a cleaned line into parts that are voiced one after another: a short first part (whole sentences,
        /// at least FirstChars) so speech starts quickly, then sentences joined up to about ChunkChars characters.
        /// </summary>
        public static List<string> Chunks(string clean)
        {
            return Chunks(clean, 300);
        }

        /// <summary>Same split as Chunks, but later parts stay under chunkChars characters.</summary>
        public static List<string> Chunks(string clean, int chunkChars)
        {
            // Reason: neural voices sound flat and robotic on very short pieces (Kokoro: under about 20 tokens) and
            // every split breaks the sentence melody, so pieces are whole sentences and not too small
            const int FirstChars = 70, TailChars = 40;
            var chunks = new List<string>();
            StringBuilder part = new StringBuilder();
            foreach (string sentence in Regex.Split(clean, @"(?<=[.!?])\s+"))
            {
                if (sentence.Length == 0)
                    continue;
                bool full = chunks.Count == 0 ? part.Length >= FirstChars : false;
                if (part.Length > 0 && (full || part.Length + 1 + sentence.Length > chunkChars))
                {
                    chunks.Add(part.ToString());
                    part.Length = 0;
                }
                if (part.Length > 0)
                    part.Append(' ');
                part.Append(sentence);
            }
            if (part.Length > 0)
            {
                // Reason: a lone short last sentence ("Farewell.") is joined to the part before it
                int last = chunks.Count - 1;
                if (last >= 0 && part.Length < TailChars && chunks[last].Length + 1 + part.Length <= chunkChars + TailChars)
                    chunks[last] = chunks[last] + " " + part;
                else
                    chunks.Add(part.ToString());
            }
            return chunks;
        }

        /// <summary>The whole line, in order, in pieces one cloud request can say. Nothing is left off.</summary>
        public static List<string> CloudPieces(string clean)
        {
            // Reason: one cloud request used to keep only the first 240 characters and the rest of the reply was never spoken
            const int Max = 200;
            var pieces = new List<string>();
            if (string.IsNullOrEmpty(clean))
                return pieces;
            foreach (string chunk in Chunks(clean, Max))
                SplitLong(chunk, Max, pieces);
            return pieces;
        }

        static void SplitLong(string text, int max, List<string> pieces)
        {
            string rest = text == null ? "" : text.Trim();
            while (rest.Length > max)
            {
                int cut = rest.LastIndexOf(' ', max);
                if (cut < max / 2)
                    cut = max;
                pieces.Add(rest.Substring(0, cut).Trim());
                rest = rest.Substring(cut).Trim();
            }
            if (rest.Length > 0)
                pieces.Add(rest);
        }

        /// <summary>JSON string literal in plain ASCII (other characters as \u escapes), so stdin encoding never matters.</summary>
        public static string JsonString(string text)
        {
            StringBuilder sb = new StringBuilder(text.Length + 2);
            sb.Append('"');
            foreach (char c in text)
            {
                if (c == '"' || c == '\\')
                    sb.Append('\\').Append(c);
                else if (c < 32 || c > 126)
                    sb.Append("\\u").Append(((int)c).ToString("x4"));
                else
                    sb.Append(c);
            }
            sb.Append('"');
            return sb.ToString();
        }
    }
}
