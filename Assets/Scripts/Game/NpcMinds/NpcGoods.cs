// NPC Minds - an NPC's goods (from their work and adventures) become real items the player
// can buy or receive as a gift; gold goes into the NPC's purse for the society simulation
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace NpcMinds
{
    public static class NpcGoods
    {
        const int MaxOffers = 8;
        const string HeldKind = "held:", ShopKind = "shop:";
        const string SellRow = "> Sell my things to you...";

        // Offers stay the same while the player keeps talking to the same NPC.
        static string offersFor;
        static readonly List<DaggerfallWorkshop.Game.Items.DaggerfallUnityItem> offers = new List<DaggerfallWorkshop.Game.Items.DaggerfallUnityItem>();
        static readonly List<string> offerKinds = new List<string>();

        public static void Reset()
        {
            offersFor = null;
            offers.Clear();
            offerKinds.Clear();
        }

        public static DaggerfallWorkshop.Game.Items.DaggerfallUnityItem Create(string kind)
        {
            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            // Reason: "weapon:Longsword:Elven" is the very item an NPC said they have - built exactly, or a random one if the words do not fit.
            if (kind != null && kind.Contains(":"))
            {
                string[] k = kind.Split(':');
                try
                {
                    if (k[0] == "weapon")
                        return DaggerfallWorkshop.Game.Items.ItemBuilder.CreateWeapon(
                            (DaggerfallWorkshop.Game.Items.Weapons)System.Enum.Parse(typeof(DaggerfallWorkshop.Game.Items.Weapons), k[1]),
                            (DaggerfallWorkshop.Game.Items.WeaponMaterialTypes)System.Enum.Parse(typeof(DaggerfallWorkshop.Game.Items.WeaponMaterialTypes), k[2]));
                    // Reason: "item:group:template" and "potion:recipe" are things an NPC really made (NpcCraft).
                    if (k[0] == "item")
                        return DaggerfallWorkshop.Game.Items.ItemBuilder.CreateItem((DaggerfallWorkshop.Game.Items.ItemGroups)int.Parse(k[1]), int.Parse(k[2]));
                    if (k[0] == "potion")
                        return DaggerfallWorkshop.Game.Items.ItemBuilder.CreatePotion(int.Parse(k[1]));
                    if (k[0] == "armor")
                        return DaggerfallWorkshop.Game.Items.ItemBuilder.CreateArmor(pe.Gender, pe.Race,
                            (DaggerfallWorkshop.Game.Items.Armor)System.Enum.Parse(typeof(DaggerfallWorkshop.Game.Items.Armor), k[1]),
                            (DaggerfallWorkshop.Game.Items.ArmorMaterialTypes)System.Enum.Parse(typeof(DaggerfallWorkshop.Game.Items.ArmorMaterialTypes), k[2]));
                }
                catch (System.Exception ex)
                {
                    Debug.LogWarning("NPC Minds goods: " + kind + " - " + ex.Message);
                }
                kind = k[0];
            }
            switch (kind)
            {
                case "plant": return DaggerfallWorkshop.Game.Items.ItemBuilder.CreateRandomIngredient(DaggerfallWorkshop.Game.Items.ItemGroups.PlantIngredients1);
                case "creature": return DaggerfallWorkshop.Game.Items.ItemBuilder.CreateRandomIngredient(DaggerfallWorkshop.Game.Items.ItemGroups.CreatureIngredients1);
                case "potion": return DaggerfallWorkshop.Game.Items.ItemBuilder.CreateRandomPotion();
                case "weapon": return DaggerfallWorkshop.Game.Items.ItemBuilder.CreateRandomWeapon(pe.Level);
                case "armor": return DaggerfallWorkshop.Game.Items.ItemBuilder.CreateRandomArmor(pe.Level, pe.Gender, pe.Race);
                case "clothing": return DaggerfallWorkshop.Game.Items.ItemBuilder.CreateRandomClothing(pe.Gender, pe.Race);
                case "gem": return DaggerfallWorkshop.Game.Items.ItemBuilder.CreateRandomGem();
                case "jewellery": return DaggerfallWorkshop.Game.Items.ItemBuilder.CreateRandomJewellery();
                case "book": return DaggerfallWorkshop.Game.Items.ItemBuilder.CreateRandomBook();
                case "religious": return DaggerfallWorkshop.Game.Items.ItemBuilder.CreateRandomReligiousItem();
                case "loot":
                    float roll = UnityEngine.Random.value;
                    if (roll < 0.25f) return DaggerfallWorkshop.Game.Items.ItemBuilder.CreateRandomMagicItem(pe.Level, pe.Gender, pe.Race);
                    if (roll < 0.55f) return DaggerfallWorkshop.Game.Items.ItemBuilder.CreateRandomWeapon(pe.Level);
                    if (roll < 0.8f) return DaggerfallWorkshop.Game.Items.ItemBuilder.CreateRandomArmor(pe.Level, pe.Gender, pe.Race);
                    return DaggerfallWorkshop.Game.Items.ItemBuilder.CreateRandomGem();
                default: return DaggerfallWorkshop.Game.Items.ItemBuilder.CreateRandomIngredient();
            }
        }

        static void BuildOffers(NpcProfile p)
        {
            bool shop = NpcShop.Keeps(p);
            string signature = p.Key + "#" + p.Goods.Count + "#" + p.Held.Count;
            if (offersFor == signature && !shop)
                return;
            offersFor = signature;
            offers.Clear();
            offerKinds.Clear();
            // Reason: a shopkeeper sells the shop's real shelf stock first; shelves change, so this list is never cached.
            if (shop)
            {
                var stock = NpcShop.Stock();
                for (int i = 0; i < stock.Count; i++)
                {
                    offers.Add(stock[i]);
                    offerKinds.Add(ShopKind + i);
                }
            }
            // Reason: what the player gave or sold this NPC is really theirs now, so it can be bought back here.
            var held = NpcHeld.Offers(p);
            for (int i = 0; i < held.Count && i < MaxOffers; i++)
            {
                offers.Add(held[i]);
                offerKinds.Add(HeldKind + i);
            }
            for (int i = 0, own = 0; i < p.Goods.Count && own < MaxOffers; i++, own++)
            {
                DaggerfallWorkshop.Game.Items.DaggerfallUnityItem item = null;
                try { item = Create(p.Goods[i]); }
                catch (System.Exception ex) { Debug.LogWarning("NPC Minds goods: " + ex.Message); }
                if (item == null)
                    continue;
                offers.Add(item);
                offerKinds.Add(p.Goods[i]);
            }
        }

        static int PriceAt(NpcProfile p, int index)
        {
            return offerKinds[index].StartsWith(ShopKind) ? NpcShop.Price(offers[index]) : Price(p, offers[index]);
        }

        public static int Price(NpcProfile p, DaggerfallWorkshop.Game.Items.DaggerfallUnityItem item)
        {
            int baseValue = Mathf.Max(5, item.value);
            float mood = p.Disposition >= 50 ? 0.8f : (p.Disposition <= -20 ? 1.5f : 1.1f);
            return Mathf.Max(1, Mathf.RoundToInt(baseValue * mood * NpcCrisis.PriceFactor(p) * NpcRenown.PriceFactor(p) * NpcClaims.PriceFactor(p)));
        }

        /// <summary>Opens a buy list of this NPC's goods over the given window.</summary>
        public static void OpenTrade(IUserInterfaceManager ui, IUserInterfaceWindow previous, NpcProfile p)
        {
            // Reason: from the new talk screen the goods are rows of that screen, not a list window over it.
            NpcTalkScreen screen = ui.TopWindow as NpcTalkScreen;
            if (screen != null)
            {
                screen.ShowGoods(p, "");
                return;
            }
            BuildOffers(p);
            bool shop = NpcShop.Keeps(p);
            if (offers.Count == 0 && !shop)
            {
                DaggerfallUI.MessageBox(p.Name + " has nothing to sell right now.");
                return;
            }
            var picker = new DaggerfallListPickerWindow(ui, previous);
            for (int i = 0; i < offers.Count; i++)
                picker.ListBox.AddItem(NpcProfileStore.Clip(offers[i].LongName, 22) + (offers[i].stackCount > 1 ? " x" + offers[i].stackCount : "") +
                                       " - " + PriceAt(p, i) + "g");
            if (shop)
                picker.ListBox.AddItem(SellRow);
            DaggerfallListPickerWindow.OnItemPickedEventHandler pick = (index, label) =>
            {
                // #region agent log
                NpcHandover.Dbg("H13", "goods picked", "{\"index\":" + index + ",\"offers\":" + offers.Count + "}");
                // #endregion
                picker.CloseWindow();
                if (index < 0)
                    return;
                if (index >= offers.Count)
                {
                    NpcShop.OpenSell(ui, previous);
                    return;
                }
                // Reason: a click or an arrow key only picks a row - buying always asks first.
                var box = new DaggerfallMessageBox(ui, DaggerfallMessageBox.CommonMessageBoxButtons.YesNo,
                    BuyQuestion(p, index), previous);
                box.OnButtonClick += (sender, button) =>
                {
                    sender.CloseWindow();
                    if (button == DaggerfallMessageBox.MessageBoxButtons.Yes && !BuyOffer(p, index) && buyError != null)
                        DaggerfallUI.MessageBox(buyError);
                };
                box.Show();
            };
            picker.OnItemPicked += pick;
            // Reason: the vanilla pick event fires only on a double-click; a single click must buy too.
            picker.ListBox.OnSelectItem += () => pick(picker.ListBox.SelectedIndex, null);
            ui.PushWindow(picker);
        }

        static string buyError;

        /// <summary>Why the last purchase did not happen (no gold, gone from the shelf), or null.</summary>
        public static string BuyError { get { return buyError; } }

        /// <summary>The goods this person sells now, one line each ("name xN - 12g"). True when they keep a shop.</summary>
        public static bool OfferLabels(NpcProfile p, List<string> labels)
        {
            BuildOffers(p);
            for (int i = 0; i < offers.Count; i++)
                labels.Add(NpcProfileStore.Clip(offers[i].LongName, 34) + (offers[i].stackCount > 1 ? " x" + offers[i].stackCount : "") + " - " + PriceAt(p, i) + "g");
            return NpcShop.Keeps(p);
        }

        public static string BuyQuestion(NpcProfile p, int index)
        {
            return index < 0 || index >= offers.Count ? "" : "Buy " + offers[index].LongName + " for " + PriceAt(p, index) + " gold?";
        }

        /// <summary>The player buys the offer at this place in the list; the person remembers it and the talk shows it.</summary>
        public static bool BuyOffer(NpcProfile p, int index)
        {
            buyError = null;
            int price;
            string name = Buy(p, index, out price);
            NpcProfileStore.MarkDirty();
            if (name == null)
                return false;
            // Reason: the NPC must know what was bought - the talk remembers it and the line shows at once.
            NpcProfileStore.AddChat(p, "Player", "I take the " + name + " for " + price + " gold.");
            TalkWindowBridge.Note(p, "(You buy the " + name + " for " + price + " gold.)");
            return true;
        }

        /// <summary>The player buys offer index. Returns the item's name and sets price, or null when it failed.</summary>
        static string Buy(NpcProfile p, int index, out int price)
        {
            price = 0;
            if (index < 0 || index >= offers.Count)
                return null;
            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            DaggerfallWorkshop.Game.Items.DaggerfallUnityItem item = offers[index];
            price = PriceAt(p, index);
            if (pe.GoldPieces < price)
            {
                buyError = "You cannot afford that (" + price + " gold).";
                return null;
            }
            bool fromShelf = offerKinds[index].StartsWith(ShopKind);
            if (fromShelf)
            {
                item = NpcShop.TakeOne(item);
                if (item == null)
                {
                    buyError = "That is no longer on the shelves.";
                    offersFor = null;
                    return null;
                }
            }
            pe.GoldPieces -= price;
            pe.Items.AddItem(item);
            NpcOwnWordKeep.Gave(p, item.LongName); // Reason: a promised thing the player then buys from them is a word kept.
            // Shelf sales go to the shop's till, not the NPC's own purse.
            if (!fromShelf)
            {
                // Reason: player gold is outside the town books - boundary in to the seller (D10).
                NpcLedger.BoundaryGain(p, price, "the stranger", "sold " + item.LongName);
                if (offerKinds[index].StartsWith(HeldKind))
                    NpcHeld.Sold(p, int.Parse(offerKinds[index].Substring(HeldKind.Length)));
                else
                    p.Goods.Remove(offerKinds[index]);
            }
            NpcProfileStore.AddMemory(p, "The player bought " + item.LongName + " from me for " + price + " gold.");
            offersFor = null;
            return item.LongName;
        }

        /// <summary>
        /// Gives one of the NPC's goods to the player for free: the one the AI says they hand over (meaning.gives_item),
        /// only if it is really in their goods. Returns the item name or null.
        /// </summary>
        public static string GiveOne(NpcProfile p)
        {
            if (p.Goods.Count == 0)
                return null;
            int owed = NpcOwnWordDeed.ReadyAt(p, ""); // Reason: a thing set aside for a promise goes first ("the herbs" = the Clover gathered).
            int at = owed >= 0 ? owed : p.Goods.Count - 1;
            if (NpcMeaning.Judged)
            {
                at = Find(p, NpcMeaning.Now.GivesItem);
                if (at < 0 && NpcMeaning.Now.GivesItem.Length > 0)
                    at = owed;
                // #region agent log
                NpcHandover.Dbg("H47", "goods gift judged", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"givesItem\":" + NpcHandover.Q(NpcMeaning.Now.GivesItem) +
                    ",\"found\":" + NpcHandover.Q(at >= 0 ? NameOf(p.Goods[at]) : null) + "}");
                // #endregion
                if (at < 0)
                    return null;
            }
            string kind = p.Goods[at];
            DaggerfallWorkshop.Game.Items.DaggerfallUnityItem item = Create(kind);
            if (item == null)
                return null;
            p.Goods.RemoveAt(at);
            GameManager.Instance.PlayerEntity.Items.AddItem(item);
            offersFor = null;
            if (NpcMeaning.Judged)
                NpcMeaning.Now.GivesItem = "";
            NpcOwnWordKeep.Gave(p, item.LongName);
            return item.LongName;
        }

        /// <summary>The goods entry the words name best (most shared words), or -1.</summary>
        public static int Find(NpcProfile p, string words)
        {
            if (p == null || string.IsNullOrEmpty(words))
                return -1;
            int best = -1, bestScore = 0;
            for (int i = 0; i < p.Goods.Count; i++)
            {
                int score = Shared(words, NameOf(p.Goods[i]));
                if (score > bestScore) { best = i; bestScore = score; }
            }
            return best;
        }

        /// <summary>How many words (3+ letters) of an item's name the text names.</summary>
        public static int Shared(string text, string name)
        {
            int n = 0;
            string t = (text ?? "").ToLowerInvariant();
            foreach (string w in (name ?? "").ToLowerInvariant().Split(' ', ',', '(', ')', ':'))
                if (w.Length >= 3 && System.Text.RegularExpressions.Regex.IsMatch(t, @"\b" + System.Text.RegularExpressions.Regex.Escape(w)))
                    n++;
            return n;
        }

        /// <summary>
        /// A goods kind made exact: "creature" becomes the one real item rolled for it ("item:10:3"), so the words the AI is
        /// given and the goods page always name the same thing. Exact kinds come back unchanged.
        /// </summary>
        public static string Pin(string kind)
        {
            if (string.IsNullOrEmpty(kind) || kind.Contains(":"))
                return kind;
            try
            {
                DaggerfallWorkshop.Game.Items.DaggerfallUnityItem item = Create(kind);
                if (item == null)
                    return kind;
                if (item.ItemGroup == DaggerfallWorkshop.Game.Items.ItemGroups.Weapons)
                    return "weapon:" + (DaggerfallWorkshop.Game.Items.Weapons)item.TemplateIndex + ":" + (DaggerfallWorkshop.Game.Items.WeaponMaterialTypes)item.nativeMaterialValue;
                if (item.ItemGroup == DaggerfallWorkshop.Game.Items.ItemGroups.Armor)
                    return "armor:" + (DaggerfallWorkshop.Game.Items.Armor)item.TemplateIndex + ":" + (DaggerfallWorkshop.Game.Items.ArmorMaterialTypes)item.nativeMaterialValue;
                if (item.IsPotion)
                    return "potion:" + item.PotionRecipeKey;
                return "item:" + (int)item.ItemGroup + ":" + item.TemplateIndex;
            }
            catch (System.Exception) { return kind; }
        }

        /// <summary>Makes every goods entry of this NPC exact (old saves stored bare kinds like "creature").</summary>
        public static void PinAll(NpcProfile p)
        {
            for (int i = 0; p != null && i < p.Goods.Count; i++)
                p.Goods[i] = Pin(p.Goods[i]);
        }

        /// <summary>The words for a goods kind: the real item's name for an exact one ("weapon:Longsword:Elven").</summary>
        public static string NameOf(string kind)
        {
            if (kind == null || !kind.Contains(":"))
                return kind;
            try
            {
                DaggerfallWorkshop.Game.Items.DaggerfallUnityItem item = Create(kind);
                return item != null ? item.LongName : kind.Split(':')[0];
            }
            catch (System.Exception) { return kind.Split(':')[0]; }
        }

        public static string Describe(NpcProfile p)
        {
            if (p.Goods.Count == 0)
                return "none of your own";
            var counts = new Dictionary<string, int>();
            foreach (string g in p.Goods)
                counts[g] = counts.ContainsKey(g) ? counts[g] + 1 : 1;
            var parts = new List<string>();
            foreach (KeyValuePair<string, int> kv in counts)
                parts.Add(kv.Value + " " + NameOf(kv.Key));
            return string.Join(", ", parts.ToArray());
        }
    }

    // The shop's prompt, its price alignment and the bare-shelves correction (kept here so NpcShop.cs stays under 500 lines).
    public static partial class NpcShop
    {
        static readonly System.Text.RegularExpressions.Regex PriceInSay = new System.Text.RegularExpressions.Regex(
            @"\b(\d{1,6}|one|two|three|four|five|six|seven|eight|nine|ten|a\s+single)\s+(gold(\s+(pieces?|coins?))?|coins?|septims?|drakes?|gp)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        static readonly string[] NumberWords = { "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten" };

        static int ParseNumber(string word)
        {
            int n;
            if (int.TryParse(word, out n))
                return n;
            string w = word.ToLowerInvariant();
            if (w.StartsWith("a")) return 1;
            int i = System.Array.IndexOf(NumberWords, w);
            return i;
        }

        static int Clamp(int price, int basePrice)
        {
            int low = NpcSkillStall.Lowest(string.IsNullOrEmpty(offerKey) ? null : NpcProfileStore.FindByKey(offerKey), basePrice);
            return Mathf.Clamp(price, low, Mathf.Max(low, Mathf.RoundToInt(basePrice * MaxBargain)));
        }

        /// <summary>
        /// Lines the NPC's spoken prices up with the game's offer. When the player bargained, the NPC's last named price
        /// (within the fair bounds) becomes the offer; otherwise any other price it named is corrected to the offer.
        /// </summary>
        static void AlignPrice(NpcReply r, bool bargained)
        {
            if (string.IsNullOrEmpty(r.Say) || offerKey == null)
                return;
            var ms = PriceInSay.Matches(r.Say);
            if (ms.Count == 0)
                return;
            if (bargained)
            {
                int named = ParseNumber(ms[ms.Count - 1].Groups[1].Value);
                if (named > 0)
                    offerPrice = Clamp(named, offerBase);
            }
            int price = offerPrice;
            string before = r.Say;
            r.Say = PriceInSay.Replace(r.Say, m => price + " " + (price == 1 ? "gold piece" : "gold"));
            // #region agent log
            NpcHandover.Dbg("H15", "price aligned", "{\"bargained\":" + NpcHandover.B(bargained) + ",\"base\":" + offerBase + ",\"price\":" + price +
                ",\"before\":" + NpcHandover.Q(before) + ",\"after\":" + NpcHandover.Q(r.Say) + "}");
            // #endregion
        }

        /// <summary>A sale or shelf gift that really happened uses up what the AI said changes hands, so no later step repeats it.</summary>
        static string Spent(string done)
        {
            if (NpcMeaning.Judged && done != null && (done.StartsWith("(You buy") || done.Contains(" gives you the ")))
            {
                NpcMeaning.Now.GivesItem = "";
                NpcMeaning.Now.TakesGold = 0;
            }
            return done;
        }

        static readonly System.Text.RegularExpressions.Regex Bare = new System.Text.RegularExpressions.Regex(
            @"\b(shelves\s+are\s+(bare|empty)|nothing\s+(to\s+(sell|offer|trade)|for\s+sale)|(precious\s+)?little\s+to\s+(offer|sell)|have\s+no\s+(goods|wares)|out\s+of\s+stock|sold\s+out)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        /// <summary>A shopkeeper with stocked shelves never says they have nothing: such sentences are cut from the reply.</summary>
        public static void Correct(NpcProfile p, NpcReply r)
        {
            if (r == null || string.IsNullOrEmpty(r.Say) || !Bare.IsMatch(r.Say) || !Keeps(p) || Stock().Count == 0)
                return;
            var kept = new List<string>();
            foreach (string s in System.Text.RegularExpressions.Regex.Split(r.Say, @"(?<=[.!?])\s+"))
                if (s.Trim().Length > 0 && !Bare.IsMatch(s))
                    kept.Add(s.Trim());
            // #region agent log
            NpcHandover.Dbg("H11", "bare shelves cut", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"say\":" + NpcHandover.Q(r.Say) + "}");
            // #endregion
            r.Say = kept.Count > 0 ? string.Join(" ", kept.ToArray()) : "Have a look at what is on my shelves.";
        }

        /// <summary>Prompt line: what is really on this shop's shelves and how the NPC sells it.</summary>
        public static void Describe(System.Text.StringBuilder sb, NpcProfile p)
        {
            if (!Keeps(p))
            {
                // #region agent log
                NpcSession s = NpcSession.Current;
                PlayerEnterExit e = GameManager.Instance.PlayerEnterExit;
                NpcHandover.Dbg("H7", "not shopkeeper", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"static\":" + NpcHandover.B(s != null && s.Target != null && s.Target.Static != null) +
                    ",\"staff\":" + NpcHandover.B(s != null && s.Target != null && s.Target.IsStaff) + ",\"inside\":" + NpcHandover.B(e != null && e.IsPlayerInsideBuilding) +
                    ",\"building\":" + NpcHandover.Q(e != null ? e.BuildingType.ToString() : "") + "}");
                // #endregion
                return;
            }
            var items = Stock();
            sb.Append("You work in this shop (").Append(GameManager.Instance.PlayerEnterExit.BuildingType).Append("). ");
            if (items.Count == 0)
            {
                sb.Append("Its shelves are empty today.\n");
                return;
            }
            sb.Append("Really on its shelves now: ");
            int named = Mathf.Min(MaxNamed, items.Count);
            for (int i = 0; i < named; i++)
                sb.Append(i > 0 ? ", " : "").Append(items[i].LongName).Append(" (").Append(Price(items[i])).Append("g)");
            if (items.Count > named)
                sb.Append(" and ").Append(items.Count - named).Append(" more not named here (never say you lack something just because it is not in this list)");
            sb.Append(". Sell ONLY what is on these shelves, at these prices - never name an item or a price of your own. " +
                      "When the stranger greets you or seems unsure, tell them in your own words how to deal with you: they can buy " +
                      "by saying \"I want to buy\" and the item, pay with \"here is your ... gold\", sell you their things, or gift you something. When the stranger wants to buy, sell or trade, use action \"trade\" - the game quotes the real price and hands over the item when they pay. " +
                      "Never offer an item that is not on this list.\n");
        }
    }
}
