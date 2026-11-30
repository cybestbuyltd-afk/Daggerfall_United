// NPC Minds - households: a child has no larder or coin of their own, so a parent at home feeds them - from the
// parent's own food, else a meal bought at the market with the parent's coin. Every meal is really taken from
// someone; when no parent can pay, the child goes hungry (and the town dole may feed them).
using UnityEngine;

namespace NpcMinds
{
    public static class NpcHousehold
    {
        const int MealFill = 45;

        /// <summary>Warmest parent in this town who is at home, or null.</summary>
        public static NpcProfile Parent(NpcProfile child)
        {
            // Reason: F-parent-pick — first family-at-home ignored warmth; Among picks by BallotLean.
            if (child == null)
                return null;
            return NpcParentPick.Among(child, NpcProfileStore.AllInTown(child.Region, child.Town), null);
        }

        /// <summary>One meal for a child from a parent; true when they ate.</summary>
        public static bool FeedChild(NpcProfile child, LifeState l, TownSim ts, bool now)
        {
            NpcProfile parent = Parent(child);
            if (parent == null)
                return false;
            LifeState pl = NpcSimStore.Life(parent);
            string first = parent.Name.Split(' ')[0];
            if (pl.Food > 0)
            {
                pl.Food--;
                l.Hunger = Mathf.Max(0, l.Hunger - MealFill);
                if (now) NpcEconomy.Doing(l, "eating at home", first + " fed them from the larder");
                return true;
            }
            // Reason: F-feed-seller — purse dump skipped MarketSeller; child meals must pay a real seller.
            if (NpcEconomy.BuyMarketMeal(parent, ts, first + " bought a meal for their child"))
            {
                l.Hunger = Mathf.Max(0, l.Hunger - MealFill);
                if (now) NpcEconomy.Doing(l, "eating at home", first + " bought them a meal at the market");
                return true;
            }
            return false;
        }
    }
}
