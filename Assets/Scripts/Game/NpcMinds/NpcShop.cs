// NPC Minds - a shopkeeper's wares are the shop's real shelves: the game's own stock, restocked the vanilla way and
// priced with the vanilla trade formula. Buying through the NPC takes the item off the shelf; selling to them opens
// the game's own sell window. The AI is only told what is really there.
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace NpcMinds
{
    public static partial class NpcShop
    {
        // Reason: the AI may only ever speak of what is really there - it is told every item and its real price.
        // Reason: the prompt names at most this many to save tokens; asks for anything else are checked against all shelves.
        const int MaxNamed = 30;

        static readonly List<DaggerfallWorkshop.DaggerfallLoot> stockShelf = new List<DaggerfallWorkshop.DaggerfallLoot>();
        static readonly List<DaggerfallWorkshop.Game.Items.DaggerfallUnityItem> stockItems = new List<DaggerfallWorkshop.Game.Items.DaggerfallUnityItem>();

        /// <summary>True when the player is inside a shop and talking to one of its staff.</summary>
        public static bool Keeps(NpcProfile p)
        {
            NpcSession s = NpcSession.Current;
            if (s == null || s.Profile != p || s.Target == null || s.Target.Static == null || !s.Target.IsStaff)
                return false;
            PlayerEnterExit pee = GameManager.Instance.PlayerEnterExit;
            return pee != null && pee.IsPlayerInsideBuilding && pee.Interior != null &&
                   DaggerfallWorkshop.Utility.RMBLayout.IsShop(pee.BuildingType);
        }

        /// <summary>Reads the shelves (stocking them first if the day's stock is not there yet) into the stock list.</summary>
        public static List<DaggerfallWorkshop.Game.Items.DaggerfallUnityItem> Stock()
        {
            stockShelf.Clear();
            stockItems.Clear();
            PlayerEnterExit pee = GameManager.Instance.PlayerEnterExit;
            int today = DaggerfallWorkshop.DaggerfallLoot.CreateStockedDate(DaggerfallWorkshop.DaggerfallUnity.Instance.WorldTime.Now);
            foreach (var loot in pee.Interior.GetComponentsInChildren<DaggerfallWorkshop.DaggerfallLoot>())
            {
                if (loot.ContainerType != DaggerfallWorkshop.LootContainerTypes.ShopShelves)
                    continue;
                if (loot.stockedDate < today)
                    loot.StockShopShelf(pee.BuildingDiscoveryData);
                // Reason: every shelf item counts - a cap hid real stock (a candle past the 16th item "did not exist").
                for (int i = 0; i < loot.Items.Count; i++)
                {
                    var it = loot.Items.GetItem(i);
                    if (it == null || it.IsQuestItem)
                        continue;
                    stockShelf.Add(loot);
                    stockItems.Add(it);
                }
            }
            // #region agent log
            var names = new List<string>();
            foreach (var it in stockItems)
                names.Add(it.LongName + (it.stackCount > 1 ? " x" + it.stackCount : ""));
            NpcHandover.Dbg("H7", "shop stock", "{\"building\":" + NpcHandover.Q(pee.BuildingType.ToString()) + ",\"items\":" + stockItems.Count +
                ",\"names\":" + NpcHandover.Q(string.Join(", ", names.ToArray())) + "}");
            // #endregion
            return stockItems;
        }

        public static int Price(DaggerfallWorkshop.Game.Items.DaggerfallUnityItem item)
        {
            int quality = GameManager.Instance.PlayerEnterExit.BuildingDiscoveryData.quality;
            int price = Mathf.Max(1, DaggerfallWorkshop.Game.Formulas.FormulaHelper.CalculateTradePrice(Mathf.Max(1, item.value), quality, false));
            NpcProfile seller = NpcSession.Current != null ? NpcSession.Current.Profile : null;
            if (seller != null && seller.Discount > 0 && NpcWorldStore.Today() <= seller.DiscountUntilDay)
                price = Mathf.Max(1, Mathf.RoundToInt(price * (100 - seller.Discount) / 100f));
            return price;
        }

        /// <summary>Takes ONE of the item (one from a stack) off whichever shelf still holds it. Null if it is gone.</summary>
        public static DaggerfallWorkshop.Game.Items.DaggerfallUnityItem TakeOne(DaggerfallWorkshop.Game.Items.DaggerfallUnityItem item)
        {
            foreach (var shelf in stockShelf)
            {
                if (shelf != null && shelf.Items.Contains(item))
                {
                    // Reason: buying "a candle" from a stack of 12 sells one candle, not all twelve.
                    var one = item.IsAStack() ? shelf.Items.SplitStack(item, 1) : item;
                    if (one == null)
                        one = item;
                    shelf.Items.RemoveItem(one);
                    return one;
                }
            }
            return null;
        }

        /// <summary>Opens the game's own sell window, so the player sells to this shop at vanilla prices.</summary>
        public static void OpenSell(IUserInterfaceManager ui, IUserInterfaceWindow previous)
        {
            ui.PushWindow(UIWindowFactory.GetInstanceWithArgs(UIWindowType.Trade,
                new object[] { ui, previous, DaggerfallTradeWindow.WindowModes.Sell, null }));
        }

        static readonly string[] BuyVague =
        {
            "i", "me", "my", "you", "your", "yours", "the", "a", "an", "some", "any", "want", "wants", "would", "like",
            "buy", "buying", "bought", "sell", "show", "goods", "wares", "item", "items", "have", "has", "do", "does",
            "please", "get", "got", "need", "one", "how", "much", "cost", "costs", "price", "is", "are", "it", "this",
            "that", "these", "those", "of", "for", "to", "in", "on", "can", "could", "may", "shall", "will", "take",
            "yes", "yeah", "here", "fine", "good", "friend", "well", "now", "really", "very", "just",
            "gold", "coin", "coins", "septim", "septims", "money", "pay", "paid", "trade", "deal", "okay", "another",
            "splendid", "own", "way", "light", "path", "adventure", "adventures", "may", "bring", "aid", "wise", "choice",
            "give", "gives", "hand", "hands", "embark", "ventures", "enjoy", "use", "fair", "price",
            "what", "which", "who", "where", "when", "why", "other", "else", "more", "mean", "meant", "about", "with",
            "and", "but", "not", "then", "there", "them", "they", "also", "again", "still", "all", "should", "did",
            "was", "were", "know", "think", "tell", "say", "fetch", "find", "help", "out", "anything", "something",
        };

        /// <summary>Set by the talk window for a typed line (not list actions) while its reply is applied.</summary>
        public static bool TalkTurn;

        static readonly System.Text.RegularExpressions.Regex BuyAsk = new System.Text.RegularExpressions.Regex(
            // Reason: "what do you need?" asks what the NPC needs - only the player wanting or needing something is shopping.
            @"\b(buy|purchase|(?<!\byou\s)(want|need)|looking\s+for|how\s+much|price|cost|sell\s+me|do\s+you\s+have|have\s+you\s+got|got\s+any|i'?ll\s+take)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        // Reason: "I need info about the rival" asks for knowledge - the shelves never hold info, news or rumours.
        static readonly System.Text.RegularExpressions.Regex Knowledge = new System.Text.RegularExpressions.Regex(
            @"\b(info|information|news|rumou?rs?|gossip|details?|advice|answers?|secrets?|whereabouts)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        static readonly System.Text.RegularExpressions.Regex SaleWords = new System.Text.RegularExpressions.Regex(
            @"\b(bought|sold|purchas\w*|paid)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        /// <summary>Prompt line before the AI answers: the real shelf answer for the item the player asks to buy, or "".</summary>
        public static string Truth(NpcProfile p, string line)
        {
            if (string.IsNullOrEmpty(line) || !Keeps(p))
                return "";
            // Reason: "too expensive - 3 gold?" names no item; the NPC must still know the open offer and its fair bounds.
            if (offerKey == p.Key && Haggle.IsMatch(line))
                return "\n(The truth the game knows: you offered the " + offerName + " for " + offerPrice + " gold. If the stranger bargains, " +
                       "you may agree, refuse, or meet them part way - but only between " + NpcSkillStall.Lowest(p, offerBase) +
                       " and " + Mathf.Max(1, Mathf.RoundToInt(offerBase * MaxBargain)) + " gold. Name your new price plainly. " + NpcBrain.GameTag + ")";
            if (!BuyAsk.IsMatch(line) || Knowledge.IsMatch(line))
                return "";
            var stock = Stock();
            int score;
            var best = MatchNamed(line, stock, out score);
            if (best != null)
            {
                int basePrice = Price(best);
                int now = offerKey == p.Key && offerName == best.LongName ? offerPrice : basePrice;
                return "\n(The truth the game knows: the " + best.LongName + " is on your shelves; its price is " + now +
                       " gold. Quote exactly that price and ask them to pay it. Only if they bargain may you lower or raise it (between " +
                       NpcSkillStall.Lowest(p, basePrice) + " and " + Mathf.Max(1, Mathf.RoundToInt(basePrice * MaxBargain)) +
                       " gold) - name the new price plainly. Never mention any other price you said before. The game hands it over only when they pay - " +
                       "do not say you hand it over yet. " + NpcBrain.GameTag + ")";
            }
            string asked = Asked(line);
            if (asked == null)
                return "";
            return "\n(The truth the game knows: your shelves hold NO " + asked + ". Say plainly you do not have it; never offer it, name a price " +
                   "for it, or say it was sold before. " + NpcBrain.GameTag + ")";
        }

        /// <summary>
        /// After the reply, for a typed line in a shop: pays a quoted offer, quotes a named item, or completes a real
        /// handover; words that claim a sale or handover that did not happen are corrected. Returns a chat line, or "".
        /// </summary>
        public static string Settle(NpcProfile p, NpcReply r, string line)
        {
            if (!TalkTurn || r == null || !Keeps(p))
                return "";
            string missing = null;
            bool judged = NpcMeaning.Judged;
            // Reason: price words in a line the AI judged as paying or saying yes are no bargaining.
            bool bargained = !string.IsNullOrEmpty(line) && Haggle.IsMatch(line) &&
                             !(judged && (NpcMeaning.Now.TakesGold > 0 || NpcMeaning.Now.Answer == "yes"));
            bool buys = judged ? NpcMeaning.Now.Player == NpcMeaning.Buy : !string.IsNullOrEmpty(line) && BuyAsk.IsMatch(line) && !Knowledge.IsMatch(line);
            // #region agent log
            NpcHandover.Dbg("H47", "shop meaning", "{\"judged\":" + NpcHandover.B(judged) + ",\"player\":" + NpcHandover.Q(NpcMeaning.Now.Player) +
                ",\"answer\":" + NpcHandover.Q(NpcMeaning.Now.Answer) + ",\"takesGold\":" + NpcMeaning.Now.TakesGold + ",\"givesItem\":" + NpcHandover.Q(NpcMeaning.Now.GivesItem) +
                ",\"bargained\":" + NpcHandover.B(bargained) + ",\"buys\":" + NpcHandover.B(buys) + "}");
            // #endregion
            string dealt = null;
            // Reason: "would you take 3 gold?" is bargaining, not paying - the NPC answers first, the game adopts its price.
            if (!(bargained && offerKey == p.Key))
                dealt = OnSaid(p, line);
            if (dealt == null && !string.IsNullOrEmpty(line) && buys)
                dealt = QuoteNamed(p, line, out missing);
            if (dealt == null && offerKey != p.Key)
                dealt = ConfirmHandover(p, r);
            bool moved = dealt != null && (dealt.StartsWith("(You buy") || dealt.Contains(" gives you the "));
            if (!moved && offerKey == p.Key)
            {
                // Reason: the price comes from the game; the NPC's words may only move it when the player bargained.
                AlignPrice(r, bargained);
                bool shortPaid = dealt != null && dealt.StartsWith("(That is not enough");
                dealt = (shortPaid ? "(That is not enough - the " : "(The ") + offerName + " costs " + offerPrice +
                        " gold. To buy it, say: \"here is your " + offerPrice + " gold\".)";
            }
            if (missing != null)
                r.Say = "I am sorry, I have no " + missing + " on my shelves.";
            else if (!moved && !string.IsNullOrEmpty(r.Say) && HandsOver.IsMatch(r.Say))
            {
                // Reason: "here is your torch" with nothing handed over is a lie the player would act on.
                var kept = new List<string>();
                foreach (string s in System.Text.RegularExpressions.Regex.Split(r.Say, @"(?<=[.!?])\s+"))
                    if (s.Trim().Length > 0 && !HandsOver.IsMatch(s))
                        kept.Add(s.Trim());
                r.Say = kept.Count > 0 ? string.Join(" ", kept.ToArray()) : "Nothing has changed hands yet.";
            }
            if (!moved)
            {
                // Reason: a sale the game did not make must not become a memory the NPC builds on later.
                if (!string.IsNullOrEmpty(r.Memory) && SaleWords.IsMatch(r.Memory))
                    r.Memory = "";
                int purged = p.Memories.RemoveAll(m => SaleWords.IsMatch(m) && m.IndexOf(" gold.", System.StringComparison.Ordinal) < 0 &&
                                                       m.IndexOf("shelves", System.StringComparison.Ordinal) < 0);
                // #region agent log
                if (purged > 0)
                    NpcHandover.Dbg("H14", "false sale memories purged", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"purged\":" + purged + "}");
                // #endregion
            }
            if (r.Action == "trade")
                r.Action = "none";
            // #region agent log
            NpcHandover.Dbg("H14", "shop settle", "{\"line\":" + NpcHandover.Q(line) + ",\"dealt\":" + NpcHandover.Q(dealt) + ",\"moved\":" + NpcHandover.B(moved) +
                ",\"missing\":" + NpcHandover.Q(missing) + ",\"say\":" + NpcHandover.Q(r.Say) + ",\"gold\":" + GameManager.Instance.PlayerEntity.GoldPieces + "}");
            // #endregion
            return dealt ?? "";
        }

        static readonly System.Text.RegularExpressions.Regex AskedItem = new System.Text.RegularExpressions.Regex(
            @"\b(?:buy|purchase|(?<!\byou\s)(?:want|need)|sell\s+me|do\s+you\s+(?:have|sell|stock)|have\s+you\s+got|got\s+any|looking\s+for|i'?ll\s+take|how\s+much\s+(?:is|are|for))" +
            @"\s+(?:an?\s+|some\s+|the\s+|any\s+|your\s+|a\s+few\s+|more\s+)?([a-z][a-z'-]{2,})", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        /// <summary>
        /// The thing a line plainly asks to buy ("do you have rope", "I want a torch"), or null. Only this may be called
        /// missing from the shelves - a stray word ("what", "mean") must never become an item the shop "does not have".
        /// </summary>
        static string Asked(string line)
        {
            var m = AskedItem.Match(line ?? "");
            if (!m.Success)
                return null;
            string w = m.Groups[1].Value.ToLowerInvariant();
            return System.Array.IndexOf(BuyVague, w) >= 0 || NpcPlanBring.Parts(w) != null ? null : w;
        }

        /// <summary>The word stems a line carries that could name an item.</summary>
        static List<string> Stems(string line)
        {
            var stems = new List<string>();
            foreach (string raw in System.Text.RegularExpressions.Regex.Split(line.ToLowerInvariant(), @"[^a-z']+"))
            {
                string w = raw.Trim('\'');
                if (w.Length < 3 || System.Array.IndexOf(BuyVague, w) >= 0)
                    continue;
                stems.Add(w.EndsWith("s") && w.Length > 4 ? w.Substring(0, w.Length - 1) : w);
                string[] parts = NpcPlanBring.Parts(w);
                if (parts != null)
                    stems.AddRange(parts);
            }
            return stems;
        }

        /// <summary>The shelf item a line names best, or null (tie or none).</summary>
        static DaggerfallWorkshop.Game.Items.DaggerfallUnityItem MatchNamed(string line, List<DaggerfallWorkshop.Game.Items.DaggerfallUnityItem> stock, out int score)
        {
            score = 0;
            var stems = Stems(line);
            if (stems.Count == 0)
                return null;
            DaggerfallWorkshop.Game.Items.DaggerfallUnityItem best = null;
            bool tie = false;
            for (int i = 0; i < stock.Count; i++)
            {
                string n = stock[i].LongName.ToLowerInvariant();
                int sc = 0;
                foreach (string stem in stems)
                {
                    if (System.Text.RegularExpressions.Regex.IsMatch(n, @"\b" + System.Text.RegularExpressions.Regex.Escape(stem)))
                        sc++;
                    // Reason: players type "torche"; a trailing e never changes the thing they mean.
                    else if (stem.EndsWith("e") && stem.Length > 4 &&
                             System.Text.RegularExpressions.Regex.IsMatch(n, @"\b" + System.Text.RegularExpressions.Regex.Escape(stem.Substring(0, stem.Length - 1))))
                        sc++;
                }
                if (sc > score) { best = stock[i]; score = sc; tie = false; }
                else if (sc == score && sc > 0 && best != null && stock[i].LongName != best.LongName) tie = true;
            }
            return tie ? null : best;
        }

        // One open shop offer at a time: the game quoted a real price; paying or saying yes delivers the item.
        static string offerKey, offerName;
        static int offerPrice, offerBase;
        // Reason: bargaining may move the vanilla price, but only within fair bounds the game enforces. The lower
        // bound is the seller's own (NpcSkillStall.Lowest: 0.9 of the price, up to 0.97 for a master at selling).
        const float MaxBargain = 1.5f;
        static readonly System.Text.RegularExpressions.Regex Haggle = new System.Text.RegularExpressions.Regex(
            @"\b(cheaper|discount|lower|less|too\s+(much|expensive|high|steep|pricey|dear)|reduce|haggle|bargain|how\s+about|would\s+you\s+take|will\s+you\s+take|make\s+it|best\s+price|for\s+\d+|\d+\s+instead)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        static readonly System.Text.RegularExpressions.Regex Accept = new System.Text.RegularExpressions.Regex(
            @"\b(yes|yeah|yep|aye|ok(ay)?|deal|agreed?|here|coins?|gold|septims?|pay|paid|take it|i'?ll take|hand)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        /// <summary>The player's line asks for a shelf item: quote its real price (or say the shelves lack it). Returns a chat line, or null.</summary>
        static string QuoteNamed(NpcProfile p, string line, out string missing)
        {
            missing = null;
            if (string.IsNullOrEmpty(line) || !Keeps(p))
                return null;
            var stock = Stock();
            if (stock.Count == 0)
                return null;
            int score;
            var best = MatchNamed(line, stock, out score);
            // #region agent log
            NpcHandover.Dbg("H13", "shop quote?", "{\"line\":" + NpcHandover.Q(line) + ",\"best\":" + NpcHandover.Q(best != null ? best.LongName : null) + ",\"score\":" + score + "}");
            // #endregion
            if (best == null)
            {
                // Reason: the player named something the shelves do not hold; without this correction the AI invents it.
                missing = Asked(line);
                if (missing == null)
                    return null;
                offerKey = null;
                return "(There is no " + missing + " on these shelves - the shop does not have it.)";
            }
            offerKey = p.Key;
            offerName = best.LongName;
            offerPrice = offerBase = Price(best);
            // #region agent log
            NpcHandover.Dbg("H13", "shop offer", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"item\":" + NpcHandover.Q(offerName) + ",\"price\":" + offerPrice + "}");
            // #endregion
            return "(The " + offerName + " costs " + offerPrice + " gold. To buy it, say: \"here is your " + offerPrice + " gold\".)";
        }

        /// <summary>The player pays or accepts a quoted offer: the item is really delivered. Returns a chat line, or null.</summary>
        public static string OnSaid(NpcProfile p, string line)
        {
            if (p == null || offerKey != p.Key)
                return null;
            bool accepts = NpcMeaning.Judged ? NpcMeaning.Now.Answer == "yes" || NpcMeaning.Now.TakesGold > 0 : !string.IsNullOrEmpty(line) && Accept.IsMatch(line);
            if (string.IsNullOrEmpty(line) || !accepts)
            {
                // Reason: talk of something else lets the offer lapse instead of firing on a later "yes" about something else.
                offerKey = null;
                return null;
            }
            string name = offerName;
            int price = offerPrice;
            int paid = NpcMeaning.Judged && NpcMeaning.Now.TakesGold > 0 ? NpcMeaning.Now.TakesGold : NpcHeld.Offered(line);
            // Reason: "here is your 1 gold" for a 3 gold item is not the deal; the offer stays open with the right sentence.
            if (paid >= 0 && paid < price)
                return "(That is not enough - the " + name + " costs " + price + " gold. To buy it, say: \"here is your " + price + " gold\".)";
            offerKey = null;
            var stock = Stock();
            for (int i = 0; i < stock.Count; i++)
                if (stock[i].LongName == name)
                    return Spent(Complete(p, stock[i], false, price));
            return "(The " + name + " is no longer on the shelves - nothing changed hands.)";
        }

        public static void Reset()
        {
            offerKey = offerName = null;
        }

        // Reason: "here is your torch" must really hand it over; a denial or a question names no such cue.
        static readonly System.Text.RegularExpressions.Regex HandsOver = new System.Text.RegularExpressions.Regex(
            @"\b(here\s+(is|are|you\s+go)|yours\b|hand(ed)?\s+(over|you)|gives?\s+you)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        /// <summary>The shopkeeper's reply hands over a named shelf item: the sale (or gift) really happens. Returns a chat line, or null.</summary>
        public static string ConfirmHandover(NpcProfile p, NpcReply r)
        {
            if (NpcMeaning.Judged)
                return ConfirmJudged(p, r);
            if (r == null || string.IsNullOrEmpty(r.Say) || !Keeps(p) || !HandsOver.IsMatch(r.Say))
                return null;
            bool free = r.Action == "give_item" || r.Action == "gift";
            if (!free && r.Action != "trade" && r.Action != NpcHeld.SellItem)
                return null;
            var stock = Stock();
            if (stock.Count == 0)
                return null;
            int score;
            var best = MatchNamed(r.Say, stock, out score);
            // #region agent log
            NpcHandover.Dbg("H13", "shop handover?", "{\"action\":" + NpcHandover.Q(r.Action) + ",\"best\":" + NpcHandover.Q(best != null ? best.LongName : null) + ",\"score\":" + score + ",\"free\":" + NpcHandover.B(free) + "}");
            // #endregion
            if (best == null)
                return "(Nothing changed hands - the shelves hold no such item.)";
            return Complete(p, best, free, -1);
        }

        /// <summary>
        /// The judged handover: the shelf item the AI says the NPC hands over (meaning.gives_item) moves only if it is
        /// really on the shelves - free only as a gift action, else only for gold the player really pays now.
        /// </summary>
        static string ConfirmJudged(NpcProfile p, NpcReply r)
        {
            NpcMeaning m = NpcMeaning.Now;
            if (r == null || m.GivesItem.Length == 0 || !Keeps(p))
                return null;
            bool free = (r.Action == "give_item" || r.Action == "gift") && m.TakesGold == 0;
            var stock = Stock();
            int score = 0;
            var best = stock.Count > 0 ? MatchNamed(m.GivesItem, stock, out score) : null;
            int price = best != null ? Price(best) : 0;
            // #region agent log
            NpcHandover.Dbg("H47", "shop handover judged", "{\"givesItem\":" + NpcHandover.Q(m.GivesItem) + ",\"best\":" + NpcHandover.Q(best != null ? best.LongName : null) +
                ",\"score\":" + score + ",\"free\":" + NpcHandover.B(free) + ",\"takesGold\":" + m.TakesGold + ",\"price\":" + price + "}");
            // #endregion
            // Reason: a thing from the NPC's own goods (not the shelves) is handed over by the give_item action later.
            if (best == null)
                return NpcGoods.Find(p, m.GivesItem) >= 0 ? null : "(Nothing changed hands - the shelves hold no " + m.GivesItem + ".)";
            if (!free && m.TakesGold < price)
            {
                offerKey = p.Key;
                offerName = best.LongName;
                offerPrice = offerBase = price;
                return (m.TakesGold > 0 ? "(That is not enough - the " : "(The ") + offerName + " costs " + price +
                       " gold. To buy it, say: \"here is your " + price + " gold\".)";
            }
            return Spent(Complete(p, best, free, -1));
        }

        static string Complete(NpcProfile p, DaggerfallWorkshop.Game.Items.DaggerfallUnityItem item, bool free, int quoted)
        {
            int price = free ? 0 : (quoted >= 0 ? quoted : Price(item));
            DaggerfallWorkshop.Game.Entity.PlayerEntity pe = GameManager.Instance.PlayerEntity;
            if (pe.GoldPieces < price)
                return "(The " + item.LongName + " costs " + price + " gold - you have only " + pe.GoldPieces + ".)";
            item = TakeOne(item);
            if (item == null)
                return null;
            pe.GoldPieces -= price;
            pe.Items.AddItem(item);
            NpcProfileStore.AddMemory(p, free ? "I gave the player " + item.LongName + " from the shelves."
                                              : "The player bought " + item.LongName + " from the shelves.");
            NpcSkillStall.SoldTo(p, price, free ? 0 : Price(item));
            NpcProfileStore.MarkDirty();
            return free ? "(" + p.Name + " gives you the " + item.LongName + ".)"
                        : "(You buy the " + item.LongName + " for " + price + " gold.)";
        }

    }
}
