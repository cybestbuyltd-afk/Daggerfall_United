// NPC Minds - trips with a planned return. People who came from another town go back now and then to see their
// family there; traders take their goods to a real town nearby and come home with coin from outside. Every trip has a
// destination, a day they are due back and a risk on the road: a trader robbed on the way loses part of the load and
// goes elsewhere next time. Towns where food is dear draw a visiting merchant with a wagon of food from a real town;
// they sell to the market for a few days and then go home as themselves (never left standing in the square).
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Utility;

namespace NpcMinds
{
    public static class NpcTrips
    {
        public const string Visiting = "visiting";
        const int FamilyChance = 3, TradeChance = 6, RobPercent = 8, SellEach = 8, MaxSold = 4;
        const int WagonFood = 30, MerchantDays = 3, MerchantChance = 25, DearFood = 6;

        /// <summary>Town day: someone may set off on a trip, and a visiting merchant sells or heads home.</summary>
        public static void Day(TownState t, TownSim ts, List<NpcProfile> folk, int day, System.Random rng)
        {
            Merchants(t, ts, folk, day, rng);
            // Reason: F-trip-family — foreach Leave took the first Origin roll; Among picks Loyalty+homesick.
            NpcProfile visitor = NpcTripFamilyPick.Among(folk, day);
            if (visitor != null)
            {
                LifeState vl = NpcSimStore.Life(visitor);
                int chance = FamilyChance * (1 + vl.Loyalty / 50);
                if (rng.Next(100) < chance)
                {
                    NpcWorldMap.Town home = Find(visitor.Origin, t);
                    if (home != null && Leave(visitor, vl, t, "family", home,
                            Mathf.Clamp(home.Distance / 3, 1, 6) * 2 + 2,
                            "to see their family in " + visitor.Origin, day))
                        return;
                }
            }
            // Reason: F-trip-trader — foreach Leave took the first trader; Among picks Ambition+goods.
            if (rng.Next(100) >= TradeChance)
                return;
            NpcProfile trader = NpcTripTraderPick.Among(folk);
            if (trader == null)
                return;
            LifeState tl = NpcSimStore.Life(trader);
            List<NpcWorldMap.Town> near = NpcWorldMap.Near(t.Region, t.Town, 4);
            near.RemoveAll(x => x.Name == tl.AvoidTown);
            if (near.Count == 0)
                return;
            // Reason: learned trip towns draw them back; AvoidTown keeps them off robbed roads.
            NpcKnowHow.SeedTrade(trader, tl);
            NpcWorldMap.Town to = NpcKnowHow.PickTown(tl, "trade", near, rng);
            if (to == null)
                return;
            tl.TripGoods = Mathf.Min(MaxSold, trader.Goods.Count);
            int days = Mathf.Clamp(to.Distance / 3, 1, 5) * 2 + 1;
            NpcProfile guard = NpcKnowHow.HireGuard(trader, tl, folk);
            if (!Leave(trader, tl, t, "trade", to, days, "to sell their wares in " + to.Name, day))
                return;
            if (guard != null)
            {
                tl.Escort = guard.Key;
                Leave(guard, NpcSimStore.Life(guard), t, "escort", to, days, "to guard " + trader.Name + "'s wares on the road", day);
            }
            JoinCaravan(trader, tl, t, to, days, folk, day);
        }

        /// <summary>Traders who want company on the road to the same town set off with the leader, as one caravan.</summary>
        static void JoinCaravan(NpcProfile lead, LifeState ll, TownState t, NpcWorldMap.Town to, int days, List<NpcProfile> folk, int day)
        {
            List<NpcProfile> joined = NpcKnowHow.Caravan(lead, to.Name, folk, Trader);
            if (joined.Count == 0)
                return;
            var names = new List<string>();
            foreach (NpcProfile o in joined)
            {
                LifeState lo = NpcSimStore.Life(o);
                lo.TripGoods = Mathf.Min(MaxSold, o.Goods.Count);
                Leave(o, lo, t, "trade", to, days, "with " + lead.Name + "'s wagon to sell their wares in " + to.Name, day);
                lo.Caravan = joined.Count;
                names.Add(o.Name);
            }
            ll.Caravan = joined.Count;
            NpcProfileStore.AddMemory(lead, string.Join(" and ", names.ToArray()) + " came along with me to " + to.Name + " - it is safer on the road together.");
            NpcWorldStore.Record(t, lead.Name + " set off for " + to.Name + " in a caravan with " + string.Join(" and ", names.ToArray()) + ".");
            // #region agent log
            NpcHandover.Dbg("H135", "caravan", "{\"lead\":" + NpcHandover.Q(lead.Name) + ",\"to\":" + NpcHandover.Q(to.Name) + ",\"joined\":" + NpcHandover.Q(string.Join(";", names.ToArray())) + "}");
            // #endregion
        }

        static bool Trader(NpcProfile p)
        {
            string j = p.Occupation ?? "";
            // Reason: SocietySim / NpcEconomy name the job "fisher"; the old "fisherman" check never matched anyone.
            return j == "merchant" || j == "herbalist" || j == "weaver" || j == "smith" || j == "farmer" || j == "fisher";
        }

        /// <summary>T1.24 test: a fisher with goods sets off on a trade trip (same path as the daily roll).</summary>
        public static string TestFisherTrade()
        {
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            TownState t = NpcWorldStore.Town(gps.CurrentRegionName, gps.CurrentLocation.Name);
            List<NpcProfile> folk = NpcProfileStore.AllInTown(t.Region, t.Town);
            NpcProfile p = folk.Find(x => x.Occupation == "fisher" && SocietySim.CanAct(x) && !x.Protected &&
                                         x.Goods.Count >= 3 && string.IsNullOrEmpty(NpcSimStore.Life(x).TripKind));
            if (p == null)
                return "no free fisher with goods";
            List<NpcWorldMap.Town> near = NpcWorldMap.Near(t.Region, t.Town, 4);
            if (near.Count == 0)
                return p.Name + ": no nearby town";
            LifeState l = NpcSimStore.Life(p);
            NpcWorldMap.Town to = near[0];
            l.TripGoods = Mathf.Min(MaxSold, p.Goods.Count);
            int days = Mathf.Clamp(to.Distance / 3, 1, 5) * 2 + 1;
            if (!Leave(p, l, t, "trade", to, days, "to sell their wares in " + to.Name, NpcProfileStore.CurrentDay()))
                return p.Name + " could not leave";
            NpcProfileStore.MarkDirty();
            NpcWorldStore.MarkDirty();
            return p.Name + " (fisher) set off for " + to.Name + " with " + l.TripGoods + " goods";
        }

        /// <summary>The real town an origin names ("Ashford", "Ashford (in Wayrest)" or "Ashford in Wayrest"),
        /// with its distance from here; null if it is not a real town.</summary>
        static NpcWorldMap.Town Find(string label, TownState here)
        {
            string name = label;
            int cut = name.IndexOf(" (in ");
            if (cut < 0) cut = name.IndexOf(" in ");
            if (cut > 0) name = name.Substring(0, cut);
            foreach (NpcWorldMap.Town x in NpcWorldMap.Near(here.Region, here.Town, 400, 400))
                if (x.Name == name)
                    return x;
            return null;
        }

        /// <summary>T6.10 - one-day mage-gate to a neighbour (TripKind magic).</summary>
        public static bool StartMagic(NpcProfile p, TownState t, NpcWorldMap.Town to, int day)
        {
            if (p == null || t == null || to == null || p.Status != "home")
                return false;
            return Leave(p, NpcSimStore.Life(p), t, "magic", to, 1, "by a mage's gate", day);
        }

        static bool Leave(NpcProfile p, LifeState l, TownState t, string kind, NpcWorldMap.Town to, int days, string why, int day)
        {
            string label = NpcWorldMap.Label(to, t.Region);
            p.Status = Visiting;
            p.AwayPlace = to.Name;
            l.TripKind = kind;
            l.TripTown = to.Name;
            l.TripRegion = to.Region;
            l.TripBackDay = day + days;
            NpcEconomy.Doing(l, (kind == "trade" ? "on a trading trip to " : kind == "escort" ? "guarding a trader on the road to " :
                                 kind == "magic" ? "travelling by mage-gate to " : "visiting family in ") + label, why);
            // Reason: "why" is written for the town ("to sell their wares"); in their own memory it is "my".
            NpcProfileStore.AddMemory(p, "I set off for " + label + " " + why.Replace("their ", "my ") + "; I mean to be back in " + days + " days.");
            NpcWorldStore.AddEvent(t, p.Name + " set off for " + label + " " + why + ", due back in " + days + " days.");
            NpcSimStore.MarkDirty();
            // #region agent log
            NpcHandover.Dbg("H117", "trip out", "{\"who\":" + NpcHandover.Q(p.Name) + ",\"kind\":" + NpcHandover.Q(kind) + ",\"to\":" + NpcHandover.Q(label) + ",\"days\":" + days + ",\"goods\":" + l.TripGoods + "}");
            // #endregion
            return true;
        }

        /// <summary>Every game day, for all towns: those due back come home (whether or not their town is lived today).</summary>
        public static void Daily()
        {
            if (!NpcEconomy.On)
                return;
            int day = NpcProfileStore.CurrentDay();
            foreach (NpcProfile p in NpcProfileStore.All().ToArray())
            {
                if (p.Status != Visiting)
                    continue;
                LifeState l = NpcSimStore.Life(p);
                if (l.TripBackDay < 0 || day < l.TripBackDay)
                    continue;
                // Reason: a guard comes home with the trader they walk with - the trader's return decides how it went.
                if (l.TripKind == "escort" && NpcProfileStore.All().Exists(o => o.Status == Visiting && NpcSimStore.Life(o).Escort == p.Key))
                    continue;
                Return(p, l, day);
            }
        }

        /// <summary>
        /// A save was loaded: profiles outlive it but the trips stored with the town sim do not. A trip begun after the
        /// save's day has no return day any more (they would stay away for ever) and a merchant who came later has no home
        /// town (they would "go home to ."). Bring the first home quietly and give the second their origin back.
        /// </summary>
        public static void Reconcile()
        {
            int day = NpcProfileStore.CurrentDay(), home = 0, merchants = 0;
            foreach (NpcProfile p in NpcProfileStore.All().ToArray())
            {
                LifeState l = NpcSimStore.Life(p);
                if (p.Status == Visiting && l.TripBackDay < 0)
                {
                    p.Status = "home";
                    p.AwayPlace = "";
                    l.TripKind = l.TripTown = l.TripRegion = "";
                    l.Escort = "";
                    l.Caravan = 0;
                    home++;
                }
                else if (p.Key.Contains("|visitor|") && p.Status == "home" && string.IsNullOrEmpty(l.TripTown))
                {
                    TownState here = NpcWorldStore.Town(p.Region, p.Town);
                    NpcWorldMap.Town from = Find(p.Origin ?? "", here);
                    if (from == null)
                        continue;
                    l.TripKind = "selling";
                    l.TripTown = from.Name;
                    l.TripRegion = from.Region;
                    l.TripBackDay = day;
                    l.TripGoods = 0;
                    merchants++;
                }
            }
            if (home + merchants > 0)
                NpcSimStore.MarkDirty();
            // #region agent log
            NpcHandover.Dbg("H117", "trips reconciled", "{\"home\":" + home + ",\"merchants\":" + merchants + ",\"day\":" + day + "}");
            // #endregion
        }

        static void Return(NpcProfile p, LifeState l, int day)
        {
            var rng = new System.Random(day * 31 + p.Key.GetHashCode());
            TownState home = NpcWorldStore.Town(p.Region, p.Town);
            string where = l.TripTown, text;
            if (l.TripKind == "trade")
            {
                NpcProfile guard = string.IsNullOrEmpty(l.Escort) ? null : NpcProfileStore.FindByKey(l.Escort);
                if (guard != null && (guard.Status != Visiting || NpcSimStore.Life(guard).TripKind != "escort"))
                    guard = null;
                if (guard == null)
                    l.Escort = "";
                int risk = RobPercent + (l.Caution < 30 ? 6 : 0) + NpcPublicWorks.RobBonus(NpcSimStore.Town(p.Region, p.Town));
                // Reason: Living World Life - a road is as dangerous as the country it crosses.
                risk = NpcRoad.Adjust(risk, p.Region, p.Town, l.TripRegion, where);
                int chance = NpcKnowHow.RobPercent(risk, l);
                // Reason: D21 - robbers who come may be fought off by a trader or guard who can fight.
                bool robbed = NpcSkillFight.Road(p, guard, where, rng.Next(100), chance);
                NpcKnowHow.Lived(l, "trade", where, !robbed);
                if (guard != null)
                    Escorted(guard, p, robbed, where);
                l.Escort = "";
                bool caravan = l.Caravan > 0;
                l.Caravan = 0;
                // Reason: T6.02 - take the load off the wagon, then only what survives the road reaches the market.
                var load = new List<string>();
                for (int i = 0; i < l.TripGoods && p.Goods.Count > 0; i++)
                {
                    load.Add(p.Goods[0]);
                    p.Goods.RemoveAt(0);
                }
                string destRegion = string.IsNullOrEmpty(l.TripRegion) ? p.Region : l.TripRegion;
                int dist = NpcTradeRoute.DistanceTo(p.Region, p.Town, where);
                int sold, wares;
                int foodIn = NpcTradeRoute.Deliver(load, destRegion, where, dist, robbed, rng, out sold, out wares);
                // Reason: T6.08 - surviving deliveries warm standing (more with a trade pact).
                if (sold > 0)
                    NpcRegionRel.OnTradeDeliver(p.Region, p.Town, destRegion, where);
                // Reason: coin from another town's buyers - it enters this town from outside, like exported food.
                int earned = NpcSkills.Scale(p, l, "trade", sold * SellEach * (1 + Mathf.Min(2, l.Xp / 40)));
                p.Gold += earned;
                if (robbed)
                {
                    l.AvoidTown = where;
                    NpcTraits.Wronged(p, 4, "the road to " + where + " is not safe - go another way");
                    NpcFeelings.Feel(p, 0, 10, 25, 20, 0, "I was robbed on the road");
                    // Reason: T6.03 - lost goods enrich the living band at the destination (or home) road.
                    int lost = Mathf.Max(1, load.Count - sold) * SellEach;
                    TownSim destTs = NpcSimStore.Town(destRegion, where);
                    if (destTs != null)
                        NpcThreatGroup.Robbed(destTs, lost, where);
                    else
                        NpcThreatGroup.Robbed(NpcSimStore.Town(p.Region, p.Town), lost, where);
                    string band = destTs != null ? NpcThreatGroup.ActiveName(destTs) : NpcThreatGroup.ActiveName(NpcSimStore.Town(p.Region, p.Town));
                    text = p.Name + " came back from " + where + " robbed on the road" +
                           (!string.IsNullOrEmpty(band) ? " by the " + band : "") +
                           (guard != null ? " despite " + guard.Name + "'s guard" : "") +
                           " - " + earned + " gold for what was left of the load.";
                }
                else
                {
                    l.Xp += 2;
                    NpcTraits.Shape(p, "ambition", 1, where + " buys what I make");
                    text = p.Name + " came back from " + where + (guard != null ? ", guarded by " + guard.Name + "," : "") + " with " + earned + " gold from selling their wares" +
                           (foodIn + wares > 0 ? " (" + foodIn + " meals and " + wares + " wares reached the market)" : "") + ".";
                }
                // #region agent log
                NpcHandover.Dbg("H134", "trade outcome", "{\"who\":" + NpcHandover.Q(p.Name) + ",\"to\":" + NpcHandover.Q(where) + ",\"robbed\":" + NpcHandover.B(robbed) + ",\"guard\":" + NpcHandover.Q(guard != null ? guard.Name : "") + ",\"caravan\":" + NpcHandover.B(caravan) + ",\"risk\":" + chance + ",\"sold\":" + sold + ",\"food\":" + foodIn + ",\"wares\":" + wares + ",\"dist\":" + dist + ",\"trust\":" + NpcKnowHow.Trust(l, "trade", where).ToString("0.00") + "}");
                // #endregion
                NpcProfileStore.AddMemory(p, robbed ? "Bandits robbed me on the way to " + where + ". I will not take that road again."
                                                    : "I sold my wares in " + where + " for " + earned + " gold; the market took " + foodIn + " meals.");
            }
            else if (l.TripKind == "escort")
            {
                // Reason: the trader they walked with is gone (died or a reload) - the guard still comes home, nothing more.
                NpcProfileStore.AddMemory(p, "I came back from guarding a trader on the road to " + where + ".");
                text = p.Name + " came back from guarding a trader on the road to " + where + ".";
            }
            else if (l.TripKind == "magic")
            {
                NpcFeelings.Feel(p, 5, 0, -5, 0, 5, "the gate worked");
                NpcProfileStore.AddMemory(p, "I took a mage's gate to " + where + " and came back the next day.");
                text = p.Name + " came home after a mage-gate trip to " + where + ".";
            }
            else
            {
                NpcFeelings.Feel(p, 15, -5, -5, -5, 0, "I saw my family");
                NpcProfileStore.AddMemory(p, "I spent a few days with my family in " + where + ". It was good to see them.");
                text = p.Name + " came home from visiting family in " + where + ".";
            }
            p.Status = "home";
            p.AwayPlace = "";
            l.TripKind = l.TripTown = l.TripRegion = "";
            l.TripBackDay = -1;
            l.TripGoods = 0;
            NpcEconomy.Doing(l, "back home", text);
            NpcWorldStore.AddEvent(home, text);
            NpcSimStore.MarkDirty();
            NpcProfileStore.MarkDirty();
            // #region agent log
            NpcHandover.Dbg("H117", "trip back", "{\"who\":" + NpcHandover.Q(p.Name) + ",\"from\":" + NpcHandover.Q(where) + ",\"gold\":" + p.Gold + ",\"text\":" + NpcHandover.Q(text) + "}");
            // #endregion
        }

        /// <summary>The paid guard comes home with the trader and learns from how the road went.</summary>
        static void Escorted(NpcProfile g, NpcProfile trader, bool robbed, string where)
        {
            LifeState lg = NpcSimStore.Life(g);
            NpcKnowHow.Lived(lg, "escort", where, !robbed);
            NpcSkillFight.Escort(g, trader, where, robbed);
            if (robbed)
            {
                NpcTraits.Shape(g, "caution", 2, "bandits on the road to " + where + " were too many for one guard");
                NpcProfileStore.AddMemory(g, "Bandits robbed " + trader.Name + "'s wares on the road to " + where + " while I guarded them.");
            }
            else
            {
                g.Skill = Mathf.Min(100, g.Skill + 1);
                NpcTraits.Shape(g, "courage", 1, "");
                NpcProfileStore.AddMemory(g, "I guarded " + trader.Name + "'s wares to " + where + " and back; nobody touched them.");
            }
            g.Status = "home";
            g.AwayPlace = "";
            lg.TripKind = lg.TripTown = lg.TripRegion = "";
            lg.TripBackDay = -1;
            NpcEconomy.Doing(lg, "back home", "back from guarding " + trader.Name + " on the road");
        }

        /// <summary>
        /// Food dear in town (or the market short) draws a merchant from a real nearby town with a wagon of food. They
        /// sell it to the market at a fair price (the purse pays, food comes in), stay a few days, then go home.
        /// </summary>
        static void Merchants(TownState t, TownSim ts, List<NpcProfile> folk, int day, System.Random rng)
        {
            foreach (NpcProfile m in folk.ToArray())
            {
                if (!m.Key.Contains("|visitor|") || m.Status != "home")
                    continue;
                LifeState l = NpcSimStore.Life(m);
                if (l.TripGoods > 0 && ts.FoodPrice > 2)
                {
                    int price = ts.FoodPrice - 1;
                    int n = Mathf.Min(l.TripGoods, ts.Purse / Mathf.Max(1, price));
                    ts.FoodStock += n;
                    ts.Purse -= n * price;
                    m.Gold += n * price;
                    l.TripGoods -= n;
                    NpcEconomy.Doing(l, "selling food from a wagon", "they came from " + l.TripTown + " to sell it");
                }
                // Reason: once home she is no longer one of this town's folk - left in the list, the same day's trip
                // roll sent the departed merchant on a "trade trip from Gothway Garden".
                if (day >= l.TripBackDay)
                {
                    GoHome(m, l, t, day);
                    folk.Remove(m);
                }
            }
            if (ts.FoodPrice < DearFood || NpcProperty.RoadBlocked(ts) || folk.Exists(x => x.Key.Contains("|visitor|") && x.Status == "home") || rng.Next(100) >= MerchantChance + NpcPublicWorks.MerchantBonus(ts))
                return;
            List<NpcWorldMap.Town> towns = NpcWorldMap.Near(t.Region, t.Town, 6);
            if (towns.Count == 0)
                return;
            NpcWorldMap.Town from = towns[rng.Next(towns.Count)];
            bool woman = rng.Next(2) == 0;
            string name = NpcNames.Fresh(woman, rng);
            var target = new NpcTarget
            {
                Key = t.Region + "|" + t.Town + "|visitor|" + name, Name = name, Race = "Breton", Gender = woman ? "Female" : "Male",
                Role = "Commoner", Place = t.Town, Town = t.Town, Region = t.Region,
            };
            if (NpcProfileStore.FindByKey(target.Key) != null)
                return;
            string label = NpcWorldMap.Label(from, t.Region);
            NpcProfile p = NpcProfileStore.GetOrCreate(target);
            p.Occupation = "merchant";
            NpcNames.RefreshBio(p);
            p.Status = "home";
            p.Origin = label;
            p.CameFor = "to sell a wagon of food while it is dear";
            p.ArrivedDay = day;
            p.Gold = 30 + rng.Next(30);
            LifeState ml = NpcSimStore.Life(p);
            ml.TripKind = "selling";
            ml.TripTown = from.Name;
            ml.TripRegion = from.Region;
            ml.TripBackDay = day + MerchantDays;
            ml.TripGoods = WagonFood;
            NpcProfileStore.AddMemory(p, "I brought a wagon of food from " + label + " to " + t.Town + " - they pay well for it now. I go home in " + MerchantDays + " days.");
            folk.Add(p);
            string text = name + ", a merchant from " + label + ", came with a wagon of food to sell while it is dear.";
            NpcWorldStore.AddEvent(t, text);
            NpcWorldStore.AddNews(t.Region, t.Town, text);
            // #region agent log
            NpcHandover.Dbg("H117", "merchant arrives", "{\"who\":" + NpcHandover.Q(name) + ",\"from\":" + NpcHandover.Q(label) + ",\"price\":" + ts.FoodPrice + ",\"purse\":" + ts.Purse + "}");
            // #endregion
        }

        /// <summary>The visiting merchant goes home - and lives there afterwards as the same person.</summary>
        static void GoHome(NpcProfile m, LifeState l, TownState t, int day)
        {
            string to = l.TripTown, region = string.IsNullOrEmpty(l.TripRegion) ? m.Region : l.TripRegion;
            NpcProfileStore.AddMemory(m, "I sold what I could in " + t.Town + " and went home to " + to + ".");
            NpcWorldStore.AddEvent(t, m.Name + " packed up the empty wagon and went home to " + to + ".");
            NpcMigration.Rekey(m, region + "|" + to + "|moved|" + m.Name);
            m.Region = region;
            m.Town = to;
            m.Origin = t.Town;
            m.CameFor = "home again after selling in " + t.Town;
            NpcNames.RefreshBio(m);
            m.HomeKey = 0;
            m.HomeName = "";
            l.TripKind = l.TripTown = l.TripRegion = "";
            l.TripBackDay = -1;
            l.TripGoods = 0;
            NpcEconomy.Doing(l, "home again", "back from selling in " + t.Town);
            NpcSimStore.MarkDirty();
            // #region agent log
            NpcHandover.Dbg("H117", "merchant goes home", "{\"who\":" + NpcHandover.Q(m.Name) + ",\"to\":" + NpcHandover.Q(to) + ",\"gold\":" + m.Gold + "}");
            // #endregion
        }
    }
}
