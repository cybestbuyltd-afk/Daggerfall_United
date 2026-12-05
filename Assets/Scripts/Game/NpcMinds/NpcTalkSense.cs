// NPC Minds - a rude line is heard, and a job offer does not also say there is no work.
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace NpcMinds
{
    public static class NpcTalkSense
    {
        static readonly Regex Rude = new Regex(
            @"\b(you('re| are)?\s+(an?\s+)?(idiot|moron|fool|stupid|dumb|ugly|worthless|pathetic|useless|liar|coward|hag|cow|dog|cur|scum|trash|witch|bastard|bitch)|shut\s+up|piss\s+off|screw\s+you|sod\s+off|get\s+lost|go\s+to\s+hell|i\s+hate\s+you|you\s+stink|you\s+smell|watch\s+your\s+mouth)\b",
            RegexOptions.IgnoreCase);
        static readonly Regex Stung = new Regex(
            @"\b(how dare|watch your|rude|insult|mind your tongue|speak to me like|that is enough|i will not be|hold your tongue|apologi[sz]e|ugly words|don't you dare|do not dare)\b",
            RegexOptions.IgnoreCase);
        static readonly Regex Refuse = new Regex(
            @"\b(nothing for you|no work for you|nothing i can offer|haven't any work|have no work|have nothing|not looking for help|no task for you)\b",
            RegexOptions.IgnoreCase);
        static readonly Regex Offer = new Regex(
            @"\b(clean\s+\w+\s+out|clear\s+(them|it|the)|help me|a job|a task|for a reward|if you('re| are) willing|rats|spiders)\b",
            RegexOptions.IgnoreCase);
        static readonly Regex Them = new Regex(@"\b(clean|clear)\s+them\s+out\b", RegexOptions.IgnoreCase);

        /// <summary>A plainly rude line is rated rude when the reply left it at fine.</summary>
        public static void NoticeRudeness(NpcReply r, string playerLine)
        {
            if (r == null || r.Hostility >= NpcThreats.VileInsult)
                return;
            if (!Rude.IsMatch(playerLine ?? ""))
                return;
            r.Hostility = 1;
            if (r.DispositionChange > -4)
                r.DispositionChange = -6;
        }

        /// <summary>The spoken answer shows they heard the slight, when it otherwise ignored it.</summary>
        public static void ShowRudeness(NpcReply r, string playerLine)
        {
            if (r == null || r.Hostility != 1 || !Rude.IsMatch(playerLine ?? ""))
                return;
            if (Stung.IsMatch(r.Say ?? ""))
                return;
            // Reason: "Watch your tongue" is what they answer with; the rest of the line still follows.
            string sting = "Watch your tongue.";
            r.Say = string.IsNullOrEmpty(r.Say) ? sting : sting + " " + r.Say;
        }

        /// <summary>
        /// "Nothing for you, but you can help me clean them out" keeps the job and drops the refusal.
        /// A refusal with no task does not also hand over a job.
        /// </summary>
        public static void StraightenWork(NpcReply r)
        {
            if (r == null || string.IsNullOrEmpty(r.Say) || !Refuse.IsMatch(r.Say))
                return;
            string say = r.Say;
            bool quest = r.Action == "quest" || (r.Quest != null && !string.IsNullOrEmpty(r.Quest.Kind));
            if (!quest && !Offer.IsMatch(r.Say))
                return;
            string kept = KeepOffer(r.Say);
            if (kept.Length == 0)
            {
                if (quest)
                {
                    r.Action = "none";
                    r.Quest = null;
                    r.QuestType = "";
                }
                return;
            }
            r.Say = NameThem(kept, r.Quest);
            if (r.Say != say)
                r.AlreadySaid = "";
        }

        static string KeepOffer(string say)
        {
            Match but = Regex.Match(say, @"\b(but|however)\b", RegexOptions.IgnoreCase);
            if (but.Success)
            {
                string left = say.Substring(0, but.Index);
                string right = say.Substring(but.Index + but.Length).Trim();
                if (Refuse.IsMatch(left) && right.Length > 0)
                    return Cap(right);
            }
            string[] parts = Regex.Split(say, @"(?<=[.!?])\s+");
            var kept = new List<string>();
            for (int i = 0; i < parts.Length; i++)
            {
                string piece = parts[i].Trim();
                if (piece.Length == 0 || Refuse.IsMatch(piece))
                    continue;
                kept.Add(piece);
            }
            if (kept.Count == 0)
                return "";
            return string.Join(" ", kept.ToArray());
        }

        static string NameThem(string say, QuestRequest quest)
        {
            if (quest == null || !Them.IsMatch(say))
                return say;
            string foe = FoeWord(quest.Foe);
            if (foe.Length == 0)
                return say;
            return Them.Replace(say, "clear the " + foe + " out");
        }

        static string FoeWord(string foe)
        {
            if (string.IsNullOrEmpty(foe))
                return "";
            string f = foe.Replace('_', ' ').ToLowerInvariant();
            if (f.IndexOf("rat") >= 0)
                return "rats";
            if (f.IndexOf("spider") >= 0)
                return "spiders";
            if (f.IndexOf("bat") >= 0)
                return "bats";
            if (f.IndexOf("orc") >= 0)
                return "orcs";
            if (f.IndexOf("skeleton") >= 0)
                return "skeletons";
            return f;
        }

        static string Cap(string s)
        {
            if (string.IsNullOrEmpty(s))
                return "";
            return char.ToUpper(s[0]) + (s.Length > 1 ? s.Substring(1) : "");
        }
    }
}
