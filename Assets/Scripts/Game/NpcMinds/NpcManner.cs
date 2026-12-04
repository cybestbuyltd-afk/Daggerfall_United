// NPC Minds - each person speaks from their own traits, trade, skill and mood.
// A shared voice was brushing every offer off ("mind your own tasks") and neighbours
// were trading the same three sentences. The manner is saved with the person because
// the traits it reads are saved, and a civil talk moves those traits a little.
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcManner
    {
        static readonly Regex Offer = new Regex(
            @"\b(i('ll| will| can| could)\s+(fetch|get|bring|find|help|do)|let me (help|fetch|get|bring)|any work for you|a task for you|what do (u|you) need)\b",
            RegexOptions.IgnoreCase);
        static readonly Regex Harm = new Regex(@"\b(kill|hurt|rob|stab|attack|murder)\b", RegexOptions.IgnoreCase);
        static readonly Regex TheirJob = new Regex(@"\b(you|u)\b.*\b(bring|fetch|get)\b|\bnot me\b", RegexOptions.IgnoreCase);
        static string noted;

        /// <summary>True when the player is offering to do something, and not threatening.</summary>
        public static bool OffersHelp(string line)
        {
            if (string.IsNullOrEmpty(line) || Harm.IsMatch(line) || TheirJob.IsMatch(line))
                return false;
            if (Offer.IsMatch(line))
                return true;
            // Reason: a one-word "fetch" is the player offering to go and get something.
            string bare = line.Trim();
            return bare.Length <= 24 && Regex.IsMatch(bare, @"^(please\s+)?fetch\b", RegexOptions.IgnoreCase);
        }

        /// <summary>The person's own voice, placed at the top of the prompt so it is not lost under the rules.</summary>
        public static void Write(StringBuilder sb, NpcProfile p)
        {
            if (p == null)
                return;
            LifeState l = NpcSimStore.Life(p);
            string nature = NpcTraits.Words(l, 4);
            sb.Append("WHO YOU ARE (nobody else has this mind): You are ").Append(p.Name).Append(", ")
              .Append(string.IsNullOrEmpty(p.Personality) ? "your own person" : p.Personality).Append(". ");
            sb.Append("By nature you are ").Append(nature).Append(". ");
            if (!string.IsNullOrEmpty(p.Goal))
                sb.Append("You want ").Append(p.Goal).Append(". ");
            sb.Append("Right now you feel ").Append(string.IsNullOrEmpty(p.Mood) ? "calm" : p.Mood);
            if (!string.IsNullOrEmpty(p.FeelingWhy))
                sb.Append(" because ").Append(p.FeelingWhy);
            sb.Append(".\n");
            sb.Append("How ONLY you talk: ").Append(Habit(p, l)).Append(' ');
            sb.Append("Your trade (").Append(string.IsNullOrEmpty(p.Occupation) ? "your work" : p.Occupation)
              .Append(") shows in a detail, not in a lecture. ");
            sb.Append("You know your own mind: you notice when a feeling shifts and you can say so. ");
            sb.Append("You do not know everything. If a fact is not written here, say you do not know and ask. ");
            sb.Append("What you are told, you remember, and it changes what you say next time.\n");
            sb.Append("You are not on trial. A greeting, a question, news, or an offer to work for you is answered ")
              .Append("in this manner: interested, bored, amused, busy or warm. ");
            sb.Append("Be short if that is your nature: two sentences when you speak in short sentences. ")
              .Append("Do not read your traits aloud. A person's name is a name: never put \"the\" in front of it. ")
              .Append("Do not be hostile, and do not say \"mind your own tasks\", ")
              .Append("\"stick to your own tasks\" or a proverb, unless they just threatened or insulted you. ");
            sb.Append("If they offer to help, say what you actually need, or that you need nothing today. ")
              .Append("Do not open with \"Greetings, traveler\" or call the town humble. ")
              .Append("If they say the task is yours, it is yours.\n");
            if (noted != p.Key)
            {
                noted = p.Key;
                Debug.Log("NPC Minds manner: " + p.Name + " [" + (p.Personality ?? "") + "] " + nature + " | " + Habit(p, l));
            }
        }

        /// <summary>One stable habit from who they are. It chooses a way of speaking, not a new fact.</summary>
        static string Habit(NpcProfile p, LifeState l)
        {
            int trust = l.Trust < 0 ? 50 : l.Trust;
            if (l.Sociability >= 60)
                return "You use their name when you know it, and you ask one thing back about them or the town.";
            if (l.Curiosity >= 60)
                return "You answer, then ask one thing you do not already know, because you want to learn it.";
            if (l.Patience <= 38)
                return "You come to the point in few words. Short is your manner. Refusal is not.";
            if (l.Honesty >= 62)
                return "You say the uncomfortable part plainly, without a speech about trust.";
            if (l.Empathy >= 62)
                return "You notice whether they seem glad or hurt, and your answer shows that you noticed.";
            if (trust <= 35)
                return "You do not hand over a secret, but you still talk as yourself. An ordinary question gets an ordinary answer.";
            if (l.Generosity <= 35)
                return "You are careful with what is yours. You still answer, and you do not sneer.";
            int pick = Stable(p) % 3;
            if (pick == 0)
                return "You mention what you were doing, then answer.";
            if (pick == 1)
                return "You answer first, then add one true detail of your work.";
            return "You speak in plain sentences and you ask when you are unsure.";
        }

        static int Stable(NpcProfile p)
        {
            return (p.Key ?? p.Name ?? "").GetHashCode() & 0x7fffffff;
        }

        /// <summary>What one neighbour says to another about a real topic. They use the other person's name, and the topic sits inside the sentence.</summary>
        public static string Between(NpcProfile speaker, string topic, int turn, string other)
        {
            string raw = NpcProfileStore.Clip(string.IsNullOrEmpty(topic) ? "the day" : topic, 70);
            string low = Fit(raw, false);
            string up = Fit(raw, true);
            if (speaker == null)
                return To(other, "About " + low + ".");
            LifeState l = NpcSimStore.Life(speaker);
            string work = Work(speaker);
            bool last = turn >= 4;
            if (last)
            {
                if (l.Patience <= 40)
                    return To(other, "That is enough about " + low + ".");
                if (l.Sociability >= 60)
                    return To(other, "Tell me if you hear more about " + low + ".");
                return To(other, "We can leave " + low + " there.");
            }
            if (turn <= 1)
            {
                if (l.Curiosity >= 58)
                    return To(other, "Have you heard anything about " + low + "?");
                if (l.Caution >= 62)
                    return To(other, "I am not sure I believe it, this talk of " + low + ".");
                if (l.Sociability <= 38)
                    return up + ". Well?";
                return To(other, "I have been thinking about " + low + ".");
            }
            if (l.Honesty >= 60)
                return "I will say it plain. " + up + " matters to me." + work;
            if (l.Generosity <= 38)
                return "If " + low + ", what does it cost us?" + work;
            if (l.Empathy >= 60)
                return "I keep thinking who gets hurt, if " + low + ".";
            if (l.Ambition >= 62)
                return "There may be something in it for us, this business of " + low + ".";
            return "I have turned it over. " + up + " is not settled." + work;
        }

        /// <summary>The other person's first name, then the sentence with a small letter, as speech does.</summary>
        static string To(string other, string sentence)
        {
            if (string.IsNullOrEmpty(sentence))
                return "";
            if (string.IsNullOrEmpty(other))
                return sentence;
            int cut = other.IndexOf(' ');
            string first = cut < 0 ? other : other.Substring(0, cut);
            return first + ", " + char.ToLower(sentence[0]) + (sentence.Length > 1 ? sentence.Substring(1) : "");
        }

        /// <summary>A small true detail of their trade, never a made-up event.</summary>
        static string Work(NpcProfile p)
        {
            if (p == null || string.IsNullOrEmpty(p.Occupation) || p.Occupation == "child")
                return "";
            return " It sits with my work as a " + p.Occupation + ".";
        }

        /// <summary>A common first word is lowered inside a sentence. A name stays as it was written.</summary>
        static string Fit(string s, bool start)
        {
            if (string.IsNullOrEmpty(s))
                return s;
            int cut = s.IndexOf(' ');
            string first = cut < 0 ? s : s.Substring(0, cut);
            bool common = first.Equals("whether", System.StringComparison.OrdinalIgnoreCase)
                || first.Equals("the", System.StringComparison.OrdinalIgnoreCase)
                || first.Equals("a", System.StringComparison.OrdinalIgnoreCase)
                || first.Equals("an", System.StringComparison.OrdinalIgnoreCase)
                || first.Equals("if", System.StringComparison.OrdinalIgnoreCase)
                || first.Equals("how", System.StringComparison.OrdinalIgnoreCase)
                || first.Equals("what", System.StringComparison.OrdinalIgnoreCase)
                || first.Equals("who", System.StringComparison.OrdinalIgnoreCase);
            if (!common)
                return s;
            if (start)
                return Cap(s);
            return char.ToLower(s[0]) + (s.Length > 1 ? s.Substring(1) : "");
        }

        static string Cap(string s)
        {
            if (string.IsNullOrEmpty(s))
                return s;
            return char.ToUpper(s[0]) + (s.Length > 1 ? s.Substring(1) : "");
        }

        /// <summary>A civil talk moves the person a little: an offer is remembered, curiosity grows, trust a step.</summary>
        public static void Notice(NpcProfile p, string playerLine, NpcReply r)
        {
            if (p == null || r == null || string.IsNullOrEmpty(playerLine) || r.Hostility >= 2)
                return;
            string line = playerLine.Trim();
            if (line.Length < 3)
                return;
            LifeState l = NpcSimStore.Life(p);
            if (OffersHelp(line))
            {
                NpcTraits.Shape(p, "trust", 1, null);
                NpcFeelings.Feel(p, 16, 0, 0, 0, 0, "they offered to help");
                NpcFeelings.SyncMoodWord(p);
                NpcProfileStore.AddMemory(p, "They offered to help me: " + NpcProfileStore.Clip(line, 80));
                return;
            }
            string mark = "heard a person out";
            string today = NpcWorldStore.Today() + "|" + mark;
            bool heard = l.Lessons != null && l.Lessons.Exists(x => x == today);
            if (heard)
                return;
            NpcTraits.Shape(p, l.Curiosity >= 50 ? "curiosity" : "sociability", 1, mark);
            if (l.Sociability >= 55)
                NpcFeelings.Feel(p, 4, 0, 0, 0, 0, "a civil word");
        }
    }
}
