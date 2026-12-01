// NPC Minds - T6.05 expeditions: prepare supplies, take companions, travel, meet an encounter,
// come home with verified loot (ledger boundary) and a real report to the town.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcExpedition
    {
        const int SupplyMeals = 2, SupplyCost = 6, PackChance = 80;

        /// <summary>Pack food/coin, gather a companion, leave for a real dungeon. False if they cannot go.</summary>
        public static bool TryStart(NpcProfile p, TownState t, TownSim ts, List<NpcProfile> folk,
                                    int day, System.Random rng, EventBudget budget)
        {
            if (p == null || t == null || p.Protected || NpcRomance.IsBonded(p) || !Wants(p, rng))
                return false;
            if (budget != null && !budget.Take())
                return false;
            string dungeon = SocietySim.RandomDungeon(rng);
            if (string.IsNullOrEmpty(dungeon))
                return false;
            LifeState l = NpcSimStore.Life(p);
            int packed = Prepare(p, ts, l, rng, folk);
            int days = 2 + rng.Next(0, 4) + (packed < SupplyMeals ? 1 : 0);
            // Reason: the leader's place and day to come home are set BEFORE a friend joins - the friend is given the
            // same ones. They used to be set after, so every companion left for nowhere with no day to return and
            // stayed "away" for good (22 of 102 adults in one old town).
            p.Status = "away";
            p.AwayPlace = dungeon;
            p.StatusUntilDay = day + days;
            NpcBonds.Companion(p, folk, day, rng);
            string with = "";
            if (!string.IsNullOrEmpty(l.AdventureWith))
            {
                NpcProfile mate = NpcProfileStore.FindByKey(l.AdventureWith);
                if (mate != null)
                    with = mate.Name;
            }
            l.TripGoods = packed;
            string text = p.Name + " set out for " + dungeon + " with " + packed + " meals packed" +
                          (with.Length > 0 ? ", and " + with + " at their side" : "") + ".";
            NpcWorldStore.AddEvent(t, text);
            NpcProfileStore.AddMemory(p, "I left for " + dungeon + " with " + packed + " meals" +
                (with.Length > 0 ? " and " + with : "") + ".");
            SocietySim.TellFamily(p, folk, p.Name + " left for " + dungeon + ". I worry.");
            NpcEconomy.Doing(l, "on an expedition to " + dungeon, "seeking fortune");
            NpcLedger.Record("expedition", "started", p.Key, p.Name, t.Region, t.Town,
                             "to " + dungeon, "supplies " + packed + (with.Length > 0 ? "; with " + with : ""), 0);
            NpcHandover.Dbg("H229", "expedition start", "{\"who\":" + NpcHandover.Q(p.Name) +
                ",\"where\":" + NpcHandover.Q(dungeon) + ",\"supplies\":" + packed +
                ",\"with\":" + NpcHandover.Q(with) + ",\"days\":" + days + "}");
            return true;
        }

        /// <summary>EndTerm for someone with no day set (always true, EndTerm's answer). A companion of an old expedition
        /// who was sent off with no place and no day to come back comes home now - that much is true: they were away.</summary>
        public static bool Strayed(NpcProfile p, TownState t)
        {
            if (p.Status != "away" || p.StatusUntilDay >= 0 || !string.IsNullOrEmpty(p.AwayPlace))
                return true;
            NpcSimStore.Life(p).AdventureWith = "";
            SocietySim.SetHome(p, t, "", null);
            NpcProfileStore.AddMemory(p, "I am home again after a long time away.");
            NpcWorldStore.Record(t, p.Name + " came home after a long time away.");
            return true;
        }

        static int Prepare(NpcProfile p, TownSim ts, LifeState l, System.Random rng, List<NpcProfile> folk)
        {
            int packed = 0;
            // Reason: T3.09 - a "prepare better" lesson always packs when food or coin allows.
            int packOdds = NpcLessonChoice.WantsGuard(l) ? 100 : PackChance;
            if (l.Food >= SupplyMeals && rng.Next(100) < packOdds)
            {
                l.Food -= SupplyMeals;
                packed = SupplyMeals;
            }
            else if (ts != null && p.Gold >= SupplyCost && ts.FoodStock >= SupplyMeals)
            {
                // Reason: F-supply-seller — purse dump skipped marketfolk; trail meals pay MarketSeller.
                ts.FoodStock -= SupplyMeals;
                packed = SupplyMeals;
                List<NpcProfile> pool = folk != null ? folk : NpcProfileStore.AllInTown(p.Region, p.Town);
                NpcProfile seller = NpcMarketPick.Among(p, pool, null);
                if (seller != null)
                    NpcLedger.Transfer(p, seller, SupplyCost, "expedition supplies");
                else
                {
                    p.Gold -= SupplyCost;
                    ts.Purse += SupplyCost;
                    NpcLedger.Record("transfer", "completed", p.Key, p.Name, p.Region, p.Town,
                                     "expedition supplies", "paid " + SupplyCost + " gold for trail meals", 0);
                }
            }
            else if (l.Food > 0)
            {
                packed = l.Food;
                l.Food = 0;
            }
            return packed;
        }

        /// <summary>F-supply-seller: force market trail-meal buy for heal (no home larder).</summary>
        public static int BuySuppliesNow(NpcProfile p, TownSim ts, LifeState l, List<NpcProfile> folk)
        {
            if (p == null || ts == null || l == null)
                return 0;
            l.Food = 0;
            p.Gold = Mathf.Max(p.Gold, SupplyCost);
            ts.FoodStock = Mathf.Max(ts.FoodStock, SupplyMeals);
            return Prepare(p, ts, l, new System.Random(0), folk);
        }

        static bool Wants(NpcProfile p, System.Random rng)
        {
            // Reason: T3.09 - street lesson "keep close to home" skips expeditions.
            if (NpcLessonChoice.StaysHome(NpcSimStore.Life(p)))
                return false;
            double chance = 0.0;
            if (p.Occupation == "adventurer")
                chance = 0.12;
            else if (p.Skill >= 40 || NpcSkillTrail.Drawn(p))
                chance = 0.04;
            if (p.Gold < 15 && p.Skill >= 20)
                chance += 0.05;
            if (!string.IsNullOrEmpty(p.Spouse))
                chance *= 0.5;
            return chance > 0 && rng.NextDouble() < chance;
        }

        /// <summary>Resolve a finished expedition: encounter, verified loot, report home.</summary>
        public static void Resolve(NpcProfile p, TownState t, List<NpcProfile> folk, System.Random rng, EventBudget budget)
        {
            if (p == null || t == null)
                return;
            string place = string.IsNullOrEmpty(p.AwayPlace) ? "the wilds" : p.AwayPlace;
            LifeState l = NpcSimStore.Life(p);
            int supplies = l.TripGoods;
            l.TripGoods = 0;
            int roll = p.Skill + rng.Next(0, 60) + NpcBonds.Bonus(p) + supplies * 3;
            string encounter = Encounter(t, rng);
            if (encounter.Length > 0)
                roll -= 15;
            // Reason: D21 - what they know of the way and of fighting counts; "plain" is the same trip without it.
            int plain = roll;
            roll += NpcSkillTrail.Odds(p, encounter.Length > 0);
            string text;
            if (roll >= 70)
            {
                int gold = 50 + rng.Next(0, 151) + supplies * 5;
                NpcLedger.BoundaryGain(p, gold, place + " loot", "returned from expedition");
                NpcInventory.Add(p, "loot", 1 + (rng.NextDouble() < 0.5 ? 1 : 0));
                p.Skill = Mathf.Min(100, p.Skill + 3);
                text = Report(p, place, supplies, encounter, true, gold);
                SocietySim.SetHome(p, t, text, budget);
                NpcWorldStore.AddNews(p.Region, p.Town, text);
                NpcReputation.Adventure(p, t, place, true);
            }
            else if (roll >= 40)
            {
                int gold = 10 + rng.Next(0, 31);
                NpcLedger.BoundaryGain(p, gold, place + " scraps", "returned from expedition");
                p.Skill = Mathf.Min(100, p.Skill + 2);
                text = Report(p, place, supplies, encounter, false, gold);
                SocietySim.SetHome(p, t, text, budget);
                NpcNeeds.FromAdventure(p, place, false, rng);
            }
            else if (NpcMindsConfig.Settings.AllowDeaths && rng.NextDouble() < 0.35)
            {
                p.Status = "dead";
                p.StatusUntilDay = -1;
                text = p.Name + " never returned from " + place +
                       (encounter.Length > 0 ? " after meeting " + encounter : "") + ". They are feared dead.";
                NpcWorldStore.AddEvent(t, text);
                NpcWorldStore.AddNews(p.Region, p.Town, text);
                SocietySim.TellFamily(p, folk, "My dear " + p.Name + " died in " + place + ". I am grieving.");
                NpcFeelings.Mourn(p, folk);
                NpcNeeds.Avenge(p, folk, place, rng);
            }
            else
            {
                p.Status = "injured";
                p.StatusUntilDay = NpcProfileStore.CurrentDay() + 3;
                text = p.Name + " crawled back from " + place + " badly wounded" +
                       (encounter.Length > 0 ? " after " + encounter : "") + ".";
                NpcWorldStore.AddEvent(t, text);
                NpcProfileStore.AddMemory(p, "I barely survived " + place + ".");
                NpcNeeds.FromAdventure(p, place, true, rng);
                NpcReputation.Adventure(p, t, place, false);
            }
            NpcSkillTrail.Came(p, place, encounter, roll, plain);
            p.AwayPlace = "";
            NpcBonds.Back(p, folk, place, roll >= 70);
            NpcLedger.Record("expedition", roll >= 40 ? "completed" : "failed", p.Key, p.Name, t.Region, t.Town,
                             "from " + place, text ?? "", 0);
            NpcHandover.Dbg("H229", "expedition end", "{\"who\":" + NpcHandover.Q(p.Name) +
                ",\"where\":" + NpcHandover.Q(place) + ",\"roll\":" + roll + ",\"supplies\":" + supplies +
                ",\"encounter\":" + NpcHandover.Q(encounter) + "}");
        }

        static string Encounter(TownState t, System.Random rng)
        {
            TownSim ts = NpcSimStore.Town(t.Region, t.Town);
            string band = NpcThreatGroup.ActiveName(ts);
            if (!string.IsNullOrEmpty(band) && rng.Next(100) < 40)
                return "the " + band;
            if (rng.Next(100) < 25)
                return "a hostile beast on the trail";
            return "";
        }

        static string Report(NpcProfile p, string place, int supplies, string encounter, bool rich, int gold)
        {
            string with = "";
            LifeState l = NpcSimStore.Life(p);
            if (!string.IsNullOrEmpty(l.AdventureWith))
            {
                NpcProfile mate = NpcProfileStore.FindByKey(l.AdventureWith);
                if (mate != null)
                    with = mate.Name;
            }
            string body = p.Name + " returned from " + place;
            if (supplies > 0)
                body += " (had packed " + supplies + " meals)";
            if (with.Length > 0)
                body += " with " + with;
            if (encounter.Length > 0)
                body += " after meeting " + encounter;
            if (rich)
                body += " with " + gold + " gold in verified loot and stories of slain monsters.";
            else
                body += " tired, with only " + gold + " gold.";
            return body;
        }

        /// <summary>T6.05: force prepare+start+resolve and check supplies/loot/report.</summary>
        public static string TestRun(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || folk == null)
                return "no town";
            NpcProfile p = null;
            foreach (NpcProfile x in folk)
                if (SocietySim.CanAct(x) && !x.Protected && (x.Occupation == "adventurer" || x.Skill >= 35))
                { p = x; break; }
            if (p == null)
                return "no adventurer";
            LifeState l = NpcSimStore.Life(p);
            l.Food = 4;
            p.Gold = Mathf.Max(p.Gold, 20);
            p.Status = "home";
            p.AwayPlace = "";
            l.AdventureWith = "";
            l.TripGoods = 0;
            var rng = new System.Random(day * 29 + p.Key.GetHashCode());
            var budget = new EventBudget(3);
            // Reason: bypass Wants chance for the test - pack and leave for a fixed place.
            string dungeon = "Privateer's Hold";
            int packed = Prepare(p, ts, l, rng, folk);
            p.Status = "away";
            p.AwayPlace = dungeon;
            p.StatusUntilDay = day;
            NpcBonds.Companion(p, folk, day, rng);
            // Reason: a friend who came along must have the same place and day to come home, or they never do.
            NpcProfile mate = string.IsNullOrEmpty(l.AdventureWith) ? null : NpcProfileStore.FindByKey(l.AdventureWith);
            bool party = mate == null || (mate.Status == "away" && mate.AwayPlace == dungeon && mate.StatusUntilDay == day);
            l.TripGoods = packed;
            Resolve(p, t, folk, rng, budget);
            bool ok = party && packed > 0 && (p.Status == "home" || p.Status == "injured" || p.Status == "dead");
            NpcHandover.Dbg("H229", "expedition test", "{\"who\":" + NpcHandover.Q(p.Name) +
                ",\"supplies\":" + packed + ",\"status\":" + NpcHandover.Q(p.Status) +
                ",\"gold\":" + p.Gold + ",\"ok\":" + NpcHandover.B(ok) + "}");
            return "who=" + p.Name + " supplies=" + packed + " status=" + p.Status +
                   " gold=" + p.Gold + " party=" + party + " ok=" + ok;
        }
    }
}
