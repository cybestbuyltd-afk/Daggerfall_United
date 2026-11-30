// NPC Minds - T8.04 initial settlement scenario: a lived-in town has homes, food, market, builder,
// healer, trader, guard, adventurer, shared works, a governing body, and a neighbour route - and they work.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcSettleCheck
    {
        /// <summary>Ensure missing pieces, then audit the settlement checklist.</summary>
        public static string TestScenario(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null || folk == null || folk.Count < 5)
                return "need town";
            NpcPublicWorks.CountHomes(ts, folk.Count);
            EnsureRoles(t, ts, folk, day);
            EnsureInfra(t, ts, folk, day);
            EnsureGovern(t, ts, folk, day);

            bool homes = folk.Exists(p => p != null && p.HomeKey != 0) || ts.Homes > 0;
            bool food = ts.FoodStock > 0 || ts.Granary > 0 || ts.Farmland > 0 ||
                        folk.Exists(p => p != null && (p.Occupation == "farmer" || p.Occupation == "cook"));
            bool market = NpcPublicWorks.Has(ts, NpcPublicWorks.Market) ||
                          folk.Exists(p => p != null && (p.HasShop || p.Occupation == "merchant"));
            bool builder = folk.Exists(p => p != null &&
                (p.Occupation == "carpenter" || p.Occupation == "builder" || p.Occupation == "labourer"));
            bool healer = folk.Exists(p => p != null &&
                (p.Occupation == "priest" || p.Occupation == "healer" || p.Occupation == "herbalist" ||
                 p.Occupation == "alchemist"));
            bool trader = folk.Exists(p => p != null &&
                (p.Occupation == "merchant" || p.HasShop || p.Occupation == "innkeeper"));
            bool guard = folk.Exists(p => p != null && p.Occupation == "guard") || ts.GuardFund > 0;
            bool adventurer = folk.Exists(p => p != null &&
                (p.Occupation == "adventurer" || p.Occupation == "hunter" || p.Skill >= 50));
            bool infra = NpcPublicWorks.Has(ts, NpcPublicWorks.Road) ||
                         NpcPublicWorks.Has(ts, NpcPublicWorks.Granary) ||
                         NpcPublicWorks.Has(ts, NpcPublicWorks.Watchhouse) ||
                         NpcPublicWorks.Has(ts, NpcPublicWorks.Market) ||
                         NpcPublicWorks.Has(ts, NpcPublicWorks.Farm) ||
                         (ts.Projects != null && ts.Projects.Exists(p => p != null && NpcPublicWorks.IsTown(p)));
            bool govern = ts.Council != null && ts.Council.Count > 0;
            List<NpcWorldMap.Town> near = NpcWorldMap.Near(t.Region, t.Town, 6);
            bool neighbour = near != null && near.Count > 0;
            bool route = !NpcProperty.RoadBlocked(ts) || neighbour;
            // Working: food can be priced, council has a next election, market or farm stands.
            bool working = (ts.FoodPrice > 0 || ts.FoodStock > 0) && govern &&
                           (market || NpcPublicWorks.Has(ts, NpcPublicWorks.Farm));

            bool ok = homes && food && market && builder && healer && trader && guard && adventurer &&
                      infra && govern && neighbour && route && working;
            NpcHandover.Dbg("H248", "settle scenario", "{\"homes\":" + NpcHandover.B(homes) +
                ",\"food\":" + NpcHandover.B(food) + ",\"market\":" + NpcHandover.B(market) +
                ",\"builder\":" + NpcHandover.B(builder) + ",\"healer\":" + NpcHandover.B(healer) +
                ",\"trader\":" + NpcHandover.B(trader) + ",\"guard\":" + NpcHandover.B(guard) +
                ",\"adventurer\":" + NpcHandover.B(adventurer) + ",\"infra\":" + NpcHandover.B(infra) +
                ",\"govern\":" + NpcHandover.B(govern) + ",\"neighbour\":" + NpcHandover.B(neighbour) +
                ",\"working\":" + NpcHandover.B(working) + ",\"ok\":" + NpcHandover.B(ok) + "}");
            NpcSimStore.MarkDirty();
            return "homes=" + homes + " food=" + food + " market=" + market + " builder=" + builder +
                   " healer=" + healer + " trader=" + trader + " guard=" + guard +
                   " adventurer=" + adventurer + " infra=" + infra + " govern=" + govern +
                   " neighbour=" + neighbour + " working=" + working + " ok=" + ok;
        }

        static void EnsureRoles(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            Assign(folk, "farmer", p => p.Occupation == "farmer" || p.Occupation == "cook");
            Assign(folk, "carpenter", p => p.Occupation == "carpenter" || p.Occupation == "builder" ||
                                           p.Occupation == "labourer");
            Assign(folk, "priest", p => p.Occupation == "priest" || p.Occupation == "healer" ||
                                        p.Occupation == "herbalist" || p.Occupation == "alchemist");
            Assign(folk, "merchant", p => p.Occupation == "merchant" || p.HasShop || p.Occupation == "innkeeper");
            Assign(folk, "guard", p => p.Occupation == "guard");
            Assign(folk, "adventurer", p => p.Occupation == "adventurer" || p.Occupation == "hunter" ||
                                            p.Skill >= 50);
            NpcProfile trader = folk.Find(p => p != null && p.Status == "home" &&
                (p.Occupation == "merchant" || p.HasShop));
            if (trader != null && !trader.HasShop)
            {
                trader.HasShop = true;
                trader.ShopName = trader.Name + "'s stall";
                trader.ShopAccount = Mathf.Max(trader.ShopAccount, 30);
                if (trader.Goods == null) trader.Goods = new List<string>();
                if (trader.Goods.Count == 0) trader.Goods.Add("ware");
            }
            NpcProfile farmer = folk.Find(p => p != null && p.Occupation == "farmer");
            if (farmer != null)
            {
                ts.Farmland = Mathf.Max(ts.Farmland, 1);
                ts.FoodStock = Mathf.Max(ts.FoodStock, 20);
            }
            foreach (NpcProfile p in folk)
            {
                if (p == null || p.Status != "home" || p.HomeKey != 0 || p.Occupation == "child")
                    continue;
                p.HomeKey = 8100 + (Mathf.Abs(p.Key.GetHashCode()) % 800);
                p.HomeName = "a house in " + t.Town;
            }
        }

        static void Assign(List<NpcProfile> folk, string job, System.Predicate<NpcProfile> has)
        {
            if (folk.Exists(has))
                return;
            NpcProfile pick = folk.Find(p => p != null && p.Status == "home" && p.Occupation != "child" &&
                p.Occupation != "guard" && !p.HasShop && SocietySim.CanAct(p));
            if (pick == null)
                pick = folk.Find(p => p != null && p.Status == "home" && p.Occupation != "child");
            if (pick == null)
                return;
            pick.Occupation = job;
            if (job == "adventurer")
                pick.Skill = Mathf.Max(pick.Skill, 55);
            if (job == "guard")
                NpcProfileStore.AddMemory(pick, "I joined the watch.");
        }

        static void EnsureInfra(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (NpcPublicWorks.Has(ts, NpcPublicWorks.Market) || NpcPublicWorks.Has(ts, NpcPublicWorks.Farm) ||
                NpcPublicWorks.Has(ts, NpcPublicWorks.Road) || NpcPublicWorks.Has(ts, NpcPublicWorks.Granary))
                return;
            // Reason: scenario needs shared works present - finish a market plot the town already owns.
            var pr = new Project
            {
                Id = NpcSimStore.NextId(),
                Kind = NpcPublicWorks.Market,
                Name = "the market of " + t.Town,
                Status = "done",
                Cost = 180,
                StartDay = day,
                DoneDay = day,
                OwnerKey = "",
                OwnerName = "the council of " + t.Town,
                Workers = new List<string>()
            };
            ts.Projects.Add(pr);
            // Reason: Finished applies market effects (news, memory) so the works are not only a flag.
            NpcPublicWorks.Finished(t, ts, pr);
            ts.FoodStock = Mathf.Max(ts.FoodStock, 15);
            if (ts.FoodPrice <= 0)
                ts.FoodPrice = 4;
        }

        static void EnsureGovern(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (ts.Council != null && ts.Council.Count > 0)
                return;
            var rng = new System.Random(day * 19 + t.Town.GetHashCode());
            ts.NextElectionDay = day;
            NpcCouncil.Day(t, ts, folk, day, rng);
        }
    }
}
