// NPC Minds - what an NPC really holds. An item the player hands over or sells is kept as the real item (saved with
// the NPC), so the NPC can later give it back, sell it back (also in their goods list), or buy more from the player -
// each only through an action the game checks: the item must exist, gold must really be there, prices stay sane.
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using DaggerfallWorkshop.Game;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using FullSerializer;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static class NpcHeld
    {
        public const string GiveBack = "give_back", SellItem = "sell_item", BuyItem = "buy_item";
        const int MaxHeld = 12;
        const float SellMin = 0.5f, SellMax = 3f, BuyMin = 0.25f, BuyMax = 1.2f;

        static readonly Regex Trade = new Regex(@"\b(sell|buy|bought|purchase|pay|price|gold|coins?|septims?|offer|\d+)\b", RegexOptions.IgnoreCase);

        /// <summary>
        /// A handed-in item really goes to the NPC: onto a shelf in their own shop, else into what they hold
        /// (they may use it for their goal or sell it when short of gold).
        /// </summary>
        public static void Receive(NpcProfile p, int group, int index)
        {
            if (!NpcShop.Keeps(p))
            {
                Take(p, DaggerfallWorkshop.Game.Items.ItemBuilder.CreateItem((DaggerfallWorkshop.Game.Items.ItemGroups)group, index));
                // #region agent log
                NpcHandover.Dbg("H24", "held", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"item\":\"" + group + ":" + index + "\",\"held\":" + p.Held.Count + "}");
                // #endregion
                return;
            }
            // Reason: Stock() restocks a stale shelf first - an item put on before that would be wiped at once.
            NpcShop.Stock();
            DaggerfallWorkshop.DaggerfallLoot shelf = null;
            foreach (DaggerfallWorkshop.DaggerfallLoot loot in GameManager.Instance.PlayerEnterExit.Interior.GetComponentsInChildren<DaggerfallWorkshop.DaggerfallLoot>())
                if (loot.ContainerType == DaggerfallWorkshop.LootContainerTypes.ShopShelves) { shelf = loot; break; }
            if (shelf != null)
                shelf.Items.AddItem(DaggerfallWorkshop.Game.Items.ItemBuilder.CreateItem((DaggerfallWorkshop.Game.Items.ItemGroups)group, index));
            // #region agent log
            NpcHandover.Dbg("H24", "shelved", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"item\":\"" + group + ":" + index + "\",\"shelf\":" + NpcHandover.B(shelf != null) + "}");
            // #endregion
        }

        public static void Take(NpcProfile p, DaggerfallWorkshop.Game.Items.DaggerfallUnityItem item)
        {
            var data = item.GetSaveData();
            data.stackCount = 1;
            p.Held.Add(data);
            while (p.Held.Count > MaxHeld)
                p.Held.RemoveAt(0);
        }

        static DaggerfallWorkshop.Game.Items.DaggerfallUnityItem Make(DaggerfallWorkshop.Game.Serialization.ItemData_v1 data)
        {
            // Reason: a fresh uid, so the returned item never clashes with one still in the pack (split stacks).
            return new DaggerfallWorkshop.Game.Items.DaggerfallUnityItem(data).Clone();
        }

        public static string NameOf(DaggerfallWorkshop.Game.Serialization.ItemData_v1 data)
        {
            try { return Make(data).LongName; }
            catch (System.Exception) { return data.shortName ?? "an item"; }
        }

        static int WorthOf(DaggerfallWorkshop.Game.Serialization.ItemData_v1 data)
        {
            try { return Mathf.Max(1, Make(data).value); }
            catch (System.Exception) { return 1; }
        }

        static int Named(NpcProfile p, string text)
        {
            return Named(p, text, false);
        }

        /// <summary>The held item the text names best (most shared words), the only one if there is one (unless strict), or -1.</summary>
        static int Named(NpcProfile p, string text, bool strict)
        {
            if (p.Held.Count == 0)
                return -1;
            int best = -1, bestScore = 0;
            bool tie = false;
            string t = (text ?? "").ToLowerInvariant();
            for (int i = 0; i < p.Held.Count; i++)
            {
                int score = 0;
                foreach (string w in NameOf(p.Held[i]).ToLowerInvariant().Split(' '))
                    if (w.Length >= 3 && Regex.IsMatch(t, @"\b" + Regex.Escape(w)))
                        score++;
                if (score > bestScore) { best = i; bestScore = score; tie = false; }
                else if (score == bestScore && score > 0) tie = true;
            }
            if (best >= 0 && !tie)
                return best;
            return p.Held.Count == 1 && !strict ? 0 : -1;
        }

        /// <summary>Prompt lines: what the NPC really holds and the actions that move it.</summary>
        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            if (p.Held.Count == 0)
                return;
            sb.Append("Things you really hold that the stranger gave or sold you: ");
            for (int i = 0; i < p.Held.Count; i++)
                sb.Append(i > 0 ? ", " : "").Append(NameOf(p.Held[i])).Append(" (worth ").Append(WorthOf(p.Held[i])).Append(" gold)");
            sb.Append(". Only if YOU want to: give one back with action \"").Append(GiveBack).Append("\" (name it in say), or sell it with action \"")
              .Append(SellItem).Append("\" and gift_gold = your price. Never say you give or sell it without that action.\n");
        }

        public static void Rules(StringBuilder sb)
        {
            sb.Append(", \"").Append(BuyItem).Append("\" (buy an item the player offers to sell you; gift_gold = what you pay from your own purse, name the item in say)");
        }

        // One open offer at a time: the NPC named a price, the deal closes only on the player's yes.
        static string offerKey, offerItem, settledKey;
        static int offerPrice;

        public static void Reset()
        {
            offerKey = offerItem = settledKey = null;
            offerPrice = 0;
        }
        static bool offerNpcBuys;
        static readonly Regex Yes = new Regex(@"\b(yes|yeah|yep|aye|agreed?|deal|done|sold|accept\w*|ok(ay)?|fine|very well|i'?ll take it|take it|go ahead|here\s+(is|are)\s+(your|the)\s+(\d+\s+)?(gold|coins?|septims?))\b", RegexOptions.IgnoreCase);
        static readonly Regex No = new Regex(@"\b(no|nope|never|refuse|not enough|too (low|much|little|high|cheap)|keep it|forget it)\b", RegexOptions.IgnoreCase);

        static string SetOffer(NpcProfile p, string item, int price, bool npcBuys)
        {
            offerKey = p.Key;
            offerItem = item;
            offerPrice = price;
            offerNpcBuys = npcBuys;
            // #region agent log
            Dbg("H10", "offer made", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"item\":" + NpcHandover.Q(item) + ",\"price\":" + price + ",\"npcBuys\":" + NpcHandover.B(npcBuys) + "}");
            // #endregion
            return npcBuys ? "(" + p.Name + " offers " + price + " gold for your " + item + ". To sell it, say: \"yes, deal\" - or name your own price.)"
                           : "(" + p.Name + " asks " + price + " gold for " + item + ". To buy it, say: \"here is your " + price + " gold\".)";
        }

        /// <summary>True while this NPC has an open offer (that turn is trade talk, not a plan).</summary>
        public static bool HasOffer(NpcProfile p)
        {
            return p != null && (offerKey == p.Key || settledKey == p.Key);
        }

        /// <summary>
        /// After the reply, once per player line: a crafted thing the NPC hands over (NpcCraftGive), then the player's
        /// answer to an open offer - yes closes the deal, anything else drops it.
        /// </summary>
        public static string OnSaid(NpcProfile p, string playerLine)
        {
            string made = NpcCraftGive.Settle(p, playerLine);
            string deal = Answer(p, playerLine);
            return made.Length == 0 ? deal : deal.Length == 0 ? made : made + "  " + deal;
        }

        static string Answer(NpcProfile p, string playerLine)
        {
            settledKey = null;
            if (p == null || offerKey != p.Key || string.IsNullOrEmpty(playerLine))
                return "";
            NpcMeaning m = NpcMeaning.Now;
            bool judged = NpcMeaning.Judged;
            bool yes = judged ? m.Answer == "yes" || (!offerNpcBuys && m.TakesGold > 0) : Yes.IsMatch(playerLine) && !No.IsMatch(playerLine);
            string item = offerItem;
            int price = offerPrice;
            bool npcBuys = offerNpcBuys;
            int paid = judged && m.TakesGold > 0 ? m.TakesGold : Offered(playerLine);
            // #region agent log
            Dbg("H47", "held offer judged", "{\"judged\":" + NpcHandover.B(judged) + ",\"answer\":" + NpcHandover.Q(m.Answer) + ",\"takesGold\":" + m.TakesGold +
                ",\"yes\":" + NpcHandover.B(yes) + ",\"paid\":" + paid + "}");
            // #endregion
            // Reason: paying less than asked is not the deal; the offer stays open with the exact sentence to use.
            if (yes && !npcBuys && paid >= 0 && paid < price)
                return "(That is not enough - " + p.Name + " asks " + price + " gold for " + item + ". To buy it, say: \"here is your " + price + " gold\".)";
            offerKey = null;
            // #region agent log
            Dbg("H10", "offer answered", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"line\":" + NpcHandover.Q(playerLine) + ",\"yes\":" + NpcHandover.B(yes) + "}");
            // #endregion
            if (!yes)
                return "";
            settledKey = p.Key;
            if (npcBuys)
            {
                var carried = NpcHandover.FindCarried(item);
                return carried == null ? "(You no longer carry " + item + ".)" : DoBuy(p, carried, price);
            }
            int i = Named(p, item);
            return i < 0 ? "(" + p.Name + " no longer has " + item + ".)" : DoSell(p, i, price);
        }

        /// <summary>Runs a give_back / sell_item / buy_item action. Returns a line for the player, or empty.</summary>
        public static string Apply(NpcProfile p, NpcReply r, string playerLine)
        {
            // Reason: the deal was closed by the player's yes this turn - the AI repeating the action must not trade twice.
            if (settledKey == p.Key && (r.Action == SellItem || r.Action == BuyItem))
                return "";
            switch (r.Action)
            {
                case GiveBack: return Return(p, r, playerLine);
                case SellItem: return Sell(p, r, playerLine);
                case BuyItem: return Buy(p, r, playerLine);
            }
            return "";
        }

        static string Return(NpcProfile p, NpcReply r, string playerLine)
        {
            string gives = NpcMeaning.Now.GivesItem;
            // Reason: when judged, only the held item the AI says the NPC hands back moves - never "the only one" by default.
            int i = NpcMeaning.Judged ? (gives.Length > 0 ? Named(p, gives, true) : -1) : Named(p, (r.Say ?? "") + " " + playerLine);
            // #region agent log
            if (NpcMeaning.Judged)
                Dbg("H47", "give back judged", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"givesItem\":" + NpcHandover.Q(gives) + ",\"index\":" + i + "}");
            // #endregion
            if (NpcMeaning.Judged && i < 0 && gives.Length > 0)
                return "(Nothing changed hands - " + p.Name + " holds no " + gives + " of yours.)";
            // #region agent log
            Dbg("H5", "give back", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"held\":" + p.Held.Count + ",\"index\":" + i + "}");
            // #endregion
            if (i < 0)
                return "";
            var item = Make(p.Held[i]);
            p.Held.RemoveAt(i);
            GameManager.Instance.PlayerEntity.Items.AddItem(item);
            if (NpcMeaning.Judged)
                NpcMeaning.Now.GivesItem = "";
            NpcProfileStore.AddMemory(p, "I gave " + item.LongName + " back to the stranger.");
            return "(" + p.Name + " gives you back " + item.LongName + ".)";
        }

        static string Sell(NpcProfile p, NpcReply r, string playerLine)
        {
            int i = Named(p, (r.Say ?? "") + " " + playerLine);
            NpcMeaning m = NpcMeaning.Now;
            bool judged = NpcMeaning.Judged;
            bool buying = judged ? m.Player == NpcMeaning.Buy || m.Player == NpcMeaning.Pay || m.TakesGold > 0 : Trade.IsMatch(playerLine ?? "");
            // #region agent log
            if (judged)
                Dbg("H47", "sell back judged", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"player\":" + NpcHandover.Q(m.Player) + ",\"takesGold\":" + m.TakesGold + ",\"buying\":" + NpcHandover.B(buying) + "}");
            // #endregion
            if (i < 0 || !buying)
                return "";
            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            int worth = WorthOf(p.Held[i]);
            int price = Mathf.Clamp(r.GiftGold > 0 ? r.GiftGold : worth, Mathf.RoundToInt(worth * SellMin), Mathf.RoundToInt(worth * SellMax));
            // #region agent log
            Dbg("H5", "sell back", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"asked\":" + r.GiftGold + ",\"price\":" + price + ",\"playerGold\":" + pe.GoldPieces + "}");
            // #endregion
            string name = NameOf(p.Held[i]);
            // Reason: when judged, only gold the player really hands over now pays; a sum merely named is an offer to answer.
            int offered = judged ? (m.TakesGold > 0 ? m.TakesGold : -1) : Offered(playerLine);
            if (offered >= 0 && price > offered)
            {
                SetOffer(p, name, price, false);
                return "(" + p.Name + " asks " + price + " gold for " + name + " - you offered " + offered + ". To buy it, say: \"here is your " + price + " gold\".)";
            }
            // Reason: the player named no sum, so the NPC's price is only an offer until the player says yes.
            if (offered < 0)
                return SetOffer(p, name, price, false);
            return DoSell(p, i, price);
        }

        static string DoSell(NpcProfile p, int i, int price)
        {
            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            string name = NameOf(p.Held[i]);
            if (pe.GoldPieces < price)
                return "(" + p.Name + " wants " + price + " gold for " + name + " - you have only " + pe.GoldPieces + ".)";
            var item = Make(p.Held[i]);
            p.Held.RemoveAt(i);
            pe.GoldPieces -= price;
            p.Gold += price;
            pe.Items.AddItem(item);
            NpcProfileStore.AddMemory(p, "I sold " + name + " back to the stranger for " + price + " gold.");
            return "(You buy " + name + " from " + p.Name + " for " + price + " gold.)";
        }

        static string Buy(NpcProfile p, NpcReply r, string playerLine)
        {
            NpcMeaning m = NpcMeaning.Now;
            bool judged = NpcMeaning.Judged;
            bool selling = judged ? m.Player == NpcMeaning.Sell || m.GetsItem.Length > 0 : Trade.IsMatch(playerLine ?? "");
            // #region agent log
            if (judged)
                Dbg("H47", "npc buys judged", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"player\":" + NpcHandover.Q(m.Player) + ",\"getsItem\":" + NpcHandover.Q(m.GetsItem) +
                    ",\"givesGold\":" + m.GivesGold + ",\"selling\":" + NpcHandover.B(selling) + "}");
            // #endregion
            if (!selling)
                return "";
            var item = NpcHandover.FindCarried(judged && m.GetsItem.Length > 0 ? m.GetsItem : playerLine);
            if (item == null)
                return "(" + p.Name + " cannot buy that - you carry no such thing.)";
            int worth = Mathf.Max(1, item.value);
            int asks = judged && m.GivesGold > 0 ? m.GivesGold : r.GiftGold;
            int price = Mathf.Clamp(asks > 0 ? asks : worth / 2, Mathf.Max(1, Mathf.RoundToInt(worth * BuyMin)), Mathf.RoundToInt(worth * BuyMax));
            // #region agent log
            Dbg("H5", "npc buys", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"item\":" + NpcHandover.Q(item.LongName) + ",\"asked\":" + r.GiftGold + ",\"price\":" + price + ",\"npcGold\":" + p.Gold + "}");
            // #endregion
            int asked = Offered(playerLine);
            if (p.Gold < price)
                return "(" + p.Name + " cannot afford " + price + " gold for " + item.LongName + " - they have " + p.Gold + ".)";
            if (asked >= 0 && price < asked)
            {
                SetOffer(p, item.LongName, price, true);
                return "(" + p.Name + " offers " + price + " gold for " + item.LongName + " - you asked " + asked + ". To sell it for " + price + ", say: \"yes, deal\".)";
            }
            if (asked < 0)
                return SetOffer(p, item.LongName, price, true);
            return DoBuy(p, item, price);
        }

        static string DoBuy(NpcProfile p, DaggerfallWorkshop.Game.Items.DaggerfallUnityItem item, int price)
        {
            if (p.Gold < price)
                return "(" + p.Name + " cannot afford " + price + " gold for " + item.LongName + " - they have " + p.Gold + ".)";
            string name = item.LongName;
            var pe = GameManager.Instance.PlayerEntity;
            Take(p, item);
            if (item.stackCount > 1)
                item.stackCount--;
            else
                pe.Items.RemoveItem(item);
            p.Gold -= price;
            pe.GoldPieces += price;
            NpcProfileStore.AddMemory(p, "The stranger really sold me " + name + " for " + price + " gold.");
            return "(You sell " + name + " to " + p.Name + " for " + price + " gold.)";
        }

        /// <summary>Held items offered in the NPC's goods list, priced like their other goods.</summary>
        public static List<DaggerfallWorkshop.Game.Items.DaggerfallUnityItem> Offers(NpcProfile p)
        {
            var list = new List<DaggerfallWorkshop.Game.Items.DaggerfallUnityItem>();
            for (int i = 0; i < p.Held.Count; i++)
            {
                try { list.Add(Make(p.Held[i])); }
                catch (System.Exception ex)
                {
                    // Reason: offer rows map to Held by index, so a broken entry is dropped rather than skipped.
                    Debug.LogWarning("NPC Minds held: " + ex.Message);
                    p.Held.RemoveAt(i--);
                }
            }
            return list;
        }

        /// <summary>The gold sum the player named in their line, or -1 when they named none.</summary>
        public static int Offered(string line)
        {
            Match m = Regex.Match(line ?? "", @"\b(\d{1,6})\b");
            return m.Success ? int.Parse(m.Groups[1].Value) : -1;
        }

        public static void Sold(NpcProfile p, int heldIndex)
        {
            if (heldIndex >= 0 && heldIndex < p.Held.Count)
                p.Held.RemoveAt(heldIndex);
        }

        // #region agent log
        static void Dbg(string hyp, string msg, string data) { NpcHandover.Dbg(hyp, msg, data); }
        // #endregion
    }
}
