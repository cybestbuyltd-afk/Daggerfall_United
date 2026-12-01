// NPC Minds - selling is a skill (D21, L10). Whoever keeps a stall sells every day: a merchant practises their trade
// at it, a smith or a cook who keeps one learns selling beside their craft. The better they sell, the more the day's
// customers leave in the till - but never more than the customers have. And a practised shopkeeper gives less away
// when the player bargains, and selling to the player is practice too.
using UnityEngine;

namespace NpcMinds
{
    public static class NpcSkillStall
    {
        public const string Keeping = "Keeping a stall", Counter = "Selling over the counter";
        // Reason: below ~0.9 a haggled buy undercuts the game's own sell price - buying and reselling would print gold.
        public const float MinBargain = 0.9f;
        const float FloorPerLevel = 0.0007f;        // a master seller: 0.97 of the price, at the least
        const int TakingsEdge = 4, PlayerSalesPerDay = 24;

        /// <summary>What the day's customers leave at this stall: the plain takings, moved by how well the owner sells
        /// (-1 for a plain hand .. +4 for a master).</summary>
        public static int Takings(NpcProfile owner, int plain, int purse)
        {
            if (!NpcEconomy.On || owner == null || plain <= 0)
                return plain;
            int edge = NpcSkillBook.Edge(NpcSkills.Level(owner, "trade"), TakingsEdge);
            // Reason: the customers have only what the purse holds - a good seller never turns a paid day into an
            // unpaid one by asking for more than there is.
            if (edge > 0)
                edge = Mathf.Clamp(purse - plain, 0, edge);
            return Mathf.Max(1, plain + edge);
        }

        /// <summary>A day at the stall is over (NpcBusiness.Day): sold tells whether the customers could pay.</summary>
        public static void Day(NpcProfile owner, bool sold)
        {
            if (!NpcEconomy.On || owner == null || !SocietySim.CanAct(owner))
                return;
            LifeState l = NpcSimStore.Life(owner);
            LearnedSkill trade = NpcSkills.Trade(owner, l);
            // Reason: a merchant's day at the stall is already a day at their trade (NpcEconomy.Work practises it);
            // counting it here too would teach them twice as fast as anybody else.
            if (trade != null && trade.Domain == "trade")
                return;
            string shop = string.IsNullOrEmpty(owner.ShopName) ? "their stall" : owner.ShopName;
            // Reason: a day nobody could pay is a use that came to nothing - they think it over later (NpcSkillThink).
            LearnedSkill s = NpcSkills.Did(owner, "trade", Keeping, "selling at " + shop, sold ? 5 : 0, sold);
            // #region agent log
            if (s != null && s.Uses == 1)
                NpcHandover.Dbg("H273", "began selling", "{\"npc\":" + NpcHandover.Q(owner.Name) + ",\"skill\":" + NpcHandover.Q(s.Name) + ",\"shop\":" + NpcHandover.Q(shop) + "}");
            // #endregion
        }

        /// <summary>The least part of the asked price this seller lets a thing go for when the player bargains.</summary>
        public static float Floor(NpcProfile seller)
        {
            if (!NpcEconomy.On || seller == null)
                return MinBargain;
            return MinBargain + Mathf.Clamp(NpcSkills.Level(seller, "trade"), 0, 100) * FloorPerLevel;
        }

        /// <summary>The lowest price (whole gold) this seller takes for a thing they ask this much for.</summary>
        public static int Lowest(NpcProfile seller, int asked)
        {
            return Mathf.Max(1, Mathf.RoundToInt(asked * Floor(seller)));
        }

        /// <summary>The player really bought a thing from them for gold (NpcShop.Complete): practice at selling.</summary>
        public static void SoldTo(NpcProfile seller, int price, int asked)
        {
            if (!NpcEconomy.On || seller == null || price <= 0 || seller.Occupation == "child")
                return;
            // Reason: a long day of small sales is still one day - the practice from the player's custom is capped.
            int points = NpcDailyCap.Take(seller, "sellskill", price > asked ? 8 : 6, PlayerSalesPerDay, true);
            if (points > 0)
                NpcSkills.Did(seller, "trade", Counter, "selling to " + NpcProfileStore.PlayerName(), points, true);
        }
    }
}
