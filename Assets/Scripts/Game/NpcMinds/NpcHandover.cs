// NPC Minds - real handovers. "Here is the diamond", "take it", "I brought you the herbs": the game looks in the
// player's pack before the AI answers. An item the player names and really carries leaves the pack and goes to the
// NPC; otherwise nothing changes hands and the AI is told so, so an NPC never thanks, pays or remembers a gift that
// never came. A promise is only kept by a real handover, and a reward for one is really paid.
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcHandover
    {
        public static readonly Regex Thing = new Regex(
            @"\b(diamond|ruby|emerald|sapphire|amber|jade|pearl|gem|jewel\w*|ring|amulet|necklace|bracelet|torc|mark|cloak|robe|sword|dagger|axe|mace|bow|staff|shield|helm\w*|armou?r|cuirass|boots|gauntlets|potion|herb\w*|berr\w*|flower|root|book|letter|scroll|map|key|relic|artifact|artefact|treasure|trinket|ingredient|skull|bone|tooth|heart|claw|item|thing)s?\b",
            RegexOptions.IgnoreCase);
        // Reason: "you gave me the potion?", "did you make it for me" are about the NPC giving - the player hands nothing.
        public static readonly Regex NpcGives = new Regex(
            @"\b(you|she|he)\s+(gave|give|given|handed|hand|made|brewed|sold)\s+(me|it\s+to\s+me)\b|\b(did|have|has|will|would|can|could)\s+(you|she|he)\s+(give|gave|given|hand\w*|ma[dk]e|brew\w*|sell|sold)\b",
            RegexOptions.IgnoreCase);
        static readonly Regex Thanks = new Regex(@"\b(thank|grateful|generous|generosity|appreciate|kindness|splendid find|what a (fine|remarkable|splendid|wonderful))\w*", RegexOptions.IgnoreCase);
        static readonly Regex AsksIfTaken = new Regex(
            @"\b(did|do|have)\s+you\s+(take|took|get|got|have|like|keep|re[cs]i?e?i?v\w*)\b|\bre[cs]i?e?i?v\w*\b|\b(got|have|has)\s+it\b", RegexOptions.IgnoreCase);
        static readonly Regex Received = new Regex(
            @"\b(re[cs]i?e?i?ved|was\s+given|gave\s+me|given\s+me|gifted\s+me|gifted|brought\s+me|handed\s+me|in\s+my\s+possession|now\s+mine|it\s+is\s+mine|got\s+\w+\s+from\s+the\s+stranger)\b",
            RegexOptions.IgnoreCase);
        static readonly string[] Vague =
        {
            "here", "take", "this", "that", "these", "those", "them", "have", "brought", "found", "give", "gave", "hand", "handed",
            "giving", "your", "nice", "big", "small", "little", "good", "great", "some", "thing", "things", "item", "items",
            "treasure", "gift", "stuff", "with", "from", "for", "you", "the", "and", "what", "asked", "wanted", "promised",
            "present", "accept", "yours", "bring", "did", "got", "has", "received", "recived", "recieved", "now", "really", "very",
        };

        // Reason: the prompt is built before the reply; what really changed hands is kept until the reply is applied.
        static string turnKey, turnItem, sessionKey, sessionItem, claimKey, handoverKey, appliedKey;
        // Reason: a found item is only STAGED while the prompt is built; the arriving reply makes the handover real,
        // so a failed AI call never takes the player's item.
        static string stagedKey, stagedName;
        static DaggerfallWorkshop.Game.Items.DaggerfallUnityItem stagedItem;
        static int stagedWorth;

        /// <summary>The reply being applied answers a handover (real or not), settled by the game - no plan comes of it.</summary>
        public static bool HandoverTurn(NpcProfile p)
        {
            return p != null && appliedKey == p.Key;
        }
        static int turnWorth;
        // Reason: set with each player line - true when the line is a plain handover phrase, not just a giving word near a thing.
        static bool claimClear;
        // Reason: set by Judge - the AI itself read this turn's line as a handover.
        static string meantKey;

        /// <summary>Prompt line (and the real handover) for a line where the player hands something over. Empty if none.</summary>
        public static string Truth(NpcProfile p, string playerLine)
        {
            if (p == null || string.IsNullOrEmpty(playerLine))
                return "";
            handoverKey = null;
            // Reason: a staged item whose reply never came (talk closed) is not taken by a later, unrelated reply.
            Unstage();
            // Reason: a hand-in of requested items was already settled by the fetch step; a second verdict would contradict it.
            if (NpcPlanFetch.HandledNow(p))
                return "";
            if (sessionKey != p.Key)
            {
                sessionKey = p.Key;
                sessionItem = null;
            }
            // Reason: money is not an item in the pack; paying in gold is handled by the economy step, not here.
            bool hands = NpcHandoverWords.IsHandover(playerLine, out claimClear);
            bool asks = !hands && AsksIfTaken.IsMatch(playerLine);
            // #region agent log
            Dbg("H1", "truth entry", "{\"line\":" + Q(playerLine) + ",\"hands\":" + B(hands) + ",\"asks\":" + B(asks) + "}");
            // #endregion
            if (!hands && !asks)
                return "";
            if (hands)
                handoverKey = p.Key;
            // Reason: older talks may have left "he gave me a diamond" memories that never happened; only memories the
            // game wrote for a real handover ("really gave me") are kept, so the NPC cannot build on the old lie.
            int purged = p.Memories.RemoveAll(m => FakeReceipt(m) && m.IndexOf("really gave me", System.StringComparison.OrdinalIgnoreCase) < 0);
            bool everGot = p.Memories.Exists(m => m.IndexOf("really gave me", System.StringComparison.OrdinalIgnoreCase) >= 0);
            string named = null;
            var item = hands ? Find(playerLine, out named) : null;
            // #region agent log
            Dbg("H1", "handover check", "{\"line\":" + Q(playerLine) + ",\"hands\":" + B(hands) + ",\"asks\":" + B(asks) +
                ",\"named\":" + Q(named) + ",\"found\":" + Q(item != null ? item.LongName : null) + ",\"npc\":" + Q(p.Name) +
                ",\"purged\":" + purged + ",\"everGot\":" + B(everGot) + "}");
            // #endregion
            if (item != null)
                return Stage(p, item);
            if (hands)
                claimKey = p.Key;
            if (hands)
                return "\n(The truth the game knows: " + (string.IsNullOrEmpty(named) ? "the stranger named nothing they carry" : "the stranger carries no " + named) +
                       ". Judge their line yourself: if they only talk ABOUT giving or bringing (who was to bring it, what was promised, what comes later), " +
                       "this note does not matter - leave meaning.player_offers_item empty and answer what they said. " +
                       "If they do mean to hand you something now, write it in meaning.player_offers_item; NOTHING can change hands - you receive nothing. Then do not thank them, " +
                       "do not pay or promise a reward, do not say you took it, leave meaning.player_hands_item empty; say so plainly in your own words. " +
                       "Words alone keep no promise. " + NpcBrain.GameTag + ")";
            // Reason: "nothing in this talk" next to real earlier gifts made the NPC deny herbs the player really brought.
            List<string> got = ReallyGot(p);
            string done = p.Memories.FindLast(m => m.StartsWith(UsedPrefix));
            return "\n(The truth the game knows: " + (sessionItem != null ? "the stranger handed you " + sessionItem + " in this talk. " : "") +
                   (got.Count > 0 ? "the stranger REALLY gave you before: " + string.Join("; ", got.ToArray()) + ". That is true - never deny it or say you got nothing. " +
                                    (done != null ? "What came of it: " + done.Substring(UsedPrefix.Length) + " Say so, and talk of how things are now. " : "")
                   : sessionItem == null ? "the stranger has NEVER handed you anything - you hold nothing from them. Any belief otherwise is wrong. " : "") +
                   "Answer by this truth only. " + NpcBrain.GameTag + ")";
        }

        public const string UsedPrefix = "What came of the stranger's gift: ";

        static readonly string[] EmptyHands =
        {
            "Your hands are empty. Do you take me for a fool? Come back when you really have it.",
            "I see nothing in your hands. Words are not the thing itself.",
            "Hand it over, then... There is nothing there. Don't play games with me.",
        };

        /// <summary>The NPC thanks the player for something they really gave earlier (named, or "the herbs" after a herb deal).</summary>
        static bool NamesEarlierGift(NpcProfile p, string say)
        {
            List<string> got = ReallyGot(p);
            if (got.Count == 0)
                return false;
            string s = say.ToLowerInvariant();
            foreach (string g in got)
                foreach (string w in g.ToLowerInvariant().Split(' ', ',', '(', ')'))
                    if (w.Length > 3 && s.Contains(w))
                        return true;
            return Regex.IsMatch(s, @"\b(herbs?|plants?|flowers?|ingredients?)\b") && p.Memories.Exists(m => m.Contains("brought me everything I asked for"));
        }

        /// <summary>What the player really handed this NPC, from the notes the game itself wrote.</summary>
        public static List<string> ReallyGot(NpcProfile p)
        {
            var got = new List<string>();
            foreach (string m in p.Memories)
            {
                Match g = Regex.Match(m, @"really gave me (.+?)( for our deal)?\.?$", RegexOptions.IgnoreCase);
                if (g.Success && !got.Contains(g.Groups[1].Value))
                    got.Add(g.Groups[1].Value);
            }
            return got;
        }

        /// <summary>The thing the AI read the player as handing over this turn, or "".</summary>
        static string Meant()
        {
            NpcMeaning m = NpcMeaning.Now;
            return m.GetsItem.Length > 0 ? m.GetsItem : m.OffersItem;
        }

        public static void Unstage()
        {
            stagedKey = null;
            stagedItem = null;
            stagedName = null;
        }

        static string Stage(NpcProfile p, DaggerfallWorkshop.Game.Items.DaggerfallUnityItem item)
        {
            stagedKey = p.Key;
            stagedItem = item;
            stagedName = item.LongName;
            stagedWorth = Mathf.Max(1, item.value);
            handoverKey = p.Key;
            // #region agent log
            Dbg("H12", "handover staged", "{\"npc\":" + Q(p.Name) + ",\"item\":" + Q(stagedName) + ",\"worth\":" + stagedWorth + "}");
            // #endregion
            return "\n(The truth the game knows: the stranger really carries " + stagedName + " (worth about " + stagedWorth +
                   " gold), the thing they name. If they really hand it to you now, set meaning.player_hands_item to \"" + stagedName +
                   "\" - the game then moves it into your hands and it is yours. If you reward it, pay it now: action \"gift\" with gift_gold " +
                   "and meaning.npc_hands_gold. Never name gold you do not give. " + NpcBrain.GameTag + ")";
        }

        /// <summary>
        /// After a judged reply: the item the AI says the player hands over (meaning.gets_item) moves only if the player
        /// really carries it; a named handover of something they do not carry is a claim that changed nothing.
        /// </summary>
        static void Judge(NpcProfile p)
        {
            NpcMeaning m = NpcMeaning.Now;
            bool fetched = NpcPlanFetch.HandledNow(p);
            string named = null;
            string want = m.GetsItem.Length > 0 ? m.GetsItem : m.Refuses ? "" : m.OffersItem; // Reason: a thing offered and turned down stays with the player.
            var item = want.Length > 0 && !fetched ? Find(want, out named) : null;
            // Reason: gold given is the economy step's, not a handover of an item.
            // Reason: whether a handover is MEANT is the AI's reading of the line (player_offers_item, a handed item, or
            // "give"), not a guess from words - "you said you're gonna bring the herbs, not me" holds giving words and
            // a thing and hands over nothing. What really moves is still decided by the pack (Find) alone.
            // Reason: "give" on a turn in which the PERSON hands something over is their giving, not the player's.
            bool offered = m.GetsItem.Length > 0 || m.OffersItem.Length > 0 ||
                           (m.Player == NpcMeaning.Give && m.TakesGold == 0 && m.GivesItem.Length == 0 && m.GivesGold == 0);
            // Reason: the word flag from before the reply stands only for a plain phrase ("here, take my herbs") that the
            // AI did not read as plain talk - a judgment of chat or a question clears it.
            bool talkOnly = m.Player == NpcMeaning.Chat || m.Player == NpcMeaning.Info || m.Player == NpcMeaning.AskWay || m.Player == NpcMeaning.FindPerson;
            bool claimed = claimKey == p.Key && claimClear && !talkOnly;
            meantKey = offered ? p.Key : null;
            handoverKey = offered || claimed ? p.Key : null;
            // Reason: a carried thing the person turned down is no empty-handed claim.
            bool keeps = item == null && m.Refuses && m.OffersItem.Length > 0 && FindCarried(m.OffersItem) != null;
            claimKey = (offered || claimed) && item == null && !keeps && !fetched ? p.Key : null;
            // #region agent log
            Dbg("H47", "handover judged", "{\"npc\":" + Q(p.Name) + ",\"player\":" + Q(m.Player) + ",\"getsItem\":" + Q(m.GetsItem) +
                ",\"found\":" + Q(item != null ? item.LongName : null) + ",\"staged\":" + Q(stagedName) + ",\"fetched\":" + B(fetched) + "}");
            // #endregion
            Unstage();
            if (item != null)
                CompleteGive(p, item, item.LongName, Mathf.Max(1, item.value));
        }

        /// <summary>The handover becomes real: the item leaves the pack and goes to the NPC. Called when the reply arrives.</summary>
        static void CompleteGive(NpcProfile p, DaggerfallWorkshop.Game.Items.DaggerfallUnityItem item, string name, int worth)
        {
            var items = GameManager.Instance.PlayerEntity.Items;
            bool held = false;
            if (item != null)
                for (int i = 0; i < items.Count; i++)
                    if (items.GetItem(i) == item) { held = true; break; }
            if (!held)
            {
                // #region agent log
                Dbg("H12", "staged handover lost item", "{\"npc\":" + Q(p.Name) + ",\"item\":" + Q(name) + "}");
                // #endregion
                return;
            }
            if (item.stackCount > 1)
                item.stackCount--;
            else
                items.RemoveItem(item);
            NpcHeld.Take(p, item);
            NpcPlanBring.OnGiven(p, name);
            turnKey = p.Key;
            turnItem = sessionItem = name;
            turnWorth = worth;
            NpcProfileStore.AddMemory(p, "The stranger really gave me " + name + ".");
            NpcTreatment.Note(p, NpcTreatment.Gift, Mathf.Min(18, 4 + worth / 10), "gave you " + name);
            NpcLongMemory.KeptByDeed(p, name);
            NpcNotes.Add("Handed over", p.Name, "You gave " + name + " to " + p.Name + ".");
            // #region agent log
            Dbg("H12", "staged handover completed", "{\"npc\":" + Q(p.Name) + ",\"item\":" + Q(name) + "}");
            // #endregion
        }

        /// <summary>The item the player names that they really carry (not worn or a quest item), or null.</summary>
        static DaggerfallWorkshop.Game.Items.DaggerfallUnityItem Find(string line, out string named)
        {
            Match thing = Thing.Match(line);
            named = thing.Success ? thing.Value.ToLowerInvariant() : null;
            var items = GameManager.Instance.PlayerEntity.Items;
            var stems = new List<string>();
            foreach (string raw in Regex.Split(line.ToLowerInvariant(), @"[^a-z']+"))
            {
                string w = raw.Trim('\'');
                if (w.Length < 3 || System.Array.IndexOf(Vague, w) >= 0)
                    continue;
                if (named == null)
                    named = w;
                stems.Add(w.EndsWith("s") && w.Length > 4 ? w.Substring(0, w.Length - 1) : w);
            }
            // Reason: "iron mace" must pick the Iron Mace, not the first item with "iron" in it (an Iron Dagger);
            // the item sharing the most words wins, and a tie hands over nothing.
            DaggerfallWorkshop.Game.Items.DaggerfallUnityItem best = null;
            int bestScore = 0;
            bool tie = false;
            for (int i = 0; i < items.Count; i++)
            {
                var it = items.GetItem(i);
                if (it == null || it.IsEquipped || it.IsQuestItem)
                    continue;
                string n = it.LongName.ToLowerInvariant();
                int score = 0;
                foreach (string stem in stems)
                    if (Regex.IsMatch(n, @"\b" + Regex.Escape(stem)))
                        score++;
                if (score > bestScore) { best = it; bestScore = score; tie = false; }
                else if (score == bestScore && score > 0 && it.LongName != best.LongName) tie = true;
            }
            if (best != null && !tie)
            {
                named = best.LongName.ToLowerInvariant();
                return best;
            }
            if (tie)
                named = "one certain " + named + " (they carry several - they must say which)";
            return null;
        }

        /// <summary>The carried item a line names best (not worn, not a quest item), or null.</summary>
        public static DaggerfallWorkshop.Game.Items.DaggerfallUnityItem FindCarried(string line)
        {
            string named;
            return string.IsNullOrEmpty(line) ? null : Find(line, out named);
        }

        /// <summary>A note saying the NPC got a thing from the player ("Player gifted me a diamond"), not "I received word".</summary>
        static bool FakeReceipt(string m)
        {
            if (string.IsNullOrEmpty(m) || !Received.IsMatch(m))
                return false;
            string player = GameManager.Instance.PlayerEntity.Name ?? "";
            return Thing.IsMatch(m) || Regex.IsMatch(m, @"\b(stranger|player)\b", RegexOptions.IgnoreCase) ||
                   (player.Length > 2 && m.IndexOf(player.Split(' ')[0], System.StringComparison.OrdinalIgnoreCase) >= 0);
        }

        /// <summary>True if the player really handed this NPC something in the turn now being applied.</summary>
        public static bool GaveThisTurn(NpcProfile p)
        {
            return p != null && turnKey == p.Key;
        }

        /// <summary>After the reply: drops what the AI claims without a real handover, and pays a real reward. Returns a line.</summary>
        public static string Check(NpcProfile p, NpcReply r)
        {
            bool judged = NpcMeaning.Judged;
            // Reason: the AI judged what the player handed over; the item staged from the player's words is only the fallback.
            if (judged)
                Judge(p);
            // Reason: only a reply that really arrived completes the staged handover; a failed call takes nothing.
            if (stagedKey == p.Key)
            {
                if (r.FromAi)
                    CompleteGive(p, stagedItem, stagedName, stagedWorth);
                else
                {
                    // #region agent log
                    Dbg("H12", "staged handover dropped (no AI reply)", "{\"npc\":" + Q(p.Name) + ",\"item\":" + Q(stagedName) + "}");
                    // #endregion
                }
                stagedKey = null;
                stagedItem = null;
            }
            bool gave = GaveThisTurn(p);
            // Reason: the flag belongs to this one reply only; greetings and later turns never inherit it.
            appliedKey = handoverKey == p.Key ? p.Key : null;
            handoverKey = null;
            string note = gave ? "(You hand " + turnItem + " to " + p.Name + ".)" :
                          judged && claimKey == p.Key && Meant().Length > 0 ? "(Nothing changed hands - you carry no " + Meant() + " to give.)" : "";
            // #region agent log
            Dbg("H2", "reply fields", "{\"npc\":" + Q(p.Name) + ",\"gave\":" + B(gave) + ",\"memory\":" + Q(r.Memory) + ",\"promiseDone\":" + Q(r.PromiseDone) +
                ",\"kept\":" + B(r.PromiseKept) + ",\"action\":" + Q(r.Action) + ",\"giftGold\":" + r.GiftGold + ",\"goalHelp\":" + r.GoalHelp +
                ",\"disp\":" + p.Disposition + ",\"handoverTurn\":" + B(appliedKey == p.Key) + ",\"planFromAi\":" + B(r.Plan != null) + ",\"say\":" + Q(r.Say) + "}");
            // #endregion
            if (!gave && NpcPlanFetch.HandledNow(p))
            {
                claimKey = null;
                return "";
            }
            if (!gave)
            {
                if (!string.IsNullOrEmpty(r.Memory) && FakeReceipt(r.Memory))
                    r.Memory = "";
                // Reason: whatever the player typed, an NPC who says they got something that never changed hands is
                // corrected in the chat and remembers the truth, so later turns don't build on it.
                if (sessionItem == null && !string.IsNullOrEmpty(r.Say) && (claimKey == p.Key || (Received.IsMatch(r.Say) && Thing.IsMatch(r.Say))) && !NamesEarlierGift(p, r.Say))
                {
                    // #region agent log
                    Dbg("H3", "false receipt corrected", "{\"npc\":" + Q(p.Name) + ",\"claim\":" + B(claimKey == p.Key) + ",\"say\":" + Q(r.Say) + "}");
                    // #endregion
                    // Reason: an NPC who already says they got nothing needs no correction (and no second memory).
                    bool denies = Regex.IsMatch(r.Say, @"\b(not|never|didn'?t|did\s+not|no)\s+(\w+\s+){0,3}(receiv\w*|gift|sword|anything|nothing|hands?)\b|\bnothing\s+in\s+my\s+hands?\b|\bjust\s+words\b", RegexOptions.IgnoreCase);
                    // Reason: a known empty-handed claim is corrected whatever words the NPC accepts it with
                    // ("good, I'll prepare it straight away" has no thanks or receipt words).
                    // Reason: only a plain "here, take my ..." with nothing in the pack is answered by the game itself. A line that
                    // merely holds a giving word and a thing ("you said you would bring the herbs") is corrected only when
                    // the person really speaks as if they had received something.
                    // Reason: with an AI judgment the game answers itself only when the AI too read the line as a handover;
                    // without one (AI off, field missing) the plain phrase is the fallback.
                    bool plainClaim = claimKey == p.Key && (judged ? meantKey == p.Key : claimClear);
                    if (!denies && (plainClaim || Received.IsMatch(r.Say) || Thanks.IsMatch(r.Say)))
                    {
                        note = "(Nothing changed hands - you gave " + p.Name + " nothing. To hand over an item, say: \"here, take my <item name>\", or pick \"Give or sell an item...\".)";
                        NpcProfileStore.AddMemory(p, "The stranger claimed to give me something, but I got nothing at all.");
                        // Reason: her accepting words went into the talk history, so the next reply half-believed the lie
                        // ("I never received anything... I thank you for the herbs you brought"). She says what she sees instead.
                        if (plainClaim)
                        {
                            r.Say = EmptyHands[Mathf.Abs(p.Key.GetHashCode()) % EmptyHands.Length];
                            p.Disposition = Mathf.Max(-100, p.Disposition - 2);
                            // #region agent log
                            Dbg("H3", "empty-handed claim answered", "{\"npc\":" + Q(p.Name) + ",\"disp\":" + p.Disposition + "}");
                            // #endregion
                        }
                    }
                }
                // Reason: a handover that never happened keeps no promise, is no help toward the NPC's dream, and
                // earns no reward; a broken or refused promise may still be reported.
                if (claimKey == p.Key)
                {
                    if (r.PromiseKept)
                        r.PromiseDone = "";
                    r.GoalHelp = 0;
                    if (r.Action == "gift")
                        r.Action = "none";
                }
                claimKey = null;
                return note;
            }
            claimKey = null;
            if (judged)
            {
                note += Reward(p, r);
                turnKey = null;
                return note;
            }
            if (r.Action == "gift" && r.GiftGold > 0)
            {
                int cap = Mathf.Min(Mathf.Max(0, NpcMindsConfig.Settings.MaxGiftGold), Mathf.Max(turnWorth, 10), Mathf.Max(0, p.Gold));
                int amount = Mathf.Clamp(r.GiftGold, 0, cap);
                // #region agent log
                Dbg("H4", "handover reward", "{\"asked\":" + r.GiftGold + ",\"cap\":" + cap + ",\"paid\":" + amount + ",\"npcGold\":" + p.Gold + "}");
                // #endregion
                if (amount > 0)
                {
                    GameManager.Instance.PlayerEntity.GoldPieces += amount;
                    p.Gold -= amount;
                    p.GoldGiven += amount;
                    note += " (" + p.Name + " pays you " + amount + " gold.)";
                }
                r.Action = "none";
            }
            turnKey = null;
            return note;
        }

        /// <summary>A judged reward for a real handover: only the gold the AI says the NPC hands over now (meaning.gives_gold), capped.</summary>
        static string Reward(NpcProfile p, NpcReply r)
        {
            NpcMeaning m = NpcMeaning.Now;
            int cap = Mathf.Min(Mathf.Max(0, NpcMindsConfig.Settings.MaxGiftGold), Mathf.Max(turnWorth, 10), Mathf.Max(0, p.Gold));
            int amount = Mathf.Clamp(m.GivesGold, 0, cap);
            // #region agent log
            Dbg("H47", "handover reward judged", "{\"givesGold\":" + m.GivesGold + ",\"action\":" + Q(r.Action) + ",\"cap\":" + cap + ",\"paid\":" + amount + "}");
            // #endregion
            // Reason: the reward is settled here; the gift action and the debt step must not pay it a second time.
            m.GivesGold = 0;
            if (r.Action == "gift")
                r.Action = "none";
            if (amount <= 0)
                return "";
            GameManager.Instance.PlayerEntity.GoldPieces += amount;
            p.Gold -= amount;
            p.GoldGiven += amount;
            return " (" + p.Name + " pays you " + amount + " gold.)";
        }

        public static void Reset()
        {
            turnKey = turnItem = sessionKey = sessionItem = claimKey = handoverKey = appliedKey = stagedKey = stagedName = meantKey = null;
            stagedItem = null;
        }

        // Reason: Q/B stay for format needs; Dbg call sites remain but write nothing in play (walk hitch).
        public static void Dbg(string hyp, string msg, string data)
        {
        }

        public static string Q(string s)
        {
            if (s == null)
                return "null";
            return "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ").Replace("\r", " ") + "\"";
        }

        public static string B(bool b) { return b ? "true" : "false"; }
    }
}
