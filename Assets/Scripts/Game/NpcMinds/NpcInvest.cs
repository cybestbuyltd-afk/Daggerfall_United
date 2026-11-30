// NPC Minds - investing. Offer a merchant, smith or stall owner gold for a share of their business: with enough
// they open a stall, then each week business pays the player a cut (collected when talking to them) - or goes bust.
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public class Stake
    {
        public string Key = "";
        public string Name = "";
        public int Amount;
        public int Owed;
        public int LastPayDay = -1;
        public bool Lost;
    }

    public static class NpcInvest
    {
        public const string Invest = "invest";
        const int MinStake = 50, OpenShopStake = 150, Week = 7;

        static readonly string[] Traders = { "merchant", "smith", "alchemist", "tailor", "jeweller", "innkeeper", "cook", "weaver", "herbalist", "farmer" };

        static List<Stake> Stakes
        {
            get
            {
                WorldState w = NpcWorldStore.World;
                if (w.Stakes == null) w.Stakes = new List<Stake>();
                return w.Stakes;
            }
        }

        static Stake Of(NpcProfile p)
        {
            return Stakes.Find(s => s.Key == p.Key && !s.Lost);
        }

        static bool Trades(NpcProfile p)
        {
            return p.HasShop || System.Array.IndexOf(Traders, p.Occupation) >= 0;
        }

        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            if (!Trades(p) || p.Status == "dead")
                return;
            Stake s = Of(p);
            if (s != null)
                sb.Append("\nThe stranger owns a share of your business (they invested ").Append(s.Amount).Append(" gold). You treat them as a partner.");
            sb.Append("\nIf the stranger offers to invest gold in your business and you accept, use action \"").Append(Invest)
              .Append("\" with gift_gold = the amount they give (at least ").Append(MinStake).Append(").");
        }

        /// <summary>Takes the player's investment, and hands over any share that is owed. Returns a line, or "".</summary>
        public static string OnReply(NpcProfile p, NpcReply r, string playerLine)
        {
            string extra = "";
            Stake s = Of(p);
            if (s != null && s.Owed > 0)
            {
                GameManager.Instance.PlayerEntity.GoldPieces += s.Owed;
                extra = "(" + p.Name + " hands you your share of the business: " + s.Owed + " gold.)";
                s.Owed = 0;
            }
            if (r.Action != Invest)
                return extra;
            r.Action = "none";
            var pe = GameManager.Instance.PlayerEntity;
            int agreed = NpcSkillCheck.AgreedGold(p, playerLine, r.GiftGold);
            if (agreed <= 0)
                return Join(extra, "(Say how much gold you want to invest.)");
            int amount = Mathf.Min(Mathf.Max(MinStake, agreed), pe.GoldPieces);
            if (amount < MinStake || !Trades(p))
                return Join(extra, "(You do not have enough gold to invest.)");
            pe.GoldPieces -= amount;
            // Reason: player gold is outside the town books - boundary in to the partner (D10 / T4.01).
            NpcLedger.BoundaryGain(p, amount, "the stranger", "business investment");
            if (s == null)
            {
                s = new Stake { Key = p.Key, Name = p.Name, LastPayDay = NpcProfileStore.CurrentDay() };
                Stakes.Add(s);
            }
            s.Amount += amount;
            p.Disposition = Mathf.Clamp(p.Disposition + 6, -100, 100);
            NpcProfileStore.AddMemory(p, "The stranger invested " + amount + " gold in my business. I must not let them down.");
            if (!p.HasShop && s.Amount >= OpenShopStake)
            {
                p.HasShop = true;
                p.ShopName = p.Name + "'s stall";
                if (p.Goods.Count < 3) p.Goods.Add(p.Occupation == "smith" ? "weapon" : "potion");
                NpcWorldStore.AddEvent(NpcWorldStore.Town(p.Region, p.Town), "With the stranger's gold, " + p.Name + " opened " + p.ShopName + ".");
                extra = Join(extra, "(With your gold, " + p.Name + " opens " + p.ShopName + ".)");
            }
            if (pe.Notebook != null)
                NpcNotes.Add("Investment", p.Name + ", " + p.Town, "You invested " + amount + " gold in " + p.Name + "'s business (your stake is now " + s.Amount + " gold). Talk to them each week to collect your share.");
            return Join(extra, "(You invest " + amount + " gold in " + p.Name + "'s business. Shares are paid weekly.)");
        }

        /// <summary>Weekly: each stake earns 3-15% (more for a skilled trader with a shop), or the business fails.</summary>
        public static void Daily(int today)
        {
            foreach (Stake s in Stakes)
            {
                if (s.Lost || today - s.LastPayDay < Week)
                    continue;
                // Reason: every week that passed counts (resting or travelling for a month is four weeks of trade, not one).
                int weeks = Mathf.Min(12, (today - s.LastPayDay) / Week);
                s.LastPayDay += weeks * Week;
                NpcProfile p = NpcProfileStore.FindByKey(s.Key);
                bool failed = p == null || p.Status == "dead" || p.Status == "exiled";
                for (int w = 0; w < weeks && !failed; w++)
                {
                    if (UnityEngine.Random.value < 0.04f)
                    {
                        failed = true;
                        break;
                    }
                    float rate = UnityEngine.Random.Range(0.03f, 0.10f) + (p.HasShop ? 0.03f : 0f) + p.Skill / 2000f;
                    if (NpcCrisis.PriceFactor(p) > 1f) rate *= 0.3f;
                    s.Owed += Mathf.Max(1, Mathf.RoundToInt(s.Amount * rate));
                }
                if (failed)
                {
                    s.Lost = true;
                    string why = p == null || p.Status == "dead" ? s.Name + " is gone" : s.Name + "'s business went bust";
                    // Reason: the stake leaves the town books when a business fails - named boundary sink.
                    if (p != null && s.Amount > 0)
                        NpcLedger.BoundarySpend(p, Mathf.Min(p.Gold, s.Amount), "failed investment", why);
                    NpcHud.Say("Bad news: " + why + " - your " + s.Amount + " gold investment is lost.", 6f);
                    continue;
                }
                NpcHud.Say(s.Name + "'s business did well: " + s.Owed + " gold waits for you in " + p.Town + ".", 5f);
            }
        }

        static string Join(string a, string b)
        {
            return a.Length == 0 ? b : b.Length == 0 ? a : a + " " + b;
        }
    }
}
