// NPC Minds - hard fixes when the model greets a known face as "stranger", denies knowing
// the player, or brushes off "tell me about yourself" with "I already spoke about that".
using System.Text.RegularExpressions;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;

namespace NpcMinds
{
    public static class NpcClever
    {
        static readonly Regex BrushOff = new Regex(
            @"\b(i\s+already\s+(spoke|told|said|talked)|already\s+(spoke|told|said)\s+about\s+(that|it|myself)|" +
            @"as\s+i\s+(already\s+)?(said|told)|we\s+(already\s+)?(covered|went\s+over)\s+that|" +
            @"i\s+won'?t\s+repeat|i\s+just\s+told\s+you)\b",
            RegexOptions.IgnoreCase);
        static readonly Regex DenyKnow = new Regex(
            @"\b((do\s+not|don'?t|never)\s+know\s+you|(never|not)\s+(seen|met)\s+you|" +
            @"stranger\s+to\s+me|who\s+are\s+you\b|i\s+know\s+you\s+not|" +
            @"(don'?t|do\s+not)\s+(believe\s+we('?ve|\s+have)\s+(met|crossed)|recall\s+seeing\s+you)|" +
            @"haven'?t\s+(met|seen)\s+you|not\s+met\s+before)\b",
            RegexOptions.IgnoreCase);
        // Reason: keep "no stranger" / "not a stranger" intact while scrubbing "hey stranger".
        static readonly Regex StrangerWord = new Regex(@"(?<!\bno\s)(?<!\bnot\s+a\s)\bstranger\b", RegexOptions.IgnoreCase);
        static readonly Regex AskKnow = new Regex(
            @"\b(do\s+you\s+know\s+me|know\s+who\s+i\s+am|remember\s+me|have\s+we\s+met)\b",
            RegexOptions.IgnoreCase);
        static readonly Regex AskSelf = new Regex(
            @"\b(tell\s+me\s+about\s+(yourself|you\b|your\s+(life|story|past|work|trade|day))|who\s+are\s+you|what\s+do\s+you\s+do)\b",
            RegexOptions.IgnoreCase);
        static readonly Regex ClaimMan = new Regex(
            @"\b(i\s+am\s+(a\s+)?(man|male)|i'?m\s+(a\s+)?(man|male)|i\s+am\s+no\s+woman)\b",
            RegexOptions.IgnoreCase);
        static readonly Regex ClaimWoman = new Regex(
            @"\b(i\s+am\s+(a\s+)?(woman|female|lady)|i'?m\s+(a\s+)?(woman|female|lady)|i\s+am\s+no\s+man)\b",
            RegexOptions.IgnoreCase);

        /// <summary>True when this person has a durable record of knowing the player.</summary>
        public static bool KnowsPlayer(NpcProfile p)
        {
            // Reason: TimesMet may still be 0 mid-talk; chat, bond, and last-met minute also prove familiarity.
            return p != null && (p.TimesMet > 0 || p.LastMetMinute >= 0 ||
                !string.IsNullOrEmpty(p.Bond) || (p.Chat != null && p.Chat.Count > 0));
        }

        /// <summary>Rewrite hollow or false lines so talk stays clever and truthful.</summary>
        public static void Fix(NpcProfile p, string kind, string playerLine, NpcReply r)
        {
            if (p == null || r == null)
                return;
            string line = playerLine ?? "";
            string before = r.Say ?? "";
            bool known = KnowsPlayer(p);
            bool askKnow = kind == NpcBrain.KindTalk && AskKnow.IsMatch(line);
            // Reason: somebody who chose to refuse or to end the talk may say "I told you already" or "I do not know
            // you" - it is not a hollow line to be swapped for their life story.
            bool holds = kind == NpcBrain.KindTalk && NpcStance.Withholding(p);
            bool askSelf = kind == NpcBrain.KindSelf || (kind == NpcBrain.KindTalk && !holds && AskSelf.IsMatch(line));
            string name = PlayerName();
            bool brush = BrushOff.IsMatch(r.Say ?? "") && !holds;

            if (askKnow && known)
                r.Say = KnownAdmit(p, name);
            else if (askKnow && !known &&
                     (string.IsNullOrEmpty(r.Say) || DenyKnow.IsMatch(r.Say) ||
                      Regex.IsMatch(r.Say ?? "", @"^\W*no\b", RegexOptions.IgnoreCase)))
                // Reason: first meeting this talk - honest, but not a flat "no" that sounds dim.
                r.Say = "We've only just begun speaking - I don't know you well yet. I'm " +
                        FirstName(p) + ", " + Role(p) + ".";
            else if (known && (kind == NpcBrain.KindGreet || StrangerWord.IsMatch(r.Say ?? "")) &&
                     (string.IsNullOrEmpty(r.Say) || DenyKnow.IsMatch(r.Say) || StrangerWord.IsMatch(r.Say)))
                r.Say = kind == NpcBrain.KindGreet ? KnownGreet(p, name) : ScrubStranger(r.Say, name);

            if (askSelf && (string.IsNullOrEmpty(r.Say) || brush || DenyKnow.IsMatch(r.Say)))
                r.Say = SelfLine(p);
            else if (!askKnow && brush &&
                     (askSelf || kind == NpcBrain.KindSelf || kind == NpcBrain.KindGreet))
                r.Say = askSelf || kind == NpcBrain.KindSelf ? SelfLine(p) : ScrubStranger(SelfLine(p), name);

            if (known && !string.IsNullOrEmpty(r.Say) && StrangerWord.IsMatch(r.Say))
                r.Say = ScrubStranger(r.Say, name);

            // Reason: model sometimes claims the wrong sex; truth is the profile Gender field.
            if (!string.IsNullOrEmpty(r.Say) && !string.IsNullOrEmpty(p.Gender))
            {
                bool female = p.Gender.StartsWith("F", System.StringComparison.OrdinalIgnoreCase);
                if (female && ClaimMan.IsMatch(r.Say))
                    r.Say = "I am a woman - " + FirstName(p) + ", " + Role(p) + WorkBit(p) + ".";
                else if (!female && ClaimWoman.IsMatch(r.Say))
                    r.Say = "I am a man - " + FirstName(p) + ", " + Role(p) + WorkBit(p) + ".";
            }

            // Reason: a repeated ordinary question was being replaced with the biography, read in the third person.
            if (!askSelf && BioRead(p, r.Say))
            {
                string prev = LastOwn(p);
                r.Say = string.IsNullOrEmpty(prev) ? "I have nothing further to tell you." : prev;
            }
            r.Say = NpcChildMind.Clamp(p, r.Say);
            NpcStance.Enforce(p, kind, r); // Reason: a talk the person chose to end is ended by the game (item 4).
            if (r.Say != before)
                NpcHandover.Dbg("H196", "clever fix", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"kind\":" + NpcHandover.Q(kind) +
                    ",\"known\":" + NpcHandover.B(known) + ",\"before\":" + NpcHandover.Q(NpcProfileStore.Clip(before, 120)) +
                    ",\"after\":" + NpcHandover.Q(NpcProfileStore.Clip(r.Say, 160)) + "}");
        }

        static string ScrubStranger(string say, string player)
        {
            if (string.IsNullOrEmpty(say))
                return say;
            string who = string.IsNullOrEmpty(player) ? "friend" : player;
            return StrangerWord.Replace(say, who);
        }

        /// <summary>True when a spoken line still addresses the player as a stranger.</summary>
        public static bool HasStranger(string say)
        {
            return !string.IsNullOrEmpty(say) && StrangerWord.IsMatch(say);
        }

        /// <summary>Public greeting used when vanilla falls back to "Good day, stranger".</summary>
        public static string KnownGreetPublic(NpcProfile p)
        {
            return KnownGreet(p, PlayerName());
        }

        static string PlayerName()
        {
            PlayerEntity pe = GameManager.Instance != null ? GameManager.Instance.PlayerEntity : null;
            return pe != null && !string.IsNullOrEmpty(pe.Name) ? pe.Name : "";
        }

        static string FirstName(NpcProfile p)
        {
            if (p == null || string.IsNullOrEmpty(p.Name))
                return "someone of this town";
            int sp = p.Name.IndexOf(' ');
            return sp > 0 ? p.Name.Substring(0, sp) : p.Name;
        }

        static string Role(NpcProfile p)
        {
            if (!string.IsNullOrEmpty(p.Occupation))
                return NpcWords.A(p.Occupation) + " here";
            return string.IsNullOrEmpty(p.Role) ? "a local" : "a " + p.Role.ToLowerInvariant();
        }

        static string KnownGreet(NpcProfile p, string player)
        {
            string who = string.IsNullOrEmpty(player) ? "you" : player;
            string ago = p.LastMetMinute >= 0 ? " - last time was " + NpcGreeting.Ago(p) + " ago" : "";
            return "Ah, " + who + ". Good to see you again" + ago + ".";
        }

        static string KnownAdmit(NpcProfile p, string player)
        {
            string who = string.IsNullOrEmpty(player) ? "you" : player;
            string times = p.TimesMet > 0 ? " We have spoken " + p.TimesMet + " time" + (p.TimesMet == 1 ? "" : "s") + " before." : "";
            return "Yes, I know you, " + who + "." + times + " I would not pretend otherwise.";
        }

        /// <summary>True when the reply is the biography read aloud rather than something the person would say.</summary>
        static bool BioRead(NpcProfile p, string say)
        {
            if (p == null || string.IsNullOrEmpty(p.Bio) || p.Bio.Length < 24 || string.IsNullOrEmpty(say))
                return false;
            string slice = p.Bio.Substring(0, System.Math.Min(40, p.Bio.Length));
            return say.IndexOf(slice, System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                   say.StartsWith(p.Name + " is ", System.StringComparison.OrdinalIgnoreCase);
        }

        static string LastOwn(NpcProfile p)
        {
            if (p == null || p.Chat == null)
                return "";
            for (int i = p.Chat.Count - 1; i >= 0; i--)
                if (p.Chat[i].StartsWith(p.Name + ": "))
                    return p.Chat[i].Substring(p.Name.Length + 2);
            return "";
        }

        static string SelfLine(NpcProfile p)
        {
            // Reason: always answer with real work/coin/home facts so "tell me about yourself" never brushes off.
            string work = WorkBit(p);
            string home = !string.IsNullOrEmpty(p.HomeName) ? " I live at " + p.HomeName + "." :
                (!string.IsNullOrEmpty(p.Home) ? " My home is " + p.Home + "." : "");
            string coin = p.Gold < 15 ? " Coin is tight just now." : (p.Gold > 200 ? " I've put a little aside." : "");
            string spouse = !string.IsNullOrEmpty(p.Spouse) ? " I am wed to " + p.Spouse + "." : "";
            if (!string.IsNullOrEmpty(p.Bio) && p.Bio.Length > 40 && !BrushOff.IsMatch(p.Bio))
            {
                string extra = work.Length > 0 ? " Right now" + work + "." : "";
                return p.Bio.TrimEnd('.', ' ') + "." + extra + home + spouse + coin;
            }
            string mood = string.IsNullOrEmpty(p.Mood) ? "as the day finds me" : p.Mood;
            string goal = string.IsNullOrEmpty(p.Goal) ? "keep my place in this town" : p.Goal;
            // Reason: about-you answers should own their sex from profile Gender, not leave it to the model.
            string sex = "";
            if (!string.IsNullOrEmpty(p.Gender))
                sex = p.Gender.StartsWith("F", System.StringComparison.OrdinalIgnoreCase) ? " a woman," : " a man,";
            return "I'm " + p.Name + "," + sex + " " + Role(p) + work + "." + home + spouse + " Folk call me " +
                   (string.IsNullOrEmpty(p.Personality) ? "plain" : p.Personality) +
                   ". Today I feel " + mood + ", and I mean to " + goal + "." + coin;
        }

        static string WorkBit(NpcProfile p)
        {
            if (p.HasShop && !string.IsNullOrEmpty(p.ShopName))
                return ", and I keep " + p.ShopName + " open from " + p.ShopOpenHour + " to " + p.ShopCloseHour;
            if (NpcBusiness.Employed(p))
            {
                NpcProfile boss = NpcProfileStore.FindByKey(p.EmployerKey);
                string shop = boss != null && !string.IsNullOrEmpty(boss.ShopName) ? boss.ShopName : "a local stall";
                return ", hired at " + shop + (p.WageDay > 0 ? " for " + p.WageDay + " gold a day" : "");
            }
            if (!string.IsNullOrEmpty(p.WorkName))
                return ", working at " + p.WorkName;
            if (!string.IsNullOrEmpty(p.WorkPlace))
                return ", working " + p.WorkPlace;
            return "";
        }
    }
}
