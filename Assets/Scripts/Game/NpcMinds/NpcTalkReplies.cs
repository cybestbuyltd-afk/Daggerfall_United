// NPC Minds - the replies offered on the new talk screen. With each answer the person's AI also writes three
// short lines the player might say next ("Can you tell me more about the burglary?"). They are only offers in
// the player's voice: nothing happens until one is picked, and then it is sent like any typed line.
using System.Collections.Generic;
using System.Text;
using FullSerializer;

namespace NpcMinds
{
    public static class NpcTalkReplies
    {
        public const int Max = 4;
        const int MaxChars = 70;

        static readonly List<string> offered = new List<string>();

        /// <summary>Rises whenever the offers change, so the screen knows to draw them again.</summary>
        public static int Version { get; private set; }

        public static List<string> Offered { get { return offered; } }

        // Reason: the classic window has nowhere to show them, so they are not asked for (and not paid for) there.
        static bool On { get { return !NpcMindsConfig.Settings.ClassicTalk; } }

        public static string Skeleton { get { return On ? ",\"replies\":[]" : ""; } }

        public static void Rules(StringBuilder sb)
        {
            if (On)
                sb.Append("replies: always four short lines the PLAYER could say to you next, written as the player speaking to you (never as you speaking). ")
                  .Append("Each one must follow from THIS exchange. 1 and 2: follow-ups on a particular thing you just said in \"say\" - name it (the person, place, thing, event or feeling you mentioned), ")
                  .Append("never a general question. If your \"say\" asks the player a question, 1 and 2 are instead two different answers the player might give to it. ")
                  .Append("3: a reaction or opinion about what you said (agreeing, doubting, sympathising or teasing). 4: a natural way to turn the talk to another matter or to take leave. ")
                  .Append("Not allowed: greetings, \"tell me about yourself\", \"any work\", \"any rumors\", \"what's the news\", anything the player already asked in this talk, ")
                  .Append("a question you would ask the player, or a fact you did not say. 4 to 11 words each. Leave replies out only when you end the conversation. ")
                  // Reason: the small model kept writing the person's own questions; one worked pattern (not to be copied) stopped most of it
                  .Append("Check each line: would the player say it to you, right after hearing your \"say\"? Pattern only, never copy its words - ")
                  .Append("say \"The well broke two days past. Did you come for water?\" gives replies [\"No, I'm only passing through.\",\"Yes - where can I get water now?\",")
                  .Append("\"Two days, and nobody has mended it?\",\"Never mind the well. Is there an inn here?\"].\n");
        }

        public static List<string> Read(Dictionary<string, fsData> d)
        {
            var list = new List<string>();
            fsData v;
            if (d == null || !d.TryGetValue("replies", out v) || v == null || !v.IsList)
                return list;
            foreach (fsData item in v.AsList)
            {
                if (item == null || !item.IsString)
                    continue;
                string s = NpcProfileStore.Clip((item.AsString ?? "").Trim().Trim('"'), MaxChars);
                if (s.Length >= 3 && !Stock(s) && !list.Contains(s) && list.Count < Max)
                    list.Add(s);
            }
            return list;
        }

        static readonly System.Text.RegularExpressions.Regex StockLine = new System.Text.RegularExpressions.Regex(
            @"^(hello|hi|greetings|good (day|morning|evening))\b|about yourself|any (work|rumou?rs|news)|what'?s the news|heard any|what brings you|can i help you|how (can|may) i help",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        // Reason: the model still sent the stock questions (already on the Topics list) and lines only the person
        // would say ("What brings you here?"); those are not offers about this conversation, so they are dropped.
        static bool Stock(string s)
        {
            return StockLine.IsMatch(s);
        }

        /// <summary>The answer just shown: its offers replace the old ones (none = the plain questions come back).</summary>
        public static void Offer(NpcReply r)
        {
            offered.Clear();
            if (r != null && r.FromAi && !r.EndConversation && r.Replies != null)
                offered.AddRange(r.Replies);
            lastSay = r != null ? (r.Say ?? "") : "";
            Version++;
        }

        static string lastSay = "";

        /// <summary>Test help ("-talkshot"): what was last said and what is offered after it.</summary>
        public static string TestState()
        {
            return "said '" + lastSay + "' - offers [" + string.Join(" | ", offered.ToArray()) + "]";
        }

        /// <summary>Test help ("-talkshot"): sends the first offer as the player's line. False when there is none.</summary>
        public static bool TestSend()
        {
            if (offered.Count == 0 || NpcBrain.Busy)
                return false;
            TalkWindowBridge.Say(offered[0]);
            return true;
        }

        public static void Clear()
        {
            offered.Clear();
            Version++;
        }
    }
}
