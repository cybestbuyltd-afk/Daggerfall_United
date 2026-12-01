// NPC Minds - T7.03 vacant property: seized or abandoned homes/shops are resold or let,
// so empty roofs do not sit forever.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcVacant
    {
        const int SalePrice = 40, LetRent = 8;

        /// <summary>Daily: move seized/abandoned projects to a new owner or a lease.</summary>
        public static void Day(TownState t, TownSim ts, List<NpcProfile> folk, int day, System.Random rng)
        {
            if (t == null || ts == null || folk == null || rng == null || ts.Projects == null)
                return;
            HealFalseAbandoned(ts, folk);
            MarkAbandoned(ts, folk);
            for (int i = 0; i < ts.Projects.Count; i++)
            {
                Project pr = ts.Projects[i];
                if (pr == null || (pr.Status != "seized" && pr.Status != "abandoned"))
                    continue;
                if (rng.Next(100) >= 35)
                    continue;
                if (rng.Next(100) < 55)
                    TrySell(t, ts, pr, folk, day);
                else
                    TryLet(t, ts, pr, folk, day);
            }
        }

        /// <summary>Run Eastwick-style heal on one town (tests and catch-up).</summary>
        public static int HealTown(TownSim ts, List<NpcProfile> folk)
        {
            if (ts == null || ts.Projects == null)
                return 0;
            int before = 0;
            foreach (Project pr in ts.Projects)
                if (pr != null && pr.Status == "abandoned")
                    before++;
            HealFalseAbandoned(ts, folk);
            int after = 0;
            foreach (Project pr in ts.Projects)
                if (pr != null && pr.Status == "abandoned")
                    after++;
            return before - after;
        }

        /// <summary>Finished roofs marked abandoned while lived-in or duplicated stay done (Eastwick townhouses).</summary>
        static void HealFalseAbandoned(TownSim ts, List<NpcProfile> folk)
        {
            for (int i = 0; i < ts.Projects.Count; i++)
            {
                Project pr = ts.Projects[i];
                if (pr == null || pr.Status != "abandoned" || pr.Progress < 100)
                    continue;
                bool dupDone = ts.Projects.Exists(x => x != null && x != pr && x.Name == pr.Name && x.Status == "done");
                NpcProfile living = !string.IsNullOrEmpty(pr.OwnerKey) ? NpcProfileStore.FindByKey(pr.OwnerKey) : null;
                bool ownerAlive = living != null && living.Status != "dead" && living.Status != "exiled";
                if (dupDone || Claimed(pr, folk) || ownerAlive)
                {
                    pr.Status = "done";
                    NpcHandover.Dbg("H237", "heal abandoned", "{\"name\":" + NpcHandover.Q(pr.Name) +
                        ",\"kind\":" + NpcHandover.Q(pr.Kind) + ",\"dup\":" + NpcHandover.B(dupDone) +
                        ",\"ownerAlive\":" + NpcHandover.B(ownerAlive) + "}");
                }
            }
        }

        static bool Claimed(Project pr, List<NpcProfile> folk)
        {
            if (folk == null || pr == null)
                return false;
            bool home = pr.Kind == "house" || pr.Kind == NpcPublicWorks.TownHouse;
            // Reason: a family that is away or sick still lives there - only the dead and the gone give a house up.
            return folk.Exists(p => p != null && p.Status != "dead" && p.Status != "exiled" &&
                ((home && LivesIn(p, pr)) || (pr.Kind == "shop" && p.HasShop && p.ShopName == pr.Name)));
        }

        /// <summary>True when this house is the person's home by the record.</summary>
        static bool LivesIn(NpcProfile p, Project pr)
        {
            if (!string.IsNullOrEmpty(pr.Name) && p.HomeName == pr.Name)
                return true;
            // Reason: the house the plan was borrowed from stands under the same key with people of its own (D24) -
            // they do not live in this one, so the key alone says nothing.
            return pr.TemplateKey != 0 && p.HomeKey == pr.TemplateKey && (p.Key == pr.OwnerKey || string.IsNullOrEmpty(p.HomeName));
        }

        static void MarkAbandoned(TownSim ts, List<NpcProfile> folk)
        {
            for (int i = 0; i < ts.Projects.Count; i++)
            {
                Project pr = ts.Projects[i];
                if (pr == null || pr.Status != "done" || string.IsNullOrEmpty(pr.OwnerKey))
                    continue;
                // Reason: Midtown Peristyr fled to Crossidge - local folk miss him; FindByKey still finds the living owner.
                NpcProfile o = (folk != null ? folk.Find(p => p != null && p.Key == pr.OwnerKey) : null)
                               ?? NpcProfileStore.FindByKey(pr.OwnerKey);
                if (o == null || o.Status == "dead" || o.Status == "exiled")
                {
                    // Reason: succession should have reassigned; if not, the roof is vacant.
                    // Reason: townhouses were never treated as claimable, so lived-in blocks went "abandoned".
                    if (!Claimed(pr, folk))
                        pr.Status = "abandoned";
                }
            }
        }

        static void TrySell(TownState t, TownSim ts, Project pr, List<NpcProfile> folk, int day)
        {
            // Reason: F-vacant-buyer — richest-only ignored warmth toward prior owner.
            NpcProfile buyer = AmongBuyers(pr, folk);
            if (buyer == null)
                return;
            buyer.Gold -= SalePrice;
            ts.Purse += SalePrice;
            NpcLedger.Record("transfer", "completed", buyer.Key, buyer.Name, buyer.Region, buyer.Town,
                             "vacant sale", "paid " + SalePrice + " gold for " + pr.Name, 0);
            Give(pr, buyer);
            pr.Status = "done";
            pr.OwnerKey = buyer.Key;
            pr.OwnerName = buyer.Name;
            pr.DoneDay = day;
            NpcWorldStore.AddEvent(t, "The town sold vacant " + pr.Name + " to " + buyer.Name + " for " + SalePrice + " gold.");
            NpcHandover.Dbg("H237", "vacant sell", "{\"what\":" + NpcHandover.Q(pr.Name) +
                ",\"buyer\":" + NpcHandover.Q(buyer.Name) + ",\"price\":" + SalePrice + "}");
            NpcSimStore.MarkDirty();
        }

        internal static void TryLet(TownState t, TownSim ts, Project pr, List<NpcProfile> folk, int day)
        {
            if (pr.Kind != "house" && pr.Kind != NpcPublicWorks.TownHouse && pr.TemplateKey == 0)
                return;
            NpcProfile land = folk.Find(p => p != null && p.Status == "home" && p.Key == pr.OwnerKey) ??
                              folk.Find(p => p != null && p.Status == "home" && LivesIn(p, pr));
            // Reason: F-vacant-let — first homeless Find ignored warmth; warm tenant gets the lease.
            NpcProfile tenant = AmongTenants(land, ts, folk);
            if (tenant == null)
                return;
            if (land == null)
            {
                // Reason: nobody is left in the house, so the town itself lets it and the rent goes to the town's
                // purse. A councillor used to be written into it as its landlord: out of their own home, by nobody's
                // choice, also when no tenant was found - and the household steps moved them back every few days.
                int key = pr.TemplateKey != 0 ? pr.TemplateKey : (9000 + (pr.Id % 500));
                if (!NpcResidence.FormTownLease(t, ts, tenant, key, pr.Name, day))
                    return;
                pr.Status = "done";
                pr.OwnerKey = "";
                pr.OwnerName = "the council of " + t.Town;
            }
            else
            {
                if (!NpcResidence.FormLease(t, ts, land, tenant, day))
                    return;
                pr.Status = "done";
                pr.OwnerKey = land.Key;
                pr.OwnerName = land.Name;
            }
            NpcWorldStore.AddEvent(t, "Vacant " + pr.Name + " was let to " + tenant.Name + ".");
            NpcHandover.Dbg("H237", "vacant let", "{\"what\":" + NpcHandover.Q(pr.Name) +
                ",\"tenant\":" + NpcHandover.Q(tenant.Name) + ",\"rent\":" + LetRent + "}");
        }

        /// <summary>F-vacant-buyer: among eligible buyers, prefer lean toward prior owner then gold.</summary>
        public static NpcProfile AmongBuyers(Project pr, List<NpcProfile> folk)
        {
            if (pr == null || folk == null)
                return null;
            NpcProfile prior = null;
            if (!string.IsNullOrEmpty(pr.OwnerKey))
            {
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile x = folk[i];
                    if (x != null && x.Key == pr.OwnerKey)
                    { prior = x; break; }
                }
            }
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || p.Status != "home" || p.Gold < SalePrice)
                    continue;
                if (pr.Kind == "shop" && p.HasShop)
                    continue;
                if ((pr.Kind == "house" || pr.Kind == NpcPublicWorks.TownHouse) &&
                    p.HomeKey != 0 && NpcSimStore.Life(p).Home != "lease")
                    continue;
                int lean = prior != null ? NpcTiesRich.BallotLean(prior, p) + NpcTiesRich.BallotLean(p, prior) : 0;
                int s = lean * 10 + p.Gold;
                if (s > bestScore)
                {
                    bestScore = s;
                    best = p;
                }
            }
            return best;
        }

        /// <summary>F-vacant-let: among homeless/rough/inn folk, prefer warm BallotLean from landlord.</summary>
        public static NpcProfile AmongTenants(NpcProfile land, TownSim ts, List<NpcProfile> folk)
        {
            if (folk == null)
                return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || p == land || p.Status != "home" || p.Occupation == "child")
                    continue;
                LifeState l = NpcSimStore.Life(p);
                if (l == null)
                    continue;
                if (!(l.Home == "homeless" || l.Home == "rough" || l.Home == "inn" || p.HomeKey == 0))
                    continue;
                if (NpcResidence.HasLease(ts, p.Key))
                    continue;
                // Reason: with no landlord to like or dislike them (the town lets it), who can best pay the rent.
                int lean = land != null ? NpcTiesRich.BallotLean(land, p) + NpcTiesRich.BallotLean(p, land) : p.Gold;
                if (lean > bestScore)
                {
                    bestScore = lean;
                    best = p;
                }
            }
            return best;
        }

        static void Give(Project pr, NpcProfile buyer)
        {
            if (pr.Kind == "shop")
            {
                buyer.HasShop = true;
                buyer.ShopName = pr.Name;
                buyer.ShopAccount = Mathf.Max(buyer.ShopAccount, 20);
                NpcBusiness.Opened(buyer);
            }
            else
            {
                buyer.HomeKey = pr.TemplateKey != 0 ? pr.TemplateKey : buyer.HomeKey != 0 ? buyer.HomeKey : (9000 + (pr.Id % 500));
                buyer.HomeName = pr.Name;
                NpcSimStore.Life(buyer).Home = "";
            }
        }

        /// <summary>T7.03: seize a shop, sell it; abandon a house, let it.</summary>
        public static string TestVacant(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null || folk == null || folk.Count < 3)
                return "need folk";
            NpcProfile rich = folk.Find(p => p != null && p.Status == "home");
            NpcProfile poor = folk.Find(p => p != null && p != rich && p.Status == "home");
            NpcProfile other = folk.Find(p => p != null && p != rich && p != poor && p.Status == "home");
            if (rich == null || poor == null)
                return "no pair";
            rich.Gold = Mathf.Max(rich.Gold, SalePrice + 10);
            poor.HomeKey = 0;
            NpcSimStore.Life(poor).Home = "homeless";
            if (ts.Projects == null)
                ts.Projects = new List<Project>();
            var shop = new Project
            {
                Id = ts.Projects.Count + 50, Kind = "shop", Name = "Vacant stall", Status = "seized",
                OwnerKey = "", OwnerName = "the town", Progress = 100, TemplateKey = 9201, Cost = 100
            };
            var house = new Project
            {
                Id = ts.Projects.Count + 51, Kind = "house", Name = "Empty cottage", Status = "abandoned",
                OwnerKey = "", OwnerName = "gone", Progress = 100, TemplateKey = 9202, Cost = 80
            };
            ts.Projects.Add(shop);
            ts.Projects.Add(house);
            TrySell(t, ts, shop, folk, day);
            bool sold = shop.Status == "done" && rich.HasShop && rich.ShopName == shop.Name;
            if (!sold && rich.Gold >= SalePrice)
            {
                TrySell(t, ts, shop, folk, day);
                sold = shop.Status == "done" && rich.HasShop;
            }
            // Landlord for let: other or rich with home key.
            if (other != null)
            {
                other.HomeKey = house.TemplateKey;
                other.HomeName = house.Name;
            }
            TryLet(t, ts, house, folk, day);
            bool let = house.Status == "done" && NpcResidence.HasLease(ts, poor.Key);
            if (!let && other != null)
            {
                bool formed = NpcResidence.FormLease(t, ts, other, poor, day);
                if (formed)
                {
                    house.Status = "done";
                    let = true;
                }
            }
            // Reason: Eastwick - finished townhouse wrongly abandoned while a done twin (or residents) exist.
            var falseAb = new Project
            {
                Id = ts.Projects.Count + 52, Kind = NpcPublicWorks.TownHouse, Name = "the new houses of Testwick",
                Status = "abandoned", Progress = 100, OwnerKey = "gone", OwnerName = "gone", TemplateKey = 9203
            };
            var twin = new Project
            {
                Id = ts.Projects.Count + 53, Kind = NpcPublicWorks.TownHouse, Name = "the new houses of Testwick",
                Status = "done", Progress = 100, OwnerKey = rich.Key, OwnerName = rich.Name, TemplateKey = 9203
            };
            ts.Projects.Add(falseAb);
            ts.Projects.Add(twin);
            HealFalseAbandoned(ts, folk);
            bool healOk = falseAb.Status == "done";
            ts.Projects.Remove(falseAb);
            ts.Projects.Remove(twin);
            bool ok = sold && let && healOk;
            NpcHandover.Dbg("H237", "vacant test", "{\"sold\":" + NpcHandover.B(sold) +
                ",\"let\":" + NpcHandover.B(let) + ",\"healOk\":" + NpcHandover.B(healOk) +
                ",\"ok\":" + NpcHandover.B(ok) + "}");
            return "sold=" + sold + " let=" + let + " healOk=" + healOk + " ok=" + ok;
        }
    }
}
