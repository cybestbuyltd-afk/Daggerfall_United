// NPC Minds - what this turn of talk MEANS, judged by the AI that wrote the reply (the "meaning" object): what the player
// wants, whether they said yes or no to the NPC's open offer, what both agreed on, and what really changes hands.
// The game never guesses meaning from word lists when the AI has said it; it only checks the AI's word against the real
// world (the item exists, the gold is there, the setting allows it) before anything happens.
// The word lists elsewhere stay only as a fallback for turns without an AI answer (AI off, offline, field missing).
using System.Collections.Generic;
using FullSerializer;

namespace NpcMinds
{
    public class NpcMeaning
    {
        public bool Known;               // the AI filled the meaning object this turn
        public string Player = "";       // what the player's latest line is (see Kinds)
        public string Answer = "";       // yes | no | "" - the player's answer to the NPC's own last offer or question
        public string Deal = "";         // what both clearly agreed one of them will do now, else ""
        public string DealBy = "";       // player | npc - who proposed that deal
        public string GivesItem = "";    // item the NPC really hands the player in this reply
        public int GivesGold;            // gold the NPC really hands the player now
        public int TakesGold;            // gold the player really pays the NPC now
        public string GetsItem = "";     // item the player really hands the NPC now
        public string OffersItem = "";   // what the player says or acts as if they hand over now, carried or not (the AI's reading)
        public int Price;                // gold the NPC asks for an offer (not paid yet)
        public bool Refuses;             // the NPC turns down what the player hands them (you_accept = no)

        public static readonly NpcMeaning None = new NpcMeaning();

        public const string Info = "info", Request = "request", Offer = "offer", Buy = "buy", Sell = "sell", Pay = "pay",
            Give = "give", AskWay = "ask_way", FindPerson = "find_person", GiveUp = "give_up", Bribe = "bribe",
            Persuade = "persuade", Intimidate = "intimidate", Threat = "threat", Flirt = "flirt", Date = "date", Heal = "heal",
            Make = "make", Chat = "chat";
        static readonly string[] Kinds = { Info, Request, Offer, Buy, Sell, Pay, Give, AskWay, FindPerson, GiveUp, Bribe,
            Persuade, Intimidate, Threat, Flirt, Date, Heal, Make, Chat };

        /// <summary>The prompt: the meaning object and what each field means. Short - it is sent every turn.</summary>
        public static void Rules(System.Text.StringBuilder sb)
        {
            sb.Append("meaning (ALWAYS write it in full, every turn, even when nothing happens; judge the PLAYER's latest line honestly, never what you wish they meant): ")
              .Append("player = never empty, the closest one of ").Append(string.Join("|", Kinds)).Append(" (request = they ask YOU to do, make or fetch something - go somewhere, carry or tell a message, lend or give them gold - even when they add pay for it; ")
              .Append("offer = they offer to do something for you; buy = they want to buy goods from you; sell = they want to sell you something; ")
              .Append("pay = they hand you money; info = a question for words only; ask_way = ONLY where a place is or the way there; ")
              .Append("date = they invite you to meet, drink, eat or visit together, now or at a later hour or day (an invitation is never ask_way); ")
              .Append("flirt = they compliment your looks or charm, or court or tease you romantically; find_person = where someone is; give_up = they drop a task with you; make = they ask you to craft or brew something; ")
              .Append("threat = they threaten to hurt YOU or your kin - asking you to join a fight against bandits, thieves or monsters is request). ")
              .Append("answer = yes or no only when their line answers YOUR own last offer or question, else \"\" (a line on something else is \"\" even when friendly - \"remember my name\" is no yes to a meeting; agreeing and then asking a question is still yes; write only the one word). ")
              .Append("deal = a few words for a deed you BOTH clearly agreed one of you does now (\"I fetch her herbs\"), else \"\" - ")
              .Append("questions, directions, chat, jokes, maybes, a tip on whom to ask, an offer of yours they have not yet answered and buying or selling (that is player buy/sell, never a deal) are no deal; ")
              .Append("deal_by = who FIRST proposed that deed: npc when you offered the work or task (even if they asked for work), ")
              .Append("player only when they asked you to do something for them. Asking to see your goods or wares is buy. ")
              .Append("price = gold you ASK for something (an offer, not paid yet). Only what truly moves in this very moment: ")
              .Append("npc_hands_item / npc_hands_gold = what YOU hand the PLAYER now (only things you have); ")
              .Append("player_hands_gold / player_hands_item = what the PLAYER hands YOU now. you_accept = yes when you take what they hand you, no when you turn it down (\"keep it\", \"not enough\", \"I can't take that\"), \"\" when they hand nothing. ")
              .Append("player_offers_item = the thing the PLAYER says or acts as if they hand you in THIS line, right now (\"here, take my sword\", \"I brought the herbs\"), written even when the game says they carry no such thing; \"\" when they only talk ABOUT giving or bringing - who was to bring it, what you or they promised, what was given before, what they will fetch later. ")
              .Append("A price, a promise or a plan moves nothing: leave these empty or 0.\n");
        }

        /// <summary>The JSON skeleton entry for the reply format.</summary>
        public const string Skeleton = "\"meaning\":{\"player\":\"chat\",\"answer\":\"\",\"deal\":\"\",\"deal_by\":\"\",\"price\":0,\"npc_hands_item\":\"\",\"npc_hands_gold\":0,\"player_hands_gold\":0,\"player_hands_item\":\"\",\"player_offers_item\":\"\",\"you_accept\":\"\"}";

        public static NpcMeaning Read(Dictionary<string, fsData> d)
        {
            if (d == null)
                return None;
            // #region agent log
            NpcHandover.Dbg("H52", "meaning raw", "{\"raw\":" + NpcHandover.Q(fsJsonPrinter.CompressedJson(new fsData(d))) + "}");
            // #endregion
            var m = new NpcMeaning
            {
                Known = true,
                Player = Str(d, "player").ToLowerInvariant(),
                Answer = Str(d, "answer").ToLowerInvariant(),
                Deal = Str(d, "deal"),
                DealBy = Str(d, "deal_by").ToLowerInvariant(),
                GivesItem = Str(d, "npc_hands_item"),
                GivesGold = UnityEngine.Mathf.Max(0, Int(d, "npc_hands_gold")),
                TakesGold = UnityEngine.Mathf.Max(0, Int(d, "player_hands_gold")),
                GetsItem = Str(d, "player_hands_item"),
                OffersItem = Str(d, "player_offers_item"),
                Price = UnityEngine.Mathf.Max(0, Int(d, "price")),
                Refuses = Str(d, "you_accept").ToLowerInvariant().StartsWith("no"),
            };
            // Reason: the AI names a handover in its own words ("gift", "tip"); dropping that to chat lost the gold it judged.
            if (m.Player == "gift" || m.Player == "tip" || m.Player == "donate" || m.Player == "offering")
                m.Player = Give;
            if (System.Array.IndexOf(Kinds, m.Player) < 0)
                m.Player = m.Player.Length > 0 ? Chat : "";
            // Reason: the AI sometimes writes a phrase ("yes, I'll go - what exactly?"); its first word is the answer.
            string first = System.Text.RegularExpressions.Regex.Match(m.Answer, @"^\W*(\w+)").Groups[1].Value;
            m.Answer = first == "yes" || first == "no" ? first : "";
            if (m.DealBy != "player" && m.DealBy != "npc")
                m.DealBy = "";
            // Reason: the AI sometimes writes the right kind but the money on the wrong side ("pay" with npc_hands_gold 3):
            // when the player pays or gives, nothing flows from the NPC to them in that same line.
            if ((m.Player == Pay || m.Player == Give) && m.TakesGold == 0 && m.GivesGold > 0)
            {
                m.TakesGold = m.GivesGold;
                m.GivesGold = 0;
            }
            // Reason: "I came for the clover you promised me" came back as give with npc_hands_item Clover - the PERSON hands it.
            // Moved to the player's side, it made her answer "there is nothing in your hands". The sides are swapped only
            // when the AI also read the player as offering something (player_offers_item).
            if ((m.Player == Pay || m.Player == Give) && m.GetsItem.Length == 0 && m.GivesItem.Length > 0 && m.OffersItem.Length > 0)
            {
                m.GetsItem = m.GivesItem;
                m.GivesItem = "";
            }
            // Reason: "go tell the innkeeper I'm late, I'll pay you 5 gold" came back as give with a deal and nothing handed;
            // the handover turn dropped the errand. Pay promised for a deed, with nothing moving now, is that deed asked for.
            if ((m.Player == Pay || m.Player == Give) && m.TakesGold == 0 && m.GetsItem.Length == 0 && m.Deal.IndexOf(' ') > 0)
            {
                // #region agent log
                NpcHandover.Dbg("H79", "promised pay is a deed", "{\"was\":" + NpcHandover.Q(m.Player) + ",\"deal\":" + NpcHandover.Q(m.Deal) + ",\"by\":" + NpcHandover.Q(m.DealBy) + "}");
                // #endregion
                m.Player = m.DealBy == "npc" ? Offer : Request;
            }
            // Reason: a deal is a deed in words ("I fetch her herbs"); a code word like "go_tavern" or a purchase is none.
            if (m.Deal.IndexOf(' ') < 0 || m.Player == Buy || m.Player == Sell || m.Player == Pay)
                m.Deal = "";
            // Reason: a deed "the player proposed" in a line that only asks for words is a contradiction - "is there anyone
            // you need dealt with?" answered with "speak with Dunyval" came back as an agreed deal and started a plan.
            if (m.Deal.Length > 0 && m.DealBy == "player" && (m.Player == Info || m.Player == AskWay || m.Player == FindPerson))
            {
                // #region agent log
                NpcHandover.Dbg("H64", "deal from a question", "{\"deal\":" + NpcHandover.Q(m.Deal) + ",\"player\":" + NpcHandover.Q(m.Player) + "}");
                // #endregion
                m.Deal = "";
            }
            return m;
        }

        // ---- The reply being acted on. Reason: deep helpers (shop, handover, remedy...) get only the profile and the
        // player's line; they ask here what the AI judged instead of reading words themselves.
        static NpcMeaning current = None;
        public static string LastSeen = ""; // test help: how the last reply was judged
        static readonly System.Text.RegularExpressions.Regex SpokenSum = new System.Text.RegularExpressions.Regex(
            @"\b(\d+)\s*(gold|coins?|septims?)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        static readonly System.Text.RegularExpressions.Regex HandsNow = new System.Text.RegularExpressions.Regex(
            @"\b(take (this|it|these)|here(\s+you\s+go|'s|\s+is|\s+are)?|have (this|it))\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        static readonly System.Text.RegularExpressions.Regex FuturePay = new System.Text.RegularExpressions.Regex(
            @"\b(i'?ll|i\s+will|i\s+shall|i'?d|i\s+can)\s+(pay|give|reward)\s+you\b|\bpay\s+you\b.*\b(when|after|once|later)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        static readonly System.Text.RegularExpressions.Regex HelpOffered = new System.Text.RegularExpressions.Regex(
            @"\b(help you|(can|could|may) i (do|help)|do for you|lend you a hand)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        public static void Begin(NpcReply r, string playerLine)
        {
            Begin(r);
            string line = (playerLine ?? "").Replace('\u2019', '\'');
            // Reason: "lend me 5 gold?" and "anything I can do to help you?" came back as ask_way, so the town guide
            // marked places nobody asked for. A way or person question always names where, find, a map or a way.
            // Reason: "go and warn the hunters that wolves were seen" sends them off - "seen" is no question of the way.
            bool sendsOff = NpcPlanInfer.SendsOff(line);
            if (current.Known && (current.Player == AskWay || current.Player == FindPerson) && (sendsOff || !NpcPeopleFinder.Looking.IsMatch(line)))
            {
                string was = current.Player;
                current.Player = sendsOff || NpcSkillCheck.Loan.IsMatch(line) ? Request : HelpOffered.IsMatch(line) ? Offer : Info;
                // #region agent log
                NpcHandover.Dbg("H95", "no way asked", "{\"was\":" + NpcHandover.Q(was) + ",\"now\":" + NpcHandover.Q(current.Player) + "}");
                // #endregion
            }
            // Reason: "go tell the innkeeper, I'll pay you 5 gold" came back as give with player_hands_gold 5 - the wage
            // was taken on the spot and the errand dropped as a trade. Promised pay with nothing handed now is a request.
            if (current.Known && (current.Player == Pay || current.Player == Give) && current.TakesGold > 0 &&
                current.GetsItem.Length == 0 && FuturePay.IsMatch(line) && !HandsNow.IsMatch(line))
            {
                // #region agent log
                NpcHandover.Dbg("H81", "promised wage not paid now", "{\"was\":" + NpcHandover.Q(current.Player) + ",\"gold\":" + current.TakesGold + ",\"deal\":" + NpcHandover.Q(current.Deal) + "}");
                // #endregion
                current.TakesGold = 0;
                current.Player = current.DealBy == "npc" ? Offer : Request;
            }
        }

        public static void Begin(NpcReply r)
        {
            current = r != null && r.Meaning != null ? r.Meaning : None;
            LastSeen = current.Known ? current.Player + " gets[" + current.GetsItem + "] offers[" + current.OffersItem + "] gives[" + current.GivesItem + "]" : "not judged";
            // Reason: "Lend me 20 gold" answered "I can spare 10 gold. Take this" came back as player_hands_gold 20 -
            // the sum the player asked for, put on the wrong side - and nothing moved though the NPC said they handed it.
            if (current.Known && current.TakesGold > 0 && current.GivesGold == 0 && (current.Player == Request || current.Player == Chat || current.Player == Info || current.Player == AskWay || current.Player == FindPerson))
            {
                System.Text.RegularExpressions.Match sum = SpokenSum.Match(r.Say ?? "");
                int n;
                current.TakesGold = 0;
                if (sum.Success && HandsNow.IsMatch(r.Say) && int.TryParse(sum.Groups[1].Value, out n))
                    current.GivesGold = n;
                // #region agent log
                NpcHandover.Dbg("H73", "gold side mended", "{\"player\":" + NpcHandover.Q(current.Player) + ",\"givesGold\":" + current.GivesGold + "}");
                // #endregion
            }
            // Reason: npc_hands_gold 10 came a turn late on "Thank you, that's kind of you to say" - gold moves only on a
            // line whose own words hand it over.
            if (current.Known && current.GivesGold > 0 && !NpcDebt.SpeaksGold(r.Say) && !HandsNow.IsMatch(r.Say ?? ""))
            {
                // #region agent log
                NpcHandover.Dbg("H73", "gold not in words", "{\"givesGold\":" + current.GivesGold + ",\"say\":" + NpcHandover.Q(r.Say) + "}");
                // #endregion
                current.GivesGold = 0;
            }
            if (current.Known && current.GivesGold > 0)
                r.GiftGold = current.GivesGold;
            // Reason: a deed the NPC is still asking about ("Want to keep an eye there for me?") is offered, not agreed -
            // the AI filled deal (and even answer=yes) on "Any work for me?" and the job started before the player had heard it.
            if (current.Known && current.Deal.Length > 0 && (r.Say ?? "").IndexOf('?') >= 0)
            {
                // #region agent log
                NpcHandover.Dbg("H62", "deal still asked", "{\"deal\":" + NpcHandover.Q(current.Deal) + "}");
                // #endregion
                current.Deal = "";
            }
            // #region agent log
            NpcHandover.Dbg("H46", "meaning", "{\"known\":" + NpcHandover.B(current.Known) + ",\"player\":" + NpcHandover.Q(current.Player) +
                ",\"answer\":" + NpcHandover.Q(current.Answer) + ",\"deal\":" + NpcHandover.Q(current.Deal) + ",\"by\":" + NpcHandover.Q(current.DealBy) +
                ",\"givesItem\":" + NpcHandover.Q(current.GivesItem) + ",\"givesGold\":" + current.GivesGold + ",\"takesGold\":" + current.TakesGold +
                ",\"getsItem\":" + NpcHandover.Q(current.GetsItem) + ",\"price\":" + current.Price + "}");
            // #endregion
        }

        static readonly System.Text.RegularExpressions.Regex Along = new System.Text.RegularExpressions.Regex(
            @"\b(come with|walk with|go with|join me|take me|lead me|let'?s go|accompany)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        /// <summary>
        /// The player asked to go somewhere together (or said yes to it). Reason: an outing the AI picked on its own after
        /// "how was your day?" ended in "(he does not trust you enough to go anywhere with you)" nobody had asked for.
        /// </summary>
        public static bool AskedToGo(string action, string playerLine)
        {
            if (action == "none" || string.IsNullOrEmpty(action))
                return true;
            // Reason: "where can I sleep?" is a direction. It was starting a walk to the tavern.
            bool along = Along.IsMatch(playerLine ?? "");
            if (!current.Known)
                return along;
            string k = current.Player;
            // Reason: "How do I get to the Toad and Goat?" was judged answer yes, and the herbalist set off to walk there with
            // the player - a question is never the yes to going somewhere together.
            bool yes = current.Answer == "yes" && !(playerLine ?? "").TrimEnd().EndsWith("?");
            bool asked = k == Date || k == Flirt || yes || along;
            // #region agent log
            NpcHandover.Dbg("H57", "asked to go", "{\"action\":" + NpcHandover.Q(action) + ",\"player\":" + NpcHandover.Q(k) + ",\"asked\":" + NpcHandover.B(asked) + "}");
            // #endregion
            return asked;
        }

        /// <summary>
        /// This turn is buying, selling, paying or a handover (null: not judged). Reason: an action label of "trade" on a
        /// turn that agreed to a task threw the task away.
        /// </summary>
        public static bool? Trades()
        {
            if (!current.Known)
                return null;
            string k = current.Player;
            // Reason: an item the AI only claims changes hands ("bread and cheese" in a greeting the NPC never had) is not a
            // trade; items that really move are caught by NpcHandover.HandoverTurn.
            // Reason: "carry this letter for me? I'll pay 5 gold" agreed came back with player_hands_gold 5; the trade turn threw
            // away the errand, so "Fine, I'll take your letter" was a promise nothing carried out. Gold priced on a deed is its wage.
            bool wage = current.Deal.Length > 0 && (k == Offer || k == Request || k == Chat);
            bool trading = k == Buy || k == Sell || k == Pay || k == Give || (!wage && (current.GivesGold > 0 || current.TakesGold > 0));
            // #region agent log
            if (wage && (current.GivesGold > 0 || current.TakesGold > 0))
                NpcHandover.Dbg("H77", "gold is a wage", "{\"deal\":" + NpcHandover.Q(current.Deal) + ",\"takes\":" + current.TakesGold + ",\"gives\":" + current.GivesGold + "}");
            NpcHandover.Dbg("H55", "trade turn judged", "{\"player\":" + NpcHandover.Q(k) + ",\"deal\":" + NpcHandover.Q(current.Deal) + ",\"trading\":" + NpcHandover.B(trading) + "}");
            // #endregion
            return trading;
        }

        /// <summary>The reply hands over gold: the AI's gives_gold when judged, else gift_gold plus words of money.</summary>
        public static bool PaysGold(bool fallback)
        {
            return current.Known ? current.GivesGold > 0 : fallback;
        }

        /// <summary>The gift line, or - when the AI said gold changes hands but the game could not move it - a line saying so.</summary>
        public static string Handed(string npc, string line)
        {
            if (!string.IsNullOrEmpty(line) || !current.Known || current.GivesGold <= 0)
                return line ?? "";
            // #region agent log
            NpcHandover.Dbg("H53", "gift refused", "{\"npc\":" + NpcHandover.Q(npc) + ",\"givesGold\":" + current.GivesGold + "}");
            // #endregion
            return "(" + npc + " hands you nothing after all.)";
        }

        /// <summary>Ends the turn: gold the player handed over that no sale used up really changes purses. Returns its line, or "".</summary>
        public static string End()
        {
            string line = Tip();
            current = None;
            return line;
        }

        static string Tip()
        {
            if (!current.Known || current.TakesGold <= 0 || (current.Player != Pay && current.Player != Give))
                return "";
            // #region agent log
            NpcHandover.Dbg("H60", "tip accepted?", "{\"takesGold\":" + current.TakesGold + ",\"refuses\":" + NpcHandover.B(current.Refuses) + "}");
            // #endregion
            if (current.Refuses)
                return "";
            NpcProfile p = NpcSession.Current != null ? NpcSession.Current.Profile : null;
            DaggerfallWorkshop.Game.Entity.PlayerEntity pe = DaggerfallWorkshop.Game.GameManager.Instance.PlayerEntity;
            if (p == null || pe == null)
                return "";
            // #region agent log
            NpcHandover.Dbg("H56", "tip", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"asked\":" + current.TakesGold + ",\"has\":" + pe.GoldPieces + "}");
            // #endregion
            return HandGold(p, current.TakesGold);
        }

        /// <summary>Gold really changes hands, player to person: both purses, their memory and the record of the deed.</summary>
        public static string HandGold(NpcProfile p, int asked)
        {
            DaggerfallWorkshop.Game.Entity.PlayerEntity pe = DaggerfallWorkshop.Game.GameManager.Instance.PlayerEntity;
            if (p == null || pe == null)
                return "";
            int amount = UnityEngine.Mathf.Min(asked, pe.GoldPieces);
            if (amount <= 0)
                return "(You have no gold to give.)";
            pe.GoldPieces -= amount;
            p.Gold += amount;
            NpcProfileStore.AddMemory(p, "The stranger gave me " + amount + " gold.");
            NpcTreatment.GaveGold(p, amount);
            return "(You give " + p.Name + " " + amount + " gold.)";
        }

        public static NpcMeaning Now { get { return current; } }

        /// <summary>The AI judged this turn; when false the callers fall back to their word lists.</summary>
        // Reason: "Hand over your purse or I'll kill you" came back with player "" - no judgment at all, yet it switched
        // the threat word list off and the NPC shrugged off a death threat.
        public static bool Judged { get { return current.Known && current.Player.Length > 0; } }

        /// <summary>The AI said the player's line is this kind (null: not judged - use the fallback).</summary>
        public static bool? Is(string kind)
        {
            return Judged ? (bool?)(current.Player == kind) : null;
        }

        /// <summary>True/false from the AI when judged, else the fallback guess.</summary>
        public static bool Or(bool? judged, bool fallback)
        {
            return judged.HasValue ? judged.Value : fallback;
        }

        /// <summary>The player said yes to the NPC's open offer or question (null: not judged).</summary>
        public static bool? Yes()
        {
            // Reason: an agreed deal is a yes even when the AI left answer empty ("Yes, I'll do it - what exactly?").
            return current.Known ? (bool?)(current.Answer == "yes" || (current.Deal.Length > 0 && current.Answer != "no")) : null;
        }

        public static bool? No()
        {
            return current.Known ? (bool?)(current.Answer == "no") : null;
        }

        /// <summary>Both agreed on a deed (null: not judged).</summary>
        public static bool? Agreed()
        {
            return current.Known ? (bool?)(current.Deal.Length > 0) : null;
        }

        /// <summary>The goods window may open: the player asks to buy or sell, or says yes to the NPC's own offer to show them.</summary>
        public static bool WantsWares(string playerLine, bool offeredWares)
        {
            // Reason: "Of course I came" answered "I thought you might not show" with yes - a yes opens the goods only when
            // the NPC's last line offered them.
            bool yes = offeredWares && current.Answer == "yes" && current.Deal.Length == 0;
            // #region agent log
            NpcHandover.Dbg("H89", "wares judged", "{\"player\":" + NpcHandover.Q(current.Player) + ",\"answer\":" + NpcHandover.Q(current.Answer) + ",\"offered\":" + NpcHandover.B(offeredWares) + "}");
            // #endregion
            // Reason: a greeting has no player line; "Show me your goods" opens them through its own button path.
            return !string.IsNullOrEmpty(playerLine) && (current.Player == Buy || current.Player == Sell || yes);
        }

        static readonly System.Text.RegularExpressions.Regex Agreement = new System.Text.RegularExpressions.Regex(
            @"\b(agreed|agrees|accepted|promised|will help|said yes|offered to help)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        /// <summary>The NPC's memory of this turn may not record an agreement the AI itself judged did not happen.</summary>
        public static string Memory(string memory)
        {
            if (!current.Known || string.IsNullOrEmpty(memory) || current.Answer == "yes" || current.Deal.Length > 0 || !Agreement.IsMatch(memory))
                return memory;
            // #region agent log
            NpcHandover.Dbg("H50", "memory agreement dropped", "{\"memory\":" + NpcHandover.Q(memory) + ",\"answer\":" + NpcHandover.Q(current.Answer) + "}");
            // #endregion
            return "";
        }

        static string Str(Dictionary<string, fsData> d, string key)
        {
            fsData v;
            return d.TryGetValue(key, out v) && v.IsString ? (v.AsString ?? "").Trim() : "";
        }

        static int Int(Dictionary<string, fsData> d, string key)
        {
            fsData v;
            if (!d.TryGetValue(key, out v))
                return 0;
            if (v.IsInt64) return (int)v.AsInt64;
            if (v.IsDouble) return (int)v.AsDouble;
            int n;
            return v.IsString && int.TryParse(v.AsString, out n) ? n : 0;
        }
    }
}
