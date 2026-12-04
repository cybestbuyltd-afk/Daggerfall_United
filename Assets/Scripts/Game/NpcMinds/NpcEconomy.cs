// NPC Minds - the town's economy, one day at a time. Coin is never made from nothing: the town purse is the market
// and the paymaster. Fishers, farmers and hunters bring in food and sell it to the market; everyone buys their meals
// from it; craftsfolk and shopkeepers are paid by the town's customers out of that purse; the watch and the builders
// are paid by it; everyone pays a little tax into it. Only trade with the outside world moves coin across the walls:
// surplus food is sold away, missing food is bought in - unless something (bandits on the road) stops the wagons.
// Practice makes people better at their trade. Days lived hour by hour near the player are not eaten twice.
using System.Collections.Generic;
using DaggerfallWorkshop.Game;
using UnityEngine;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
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
    public static class NpcEconomy
    {
        public static bool On { get { return NpcMindsConfig.Settings.SocietySim; } }
        // Reason: F-econ-split - Market helpers in NpcEconomyMarket need these numbers.
        public const int MealsPerDay = 2, MinPrice = 2, MaxPrice = 12, ImportCost = 4, WarePrice = 2;
        const int StartPursePer = 40, StartFoodPer = 3, KeepGold = 60;
        public static readonly HashSet<string> Growers = new HashSet<string> { "fisher", "farmer", "hunter" };
        static readonly HashSet<string> Builders = new HashSet<string> { "carpenter", "labourer", "builder", "miner" };
        static readonly HashSet<string> Traders = new HashSet<string> { "merchant", "shop owner", "weaver", "tailor", "smith", "armourer", "jeweller", "alchemist", "herbalist" };

        public static void Setup(TownSim ts, int people)
        {
            if (ts.Purse >= 0)
                return;
            ts.Purse = 100 + StartPursePer * people;
            ts.FoodStock = 10 + StartFoodPer * people;
            NpcSimStore.MarkDirty();
        }

        /// <summary>One day of work, trade, food and tax in the town; then its buildings, council, feasts and comings and goings.</summary>
        public static void Day(TownState t, List<NpcProfile> folk, int day, System.Random rng)
        {
            TownSim ts = NpcSimStore.Town(t.Region, t.Town);
            if (ts.LastDay >= day)
            {
                // Reason: F-starve-rerun / F-day-replay - early-out froze empty farms and Progress=0 funded works.
                bool starve = NpcResources.DoneFarms(ts) > 0 && ts.Farmland <= 0 && ts.FoodStock <= 0;
                bool stuck = NpcPublicWorks.StuckBuilding(ts);
                // Reason: F-granary-fill - done granary stayed 0 while the market held days of meals.
                bool granary = NpcPublicWorks.Has(ts, NpcPublicWorks.Granary) && ts.Granary <= 0 && ts.FoodStock > 20;
                // Reason: F-motion-day - Gothway monument open Day=498 while LastDay=498; Council never ran.
                bool motions = NpcCouncil.NeedsVote(ts, day);
                // Reason: F-wanted-guard - frozen LastDay skipped Security so guard Wanted never cleared.
                bool guardWanted = !string.IsNullOrEmpty(ts.Wanted) && ts.Wanted.StartsWith("guard|");
                // Reason: F-saving-levy - Midtown festival saving with LastDay frozen never dripped.
                bool saving = NeedsSavingDrip(ts);
                if (starve || stuck || granary || motions || guardWanted || saving)
                {
                    NpcPublicWorks.HealTownCost(ts);
                    // Reason: replay one full day so Renew, growers, Building and Work all run under the new rules.
                    ts.LastDay = day - 1;
                }
                else
                {
                    NpcResources.RestockIfStarved(ts, folk, day, rng);
                    NpcPublicWorks.HealTownCost(ts);
                    return;
                }
            }
            ts.LastDay = day;
            // Reason: T8.06 - process residents in key order so the same day is order-stable.
            NpcDeterminism.SortFolk(folk);
            // Reason: T8.07 - huge towns process a capped agent set per day.
            folk = NpcLimits.CapFolk(folk);
            // Reason: T8.01 - time the society day for metrics.
            NpcMetrics.BeginDay();
            Setup(ts, folk.Count);
            NpcResources.Setup(ts, folk.Count);
            NpcResources.Renew(ts, day, rng);
            // #region agent log
            int cs = Coin(ts, folk);
            NpcHandover.Dbg("H139", "coin at day start", "{\"town\":" + NpcHandover.Q(t.Town) + ",\"day\":" + day + ",\"coin\":" + cs + ",\"people\":" + folk.Count + "}");
            // #endregion
            int dayStart = day * 1440, wares = 0;
            foreach (NpcProfile p in folk)
            {
                // Reason: children cannot act, but they still eat - skipping them left a child's hunger frozen on
                // every day the player was away.
                if (p.Occupation == "child" && p.Status == "home")
                {
                    LifeState cl = NpcSimStore.Life(p);
                    if (cl.LastHourMinute < dayStart - 1440)
                    {
                        int h0 = cl.Hunger, ate = 0;
                        // Reason: children still skip EatGoods (MayUse); market/home Eat only.
                        for (int m = 0; m < MealsPerDay; m++)
                            if (Eat(p, cl, ts, false)) ate++;
                        // #region agent log
                        NpcProfile par = NpcHousehold.Parent(p);
                        NpcHandover.Dbg("H178", "child day unseen", "{\"town\":" + NpcHandover.Q(t.Town) + ",\"day\":" + day + ",\"child\":" + NpcHandover.Q(p.Name) + ",\"hunger\":" + h0 + ",\"after\":" + cl.Hunger +
                                        ",\"meals\":" + ate + ",\"parent\":" + NpcHandover.Q(par == null ? "" : par.Name) + ",\"parentGold\":" + (par == null ? -1 : par.Gold) + "}");
                        // #endregion
                    }
                    continue;
                }
                if (!SocietySim.CanAct(p))
                    continue;
                LifeState l = NpcSimStore.Life(p);
                // Reason: F-tool-remote - OT-G2 UseTool (weapon→tools) never ran offscreen; only coin MendTools.
                if (l.Tool < 30)
                    NpcItemUse.UseTool(p);
                Work(p, l, ts, folk.Count, rng);
                // Reason: wares sell to foreign buyers whether or not the purse paid the maker today - counting only paid
                // traders trapped Ripidge (20 idle merchants, purse 0) with no coin coming in to pay anyone.
                if (Traders.Contains(p.Occupation ?? ""))
                    wares += NpcSkills.AtTrade(p, l, 1 + Mathf.Min(2, l.Xp / 30));
                // Reason: a day the player watched hour by hour already had its meals; only unseen days eat here.
                // The day is summed up as it ends, so "watched" means hours were lived since the day before began.
                // Reason: F-eatgoods-remote - DayLife prefers EatGoods; remotes only called market Eat.
                if (l.LastHourMinute < dayStart - 1440)
                    for (int m = 0; m < MealsPerDay; m++)
                        if (!NpcItemUse.EatGoods(p))
                            Eat(p, l, ts, false);
                Tax(p, ts);
                Stock(p, l, ts);
                // Reason: T4.09 - household budget (rent/food reserve/tools/savings) replaces bare Spend.
                NpcBudget.Day(p, l, ts, folk, rng);
                // Reason: T4.12 - seek hire, change trade, or open a stall from skill and coin.
                NpcCareer.Day(p, l, folk, t, rng);
            }
            // Reason: F-farm-topoff - morning Renew is stripped by growers; refill so done farms leave living fields.
            if (NpcResources.DoneFarms(ts) > 0 && ts.Farmland < 10)
                NpcResources.Renew(ts, day, rng);
            // Reason: T4.06 - shop days (takings, hire, wages, owner draw) run here so remote towns get employers too.
            // Reason: F-shop-day — Ambition ranks who draws purse sales first when stock/purse is short.
            List<NpcProfile> shopRank = NpcShopDayPick.Rank(folk);
            for (int si = 0; si < shopRank.Count; si++)
                NpcBusiness.Day(shopRank[si], ts, rng);
            // Reason: T4.07 - lasting deals settle after shops have coin and stock from the day.
            NpcContract.Day(t, ts, folk, day, rng);
            // Reason: T4.08 - goods prices move with stock and demand before the market clears.
            NpcPrices.Day(ts, folk, rng);
            // Reason: T4.10 - spoil over-capacity food before market imports refill it.
            NpcSpoil.Day(ts, folk, rng);
            // Reason: T4.11 - grower→processor→seller beat each day; coin should stay closed-book.
            NpcChain.Day(t, ts, folk, day, rng);
            int c0 = Coin(ts, folk);
            NpcEconomyMarket.Market(t, ts, folk, rng);
            NpcEconomyMarket.Export(t, ts, wares);
            int c1 = Coin(ts, folk);
            NpcProperty.Day(t, ts, folk, day, rng);
            int c2 = Coin(ts, folk);
            NpcCouncil.Day(t, ts, folk, day, rng);
            // Reason: T7.05 - stamp setting and strip motions the local ruler would not allow.
            NpcGovernance.Day(t, ts, folk, day);
            // Reason: T5.07/T5.08 - institutions then court cases advance.
            NpcInstitution.Day(t, ts, folk, day);
            NpcJustice.Day(t, ts, folk, day);
            // Reason: T5.09 - mediate debts/contracts before they escalate.
            NpcDispute.Day(t, ts, folk, day, rng);
            NpcGathering.Day(t, ts, folk, day);
            NpcCollective.Day(t, ts, folk, day, rng);
            // Reason: T5.12 - infrastructure decay, repair work, stalled restarts.
            NpcMaintain.Day(t, ts, folk, day, rng);
            // Reason: T5.15 - history-shaped priorities and local observances.
            NpcCustoms.Day(t, ts, folk, day, rng);
            int c3 = Coin(ts, folk);
            NpcFestivals.Day(t, ts, folk, day);
            // Reason: Living World Festivals - the town's own people keep the calendar's holidays.
            NpcHoliday.Day(t, ts, folk, day);
            NpcTownFair.Day(t, ts, folk, day);
            NpcTownClean.Day(t, ts, folk, day);
            NpcMigration.Day(t, ts, folk, day, rng);
            NpcTrips.Day(t, ts, folk, day, rng);
            // Reason: T6.03 - funded watch or guilds may break a living band on the road.
            NpcThreatGroup.Day(t, ts, folk, day, rng);
            // Reason: T6.04 - unaccepted pleas may be taken by capable locals; causes cancel when ended.
            NpcQuestClaim.Day(t, folk, day, rng);
            // Reason: T6.08 - aid, trade pacts and disputes with neighbouring towns.
            NpcRegionRel.Day(t, ts, day, rng);
            // Reason: T6.09 - patrol coverage, funded rounds, recruit and recovery.
            NpcSecurity.Day(t, ts, folk, day, rng);
            // Reason: T6.10 - temple healing, enchanting, mage-gate transport.
            NpcMagicService.Day(t, ts, folk, day, rng);
            // Reason: T7.01 - leases, rent collection, eviction.
            NpcResidence.Day(t, ts, folk, day, rng);
            // Reason: T7.03 - seized/abandoned roofs resold or let.
            NpcVacant.Day(t, ts, folk, day, rng);
            // Reason: T8.05 - scrub invalid targets, lost jobs, missing parties, unreachable goals.
            NpcRecover.Day(t, ts, folk, day);
            // #region agent log
            NpcHandover.Dbg("H139", "coin by stage", "{\"town\":" + NpcHandover.Q(t.Town) + ",\"day\":" + day + ",\"afterFolk\":" + c0 + ",\"market\":" + (c1 - c0) + ",\"property\":" + (c2 - c1) + ",\"council\":" + (c3 - c2) + ",\"feastMigTrips\":" + (Coin(ts, folk) - c3) + "}");
            // #endregion
            NpcSimStore.MarkDirty();
            // #region agent log
            int gold = 0, idle = 0, hungry = 0;
            foreach (NpcProfile p in folk) { gold += p.Gold; LifeState l = NpcSimStore.Life(p); if (l.IdleDays > 0) idle++; if (l.Hunger >= 70) hungry++; }
            NpcHandover.Dbg("H108", "town day", "{\"town\":" + NpcHandover.Q(t.Town) + ",\"day\":" + day + ",\"people\":" + folk.Count + ",\"purse\":" + ts.Purse +
                            ",\"folkGold\":" + gold + ",\"food\":" + ts.FoodStock + ",\"price\":" + ts.FoodPrice + ",\"idle\":" + idle + ",\"hungry\":" + hungry +
                            ",\"council\":" + ts.Council.Count + ",\"nextElection\":" + ts.NextElectionDay + ",\"motions\":" + ts.Motions.Count +
                            ",\"projects\":" + ts.Projects.Count + ",\"loans\":" + ts.Loans.Count + ",\"history\":" + ts.History.Count + ",\"blocked\":" + NpcHandover.B(NpcProperty.RoadBlocked(ts)) +
                            ",\"farm\":" + ts.Farmland + ",\"fish\":" + ts.Fish + "}");
            // #endregion
            NpcMetrics.EndDay(t, ts, folk, day);
            // Reason: T4.01 - closed-book transfer net must stay 0; boundary lines are logged separately (H195).
            int closed, boundary;
            NpcLedger.AuditTown(t.Region, t.Town, out closed, out boundary);
        }

        /// <summary>A day at their trade: what it makes and who really pays for it.</summary>
        static void Work(NpcProfile p, LifeState l, TownSim ts, int people, System.Random rng)
        {
            // Reason: T5.04 - active injury yields nothing; lasting hurt halves pay and produce.
            float hurt = NpcAilment.WorkFactor(p);
            if (hurt <= 0f)
                return;
            string job = p.Occupation ?? "";
            int skill = 1 + Mathf.Min(2, l.Xp / 30);
            int paid = 0;
            if (Growers.Contains(job))
            {
                // Reason: T4.02 - food yield comes from farmland/fish pools, not thin air.
                int made = NpcSkills.AtTrade(p, l, NpcResources.HarvestFood(ts, job, skill, l, p, rng));
                int keep = Mathf.Min(made, Mathf.Max(0, 4 - l.Food));
                l.Food += keep;
                int sold = made - keep;
                paid = FromPurse(ts, sold * Mathf.Max(1, ts.FoodPrice - 1));
                ts.FoodStock += sold;
            }
            else if (Builders.Contains(job))
            {
                // Reason: project Funds already buy materials; empty timber pools must not freeze builds at 0%.
                NpcResources.Gather(ts, job, skill, l, p);
                NpcProperty.Work(p, l, ts, out paid);
            }
            else if (job == "herbalist")
            {
                if (NpcResources.Gather(ts, job, skill, l, p) && p.Goods.Count < 8)
                    p.Goods.Add("plant");
                paid = FromPurse(ts, 3 * skill);
            }
            else if (job == "guard")
                paid = FromPurse(ts, 8 + (ts.GuardFund > 0 ? 2 : 0));
            else if (job != "child" && job != "adventurer" && job != "thief")
            {
                // Reason: T4.06 - shop owners draw from the till; hired staff are paid by their employer. The purse
                // is no longer "the customers" for those people.
                if (p.HasShop || NpcBusiness.Employed(p))
                    paid = 0;
                else
                {
                    // Reason: unaffiliated trades still share the purse - a poor town cannot keep every trade busy.
                    int want = DayWage(job) * skill + MealsPerDay * ts.FoodPrice;
                    int share = Mathf.Max(1, ts.Purse / Mathf.Max(1, people));
                    // Reason: a worker who cannot buy today's meals is paid at least for them - that coin comes straight
                    // back to the purse at the market. Workers with savings keep the smaller share.
                    if (p.Gold < MealsPerDay * ts.FoodPrice)
                        share = Mathf.Max(share, MealsPerDay * ts.FoodPrice);
                    paid = FromPurse(ts, Mathf.Min(want, share));
                    // #region agent log
                    if (rng.Next(25) == 0)
                        NpcHandover.Dbg("H125", "wage", "{\"job\":" + NpcHandover.Q(job) + ",\"paid\":" + paid + ",\"meals\":" + (MealsPerDay * ts.FoodPrice) + ",\"purse\":" + ts.Purse + ",\"gold\":" + (p.Gold + paid) + "}");
                    // #endregion
                }
            }
            // Reason: lasting hurt halves take-home; refund the unused purse debit so the books stay closed.
            if (hurt < 1f && paid > 0)
            {
                int cut = paid - Mathf.Max(1, Mathf.RoundToInt(paid * hurt));
                paid -= cut;
                ts.Purse += cut;
            }
            if (paid > 0)
            {
                // Reason: FromPurse already took coin; credit the worker and log a closed purse→person transfer (T4.01).
                p.Gold += paid;
                int wid = NpcLedger.Record("transfer", "completed", "", "town purse", p.Region, p.Town,
                                          "wage", "paid " + paid + " gold to " + p.Name, 0);
                NpcLedger.SetTarget(wid, p);
                l.Xp++; NpcSkills.Practice(p, l);
                l.WorkDays++;
                l.IdleDays = 0;
            }
            else if (p.HasShop || NpcBusiness.Employed(p))
            {
                // Reason: T4.06 - till/employer pays after this; still counts as a work day so idle does not rise.
                if (hurt >= 0.5f)
                {
                    l.Xp++; NpcSkills.Practice(p, l);
                    l.WorkDays++;
                    l.IdleDays = 0;
                }
            }
            else if (job != "child" && job != "adventurer" && job != "thief")
            {
                l.IdleDays++; NpcSkills.Failed(p, l);
                l.WorkDays = 0;
                if (l.IdleDays == 5)
                    NpcProfileStore.AddMemory(p, "Nobody in " + p.Town + " has paid me for work in days. Coin is short.");
            }
        }

        /// <summary>Agreed daily wage for a trade (used by employers and the unaffiliated purse share).</summary>
        public static int DayWage(string job)
        {
            switch (job)
            {
                case "banker": case "courtier": case "jeweller": return 12;
                case "merchant": case "smith": case "alchemist": case "innkeeper": return 9;
                case "priest": case "scholar": case "guild member": case "healer": return 7;
                default: return 5;
            }
        }

        /// <summary>T2.05 test: force one hungry adult to buy a meal; seller gold must rise.</summary>
        public static string TestFoodSale()
        {
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            TownSim ts = NpcSimStore.Town(gps.CurrentRegionName, gps.CurrentLocation.Name);
            List<NpcProfile> folk = NpcProfileStore.AllInTown(gps.CurrentRegionName, gps.CurrentLocation.Name);
            NpcProfile buyer = folk.Find(x => SocietySim.CanAct(x) && x.Occupation != "child" && x.Occupation != "merchant" &&
                                              x.Gold >= ts.FoodPrice && NpcSimStore.Life(x).Food == 0);
            if (buyer == null)
                buyer = folk.Find(x => SocietySim.CanAct(x) && x.Occupation != "child" && x.Gold >= ts.FoodPrice);
            if (buyer == null)
                return "no buyer";
            if (ts.FoodStock <= 0)
                ts.FoodStock = 5;
            LifeState l = NpcSimStore.Life(buyer);
            l.Food = 0;
            NpcProfile seller = MarketSeller(buyer);
            int before = seller != null ? seller.Gold : -1;
            bool ate = Eat(buyer, l, ts, true);
            int after = seller != null ? seller.Gold : -1;
            NpcSimStore.Save();
            return buyer.Name + " ate=" + ate + " seller=" + (seller == null ? "none" : seller.Name) +
                   " gold " + before + "->" + after + " price=" + ts.FoodPrice;
        }

        /// <summary>One meal: from their own larder, else bought at the market; true when they ate.</summary>
        public static bool Eat(NpcProfile p, LifeState l, TownSim ts, bool now)
        {
            if (p.Occupation == "child" && l.Food == 0 && p.Gold < ts.FoodPrice && NpcHousehold.FeedChild(p, l, ts, now))
                return true;
            if (l.Food > 0)
            {
                l.Food--;
                l.Hunger = Mathf.Max(0, l.Hunger - 45);
                if (now) Doing(l, "eating at home", "it was time to eat");
                return true;
            }
            if (ts.FoodStock > 0 && p.Gold >= ts.FoodPrice)
            {
                ts.FoodStock--;
                // Reason: T2.05 - meals are bought from a market seller, not dumped into the town purse.
                PaySeller(p, ts, ts.FoodPrice, "bought a meal at the market");
                l.Hunger = Mathf.Max(0, l.Hunger - 45);
                if (now) Doing(l, "buying a meal at the market", "they were hungry and had no food at home");
                return true;
            }
            l.Hunger = Mathf.Min(100, l.Hunger + 20);
            if (now) Doing(l, "going hungry", ts.FoodStock == 0 ? "the market has no food" : "they have no coin for food");
            if (l.Hunger >= 90 && now)
                NpcFeelings.Feel(p, 0, 3, 3, 4, 0, ts.FoodStock == 0 ? "there is no food in town" : "I cannot afford to eat");
            return false;
        }

        static void Tax(NpcProfile p, TownSim ts)
        {
            int tax = Mathf.Max(0, (p.Gold - 20) * ts.TaxPercent / 100 / 7);
            if (tax > 0)
                NpcLedger.ToPurse(p, ts, tax, "weekly tax");
        }

        /// <summary>Anyone with coin keeps a couple of meals at home.</summary>
        static void Stock(NpcProfile p, LifeState l, TownSim ts)
        {
            while (l.Food < 2 && ts.FoodStock > 2 && p.Gold >= ts.FoodPrice + 5)
            {
                l.Food++;
                ts.FoodStock--;
                PaySeller(p, ts, ts.FoodPrice, "stocked food from the market");
            }
        }

        /// <summary>F-claim-act: believer stocks home meals from the market when coin and stock allow.</summary>
        public static bool TryStockFood(NpcProfile p)
        {
            if (p == null || !On)
                return false;
            LifeState l = NpcSimStore.Life(p);
            TownSim ts = NpcSimStore.Town(p.Region, p.Town);
            if (l == null || ts == null)
                return false;
            int before = l.Food;
            Stock(p, l, ts);
            return l.Food > before;
        }

        /// <summary>F-feed-seller: take one market meal for a buyer (stock + coin to MarketSeller).</summary>
        public static bool BuyMarketMeal(NpcProfile buyer, TownSim ts, string why)
        {
            if (buyer == null || ts == null || ts.FoodStock <= 0 || buyer.Gold < ts.FoodPrice)
                return false;
            ts.FoodStock--;
            PaySeller(buyer, ts, ts.FoodPrice, why);
            return true;
        }

        /// <summary>Pays a living market seller (merchant/cook/innkeeper); purse only if nobody can sell.</summary>
        static void PaySeller(NpcProfile buyer, TownSim ts, int price, string why)
        {
            NpcProfile seller = MarketSeller(buyer);
            if (seller != null)
            {
                int before = seller.Gold;
                NpcLedger.Transfer(buyer, seller, price, why);
                // #region agent log
                NpcHandover.Dbg("H192", "food sale", "{\"buyer\":" + NpcHandover.Q(buyer.Name) + ",\"seller\":" + NpcHandover.Q(seller.Name) +
                                ",\"price\":" + price + ",\"sellerGold\":" + seller.Gold + ",\"was\":" + before + "}");
                // #endregion
                return;
            }
            NpcLedger.ToPurse(buyer, ts, price, why + " (no seller)");
        }

        /// <summary>Trusted market keeper: WillBuy + BallotLean among merchants/cooks/innkeepers.</summary>
        static NpcProfile MarketSeller(NpcProfile buyer)
        {
            // Reason: F-market-seller — job+hash alone ignored trust; warm merchants get the custom.
            if (buyer == null)
                return null;
            return NpcMarketPick.Among(buyer, NpcProfileStore.AllInTown(buyer.Region, buyer.Town), null);
        }

        /// <summary>Savings above what they keep go on clothes, tools and drink - to trusted tradesfolk when any sell.
        /// Stingy, ambitious people save more; generous ones spend more.</summary>
        static void Spend(NpcProfile p, LifeState l, TownSim ts)
        {
            int keep = KeepGold + (l.Ambition - 50) + (50 - l.Generosity) / 2;
            int over = p.Gold - Mathf.Max(20, keep);
            if (over <= 0)
                return;
            int spent = Mathf.Min(40, Mathf.Max(1, over / 8));
            // Reason: F-spend-seller — purse dump skipped MarketSeller; surplus should pay a real seller.
            NpcProfile seller = MarketSeller(p);
            if (seller != null)
            {
                NpcLedger.Transfer(p, seller, spent, "spent on clothes, tools and drink");
                return;
            }
            p.Gold -= spent;
            ts.Purse += spent;
        }

        /// <summary>F-spend-seller: run one Spend for heal (returns gold left the buyer).</summary>
        public static int SpendSurplus(NpcProfile p, LifeState l, TownSim ts)
        {
            if (p == null || l == null || ts == null)
                return 0;
            int before = p.Gold;
            Spend(p, l, ts);
            return before - p.Gold;
        }

        // #region agent log
        static int Coin(TownSim ts, List<NpcProfile> folk) { int g = ts.Purse; foreach (NpcProfile x in folk) g += x.Gold; return g; }
        // #endregion

        /// <summary>Gold out of the town purse, never more than it holds.</summary>
        public static int FromPurse(TownSim ts, int amount)
        {
            int paid = Mathf.Clamp(amount, 0, Mathf.Max(0, ts.Purse));
            ts.Purse -= paid;
            return paid;
        }

        /// <summary>Gold the town purse pays a resident (work the old life simulation paid from nothing).</summary>
        public static int Pay(string region, string town, int amount)
        {
            if (!On)
                return amount;
            return FromPurse(NpcSimStore.Town(region, town), amount);
        }

        public static bool Tempted(NpcProfile p) { return NpcHonesty.Tempted(p); }
        public static void Doing(LifeState l, string what, string why) { NpcHonesty.Doing(l, what, why); }

        /// <summary>F-saving-levy: unfinished saving motions need Day so SaveFor can drip (and levy).</summary>
        public static bool NeedsSavingDrip(TownSim ts)
        {
            if (ts == null || ts.Motions == null)
                return false;
            foreach (CouncilMotion m in ts.Motions)
                if (m != null && m.Status == "saving" && m.Saved < m.Cost)
                    return true;
            return false;
        }
    }
}
