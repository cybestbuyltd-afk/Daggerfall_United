// NPC Minds - how the player's last line was said. A shout, a raised voice or a quiet one is measured from the
// microphone. A laugh written in the words is a fact too. Jokes, sarcasm and anger are for the person to hear
// and answer; the game does not invent those.
using System;
using System.Text.RegularExpressions;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcVoiceTone
    {
        static float calm = -1f;
        static string manner;
        static string bound;

        static readonly Regex Laugh = new Regex(@"\b(ha(ha)+|he(he)+|ha ha|he he|ah ha|hee hee)\b", RegexOptions.IgnoreCase);

        public static void Clear()
        {
            manner = null;
            bound = null;
        }

        /// <summary>Loudness of one recording, against how this player has been speaking.</summary>
        public static void Measure(float peak, float rms)
        {
            manner = null;
            bound = null;
            // Reason: the first line sets a calm level. Later lines are a shout only when they are much louder,
            // or so loud the microphone clips. A hot microphone is not treated as shouting on every line.
            if (peak >= 0.65f || (calm > 0f && rms > calm * 2.2f && peak > 0.18f))
                manner = "shouting";
            else if (calm > 0f && rms > calm * 1.55f && peak > 0.12f)
                manner = "raised";
            else if (calm > 0f && rms < calm * 0.45f && peak < 0.08f)
                manner = "quiet";
            if (manner != "shouting")
                calm = calm < 0f ? rms : calm * 0.7f + rms * 0.3f;
            if (manner != null)
                Debug.Log("NPC Minds voice tone: " + manner + " (peak " + peak.ToString("0.00") + ", rms " + rms.ToString("0.00") + ")");
        }

        /// <summary>The transcript that belongs to the recording just measured.</summary>
        public static void Bind(string line)
        {
            if (manner == null)
                return;
            bound = line ?? "";
        }

        /// <summary>What was truly heard in this line, or empty. A typed line gets only what is in the letters.</summary>
        public static string Note(string line)
        {
            string heard = null;
            if (manner != null && bound != null && Same(line, bound))
            {
                heard = manner;
                manner = null;
                bound = null;
            }
            bool laugh = Laughing(line);
            bool caps = ShoutedText(line);
            if (heard == null && !laugh && !caps)
                return "";
            string note = "You heard how it was said:";
            if (heard == "shouting" || (heard != "quiet" && heard != "raised" && caps))
                note += " they are shouting.";
            else if (heard == "raised")
                note += " their voice is raised.";
            else if (heard == "quiet")
                note += " they are speaking quietly.";
            else if (caps)
                note += " the words are shouted.";
            if (laugh)
                note += " They laughed.";
            return note + "\n";
        }

        /// <summary>Told on every free-talk line: answer the manner, and do not treat sarcasm as praise.</summary>
        public static string Manner()
        {
            return "(Hear the tone, not only the words. A joke: laugh if you would. Sarcasm: you notice the mockery and answer it, you do not take it as plain praise. Anger: you feel it. A shout: you are startled and you answer the shout.)\n";
        }

        static bool Laughing(string line)
        {
            return !string.IsNullOrEmpty(line) && Laugh.IsMatch(line);
        }

        static bool ShoutedText(string line)
        {
            if (string.IsNullOrEmpty(line))
                return false;
            int bangs = 0, upper = 0, letters = 0;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (c == '!')
                    bangs++;
                if (!char.IsLetter(c))
                    continue;
                letters++;
                if (char.IsUpper(c))
                    upper++;
            }
            return bangs >= 3 || (letters >= 8 && upper * 2 > letters);
        }

        static bool Same(string a, string b)
        {
            return string.Equals(Flat(a), Flat(b), StringComparison.OrdinalIgnoreCase);
        }

        static string Flat(string s)
        {
            if (string.IsNullOrEmpty(s))
                return "";
            return Regex.Replace(s.Trim(), @"\s+", " ");
        }
    }
}
