// NPC Minds - market clear: prices, granary, imports/exports, alms and taking up land (split from NpcEconomy).
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcEconomyMarket
    {
        /// <summary>Prices follow the stock; surplus goes out on the wagons, shortfalls come in - if the road is open.</summary>
        public static void Market(TownState t, TownSim ts, List<NpcProfile> folk, System.Random rng)
        {
            int need = folk.Count * NpcEconomy.MealsPerDay;
            int minP = NpcEconomy.MinPrice, maxP = NpcEconomy.MaxPrice, import = NpcEconomy.ImportCost;
            // #region agent log
            int fg = 0; foreach (NpcProfile x in folk) fg += x.Gold;
            NpcHandover.Dbg("H139", "market open", "{\"town\":" + NpcHandover.Q(t.Town) + ",\"need\":" + need + ",\"stock\":" + ts.FoodStock + ",\"purse\":" + ts.Purse + ",\"folkGold\":" + fg + ",\"granary\":" + ts.Granary + ",\"roadBlocked\":" + NpcHandover.B(NpcProperty.RoadBlocked(ts)) + "}");
            // #endregion
            if (ts.FoodStock < need)
                ts.FoodPrice = Mathf.Min(maxP, ts.FoodPrice + 1);
            else if (ts.FoodStock >= need * 2 && ts.FoodPrice > import + 1)
                ts.FoodPrice = Mathf.Max(import + 1, ts.FoodPrice - 2);
            else if (ts.FoodStock >= need && ts.FoodPrice > import + 1)
                ts.FoodPrice--;
            else if (ts.FoodStock > need * 3)
                ts.FoodPrice = Mathf.Max(minP, ts.FoodPrice - 1);
            // Reason: F-granary-fill - need*6 never fired; CapFolk=80 needed 321 while Gothway sat at 318.
            if (NpcPublicWorks.Has(ts, NpcPublicWorks.Granary) && ts.FoodStock > need && ts.Granary < 300)
            {
                int surplus = ts.FoodStock - need;
                int kept = NpcPublicWorks.Store(ts, surplus);
                ts.FoodStock -= kept;
                surplus -= kept;
                if (surplus > 0)
                    ts.Purse += surplus * Mathf.Max(1, ts.FoodPrice - 1);
            }
            else if (ts.FoodStock > need * 6)
            {
                int surplus = ts.FoodStock - need * 4;
                ts.FoodStock -= surplus;
                surplus -= NpcPublicWorks.Store(ts, surplus);
                ts.Purse += surplus * Mathf.Max(1, ts.FoodPrice - 1);
            }
            else if (ts.FoodStock < need && ts.Granary > 0)
            {
                int given = NpcPublicWorks.Draw(ts, need * 2 - ts.FoodStock);
                ts.FoodStock += given;
                if (given > 0)
                    NpcWorldStore.Record(t, "The granary of " + t.Town + " opened its doors: " + given + " meals for the market.");
            }
            else if (ts.FoodStock < need && !NpcProperty.RoadBlocked(ts))
            {
                if (ts.Purse < import)
                    FoodLevy(ts, folk, need);
                int buy = Mathf.Min(need * 2 - ts.FoodStock, ts.Purse / import);
                // #region agent log
                NpcHandover.Dbg("H139", "food import", "{\"town\":" + NpcHandover.Q(t.Town) + ",\"need\":" + need + ",\"stock\":" + ts.FoodStock + ",\"buy\":" + buy + ",\"cost\":" + (buy * import) + ",\"purse\":" + ts.Purse +
                                ",\"growers\":" + folk.FindAll(x => NpcEconomy.Growers.Contains(x.Occupation ?? "")).Count + ",\"people\":" + folk.Count + "}");
                // #endregion
                if (buy > 0)
                {
                    ts.FoodStock += buy;
                    ts.Purse -= buy * import;
                    ts.FoodPrice = Mathf.Max(ts.FoodPrice, import + 1);
                    TakeUpLand(t, folk, rng, true);
                }
                else
                    TakeUpLand(t, folk, rng, false);
            }
            Alms(t, ts, folk, need);
            if (ts.FoodStock <= 0)
            {
                ts.ShortDays++;
                if (ts.ShortDays == 2)
                {
                    NpcWorldStore.AddEvent(t, "The market of " + t.Town + " has run out of food.");
                    NpcSimStore.Remember(ts, "crisis", "The market ran out of food" + (NpcProperty.RoadBlocked(ts) ? " - " + NpcProperty.BlockText(ts) : "") + ".");
                }
                NpcProperty.MaybeBlockRoad(t, ts, folk, rng);
            }
            else
                ts.ShortDays = 0;
        }

        /// <summary>F-alms-hunger: among dole-eligible folk, prefer highest Hunger (not list order).</summary>
        public static NpcProfile AmongAlms(List<NpcProfile> folk, TownSim ts, List<string> done)
        {
            if (folk == null || ts == null)
                return null;
            NpcProfile best = null;
            int bestHunger = -1;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null)
                    continue;
                if (done != null && done.Contains(p.Key))
                    continue;
                if (!SocietySim.CanAct(p) && !(p.Occupation == "child" && p.Status == "home"))
                    continue;
                LifeState l = NpcSimStore.Life(p);
                if (l.Hunger < 70 || l.Food > 0 || p.Gold >= ts.FoodPrice)
                    continue;
                // Reason: F-alms-hunger — list order ignored who was starving hardest.
                if (l.Hunger > bestHunger)
                {
                    bestHunger = l.Hunger;
                    best = p;
                }
            }
            return best;
        }

        static void Alms(TownState t, TownSim ts, List<NpcProfile> folk, int need)
        {
            int fed = 0;
            var done = new List<string>();
            // Reason: F-alms-hunger — feed the hungriest first while surplus lasts.
            while (ts.FoodStock > need)
            {
                NpcProfile p = AmongAlms(folk, ts, done);
                if (p == null)
                    break;
                done.Add(p.Key);
                LifeState l = NpcSimStore.Life(p);
                ts.FoodStock--;
                l.Hunger = Mathf.Max(0, l.Hunger - 45);
                fed++;
            }
            if (fed == 0)
                return;
            NpcWorldStore.Record(t, "The market of " + t.Town + " gave bread to " + fed + " hungry folk who had no coin.");
            // #region agent log
            NpcHandover.Dbg("H141", "town dole", "{\"town\":" + NpcHandover.Q(t.Town) + ",\"fed\":" + fed + ",\"stock\":" + ts.FoodStock + ",\"need\":" + need + "}");
            // #endregion
        }

        /// <summary>The wagons that bring food in carry the day's cloth, tools and wares out; foreign buyers pay into the purse.</summary>
        public static void Export(TownState t, TownSim ts, int wares)
        {
            if (wares <= 0 || NpcProperty.RoadBlocked(ts))
                return;
            int ware = NpcPrices.Of(ts, "wares");
            if (ware < NpcEconomy.MinPrice)
                ware = NpcEconomy.WarePrice;
            int earned = wares * ware;
            ts.Purse += earned;
            // #region agent log
            NpcHandover.Dbg("H140", "wares sold abroad", "{\"town\":" + NpcHandover.Q(t.Town) + ",\"wares\":" + wares + ",\"earned\":" + earned + ",\"purse\":" + ts.Purse + "}");
            // #endregion
        }

        /// <summary>F-food-levy: among able payers, prefer Generosity + warm lean to council (not list order).</summary>
        public static NpcProfile AmongLevy(List<NpcProfile> folk, TownSim ts, List<string> done)
        {
            if (folk == null)
                return null;
            NpcProfile face = null;
            if (ts != null && ts.Council != null)
            {
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x != null && ts.Council.Contains(x.Key) && SocietySim.CanAct(x))
                    { face = x; break; }
                }
            }
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || p.Gold < 8)
                    continue;
                if (done != null && done.Contains(p.Key))
                    continue;
                LifeState l = NpcSimStore.Life(p);
                // Reason: F-food-levy — folk list order ignored Generosity and civic warmth.
                int score = l.Generosity * 2 + p.Gold / 5;
                if (face != null && p.Key != face.Key)
                    score += NpcTiesRich.BallotLean(p, face);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = p;
                }
            }
            return best;
        }

        static void FoodLevy(TownSim ts, List<NpcProfile> folk, int need)
        {
            int import = NpcEconomy.ImportCost;
            int want = Mathf.Max(import, (need * 2 - ts.FoodStock) * import);
            int got = 0;
            var done = new List<string>();
            // Reason: F-food-levy — take from willing civic payers first, not raw list order.
            while (got < want)
            {
                NpcProfile p = AmongLevy(folk, ts, done);
                if (p == null)
                    break;
                done.Add(p.Key);
                int take = Mathf.Min(p.Gold / 4, want - got);
                if (take <= 0)
                    continue;
                if (NpcLedger.ToPurse(p, ts, take, "food levy for wagons") <= 0)
                    continue;
                got += take;
            }
            if (got > 0)
                NpcHandover.Dbg("H139", "food levy", "{\"town\":" + NpcHandover.Q(ts.Town) + ",\"got\":" + got +
                    ",\"purse\":" + ts.Purse + ",\"need\":" + need + "}");
        }

        /// <summary>F-saving-levy: empty purse with a saving motion - take a little folk gold so SaveFor can drip.</summary>
        public static int SavingLevy(TownSim ts, List<NpcProfile> folk, int want)
        {
            if (ts == null || folk == null || want <= 0)
                return 0;
            int got = 0;
            var done = new List<string>();
            // Reason: F-saving-levy — list order skipped Generosity/lean; AmongLevy picks willing first.
            while (got < want)
            {
                NpcProfile p = AmongLevy(folk, ts, done);
                if (p == null)
                    break;
                done.Add(p.Key);
                int take = Mathf.Min(p.Gold / 5, want - got);
                if (take <= 0)
                    continue;
                if (NpcLedger.ToPurse(p, ts, take, "council saving levy") <= 0)
                    continue;
                got += take;
            }
            if (got > 0)
                NpcHandover.Dbg("H143", "saving levy", "{\"town\":" + NpcHandover.Q(ts.Town) +
                    ",\"got\":" + got + ",\"purse\":" + ts.Purse + "}");
            return got;
        }

        /// <summary>F-take-land: among idle trades, prefer Ambition + warm lean to growers (not poorest alone).</summary>
        public static NpcProfile AmongLandTakers(List<NpcProfile> folk)
        {
            if (folk == null)
                return null;
            NpcProfile grower = null;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile g = folk[i];
                if (g != null && NpcEconomy.Growers.Contains(g.Occupation ?? "") && SocietySim.CanAct(g))
                { grower = g; break; }
            }
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || !SocietySim.CanAct(p) || p.Protected ||
                    (p.Key != null && p.Key.Contains("|visitor|")) || NpcSimStore.Life(p).TripBackDay >= 0)
                    continue;
                string job = p.Occupation ?? "";
                if (job != "merchant" && job != "labourer" && job != "")
                    continue;
                // Reason: F-take-land — poorest-only ignored Ambition and ties to growers.
                LifeState l = NpcSimStore.Life(p);
                int ambit = l != null ? l.Ambition : 50;
                int lean = grower != null
                    ? NpcTiesRich.BallotLean(p, grower) + NpcTiesRich.BallotLean(grower, p) : 0;
                int s = ambit * 2 + lean - p.Gold / 5;
                if (s > bestScore)
                {
                    bestScore = s;
                    best = p;
                }
            }
            return best;
        }

        static void TakeUpLand(TownState t, List<NpcProfile> folk, System.Random rng, bool bought)
        {
            int growers = folk.FindAll(x => NpcEconomy.Growers.Contains(x.Occupation ?? "")).Count;
            if (growers * 4 >= folk.Count)
                return;
            NpcProfile pick = AmongLandTakers(folk);
            if (pick == null)
                return;
            string was = string.IsNullOrEmpty(pick.Occupation) ? "without a trade" : NpcWords.A(pick.Occupation);
            pick.Occupation = rng.Next(4) == 0 ? "hunter" : "farmer";
            NpcProfileStore.AddMemory(pick, (bought ? "Our town bought its meals from afar" : "The market of " + t.Town + " was short of food") +
                                            ", so I took up the fields outside " + t.Town + " - I am " + NpcWords.A(pick.Occupation) + " now.");
            NpcWorldStore.AddEvent(t, pick.Name + ", " + was + ", took up the fields outside " + t.Town + " - the town had too few hands growing its food.");
            // #region agent log
            NpcHandover.Dbg("H126", "took up land", "{\"town\":" + NpcHandover.Q(t.Town) + ",\"who\":" + NpcHandover.Q(pick.Name) + ",\"was\":" + NpcHandover.Q(was) + ",\"now\":" + NpcHandover.Q(pick.Occupation) + ",\"growers\":" + growers + ",\"people\":" + folk.Count + "}");
            // #endregion
        }
    }
}
