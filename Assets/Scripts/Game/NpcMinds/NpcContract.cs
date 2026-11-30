// NPC Minds - lasting contracts (T4.07): delivery, purchase, rent, escort with pay, deadlines, breach and reliability.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcContract
    {
        const int MaxOpen = 8, FormChance = 4;

        /// <summary>One town day: form a few deals, then settle open ones (pay, deliver, breach, remember).</summary>
        public static void Day(TownState t, TownSim ts, List<NpcProfile> folk, int day, System.Random rng)
        {
            if (ts == null || folk == null || folk.Count < 2)
                return;
            if (ts.Contracts == null)
                ts.Contracts = new List<Deal>();
            if (rng.Next(FormChance) == 0)
                Form(t, ts, folk, day, rng);
            for (int i = ts.Contracts.Count - 1; i >= 0; i--)
            {
                Deal d = ts.Contracts[i];
                if (d == null || d.Status == "done" || d.Status == "breached" || d.Status == "refunded")
                    continue;
                Tick(t, ts, folk, d, day);
            }
            // Reason: keep the list short - drop old closed deals so saves stay light.
            while (ts.Contracts.Count > 24)
            {
                int drop = ts.Contracts.FindIndex(x => x != null && (x.Status == "done" || x.Status == "breached" || x.Status == "refunded"));
                if (drop < 0)
                    break;
                ts.Contracts.RemoveAt(drop);
            }
        }

        static int OpenCount(TownSim ts)
        {
            int n = 0;
            foreach (Deal d in ts.Contracts)
                if (d != null && (d.Status == "open" || d.Status == "partial"))
                    n++;
            return n;
        }

        static void Form(TownState t, TownSim ts, List<NpcProfile> folk, int day, System.Random rng)
        {
            if (OpenCount(ts) >= MaxOpen)
                return;
            int pick = rng.Next(4);
            if (pick == 0)
                FormDelivery(t, ts, folk, day, rng);
            else if (pick == 1)
                FormPurchase(t, ts, folk, day, rng);
            else if (pick == 2)
                FormRent(t, ts, folk, day, rng);
            else
                FormEscort(t, ts, folk, day, rng);
        }

        /// <summary>A shop pays a local with stock to deliver goods by a deadline.</summary>
        static void FormDelivery(TownState t, TownSim ts, List<NpcProfile> folk, int day, System.Random rng)
        {
            // Reason: F-contract-shop — Reli/Ambition picks the delivery employer, not list-first shop.
            NpcProfile shop = NpcContractShopPick.Among(folk);
            if (shop == null)
                return;
            string need = NpcInventory.MainKind(shop.Occupation);
            // Reason: F-contract-maker — Reli/Ambition ranks stocked couriers; foreach+break burned later makers.
            string kind;
            NpcProfile maker = NpcContractMakerPick.Among(folk, shop, need, out kind);
            need = kind;
            if (maker == null || string.IsNullOrEmpty(need))
                return;
            int units = Mathf.Min(4, NpcInventory.Count(maker, need));
            int pay = units * 3;
            if (shop.ShopAccount < pay)
                return;
            Deal d = New(ts, "delivery", maker, shop, need, units, day + 3, "shop",
                         maker.Name + " delivers " + units + " " + need + " to " + shop.ShopName + " for " + pay + " gold");
            d.Paid = 0;
            NpcProfileStore.AddMemory(maker, "I agreed to deliver " + units + " " + need + " to " + shop.ShopName + ".");
            NpcProfileStore.AddMemory(shop, maker.Name + " will bring " + units + " " + need + " for my stall.");
            Note(t, d);
        }

        /// <summary>A buyer agrees to purchase stock from a seller; pays on handover.</summary>
        static void FormPurchase(TownState t, TownSim ts, List<NpcProfile> folk, int day, System.Random rng)
        {
            // Reason: F-contract-purchase — Reli/Ambition picks the seller and buyer, not list order.
            NpcProfile seller = NpcContractPurchasePick.AmongSellers(folk);
            if (seller == null)
                return;
            string kind = NpcInventory.FirstKind(seller);
            NpcProfile buyer = NpcContractPurchasePick.AmongBuyers(folk, seller);
            if (buyer == null || string.IsNullOrEmpty(kind))
                return;
            int units = Mathf.Min(3, NpcInventory.Count(seller, kind));
            int unit = NpcPrices.Of(ts, kind);
            int price = units * unit;
            if (buyer.Gold < price)
                return;
            Deal d = New(ts, "purchase", seller, buyer, kind, units, day + 2, "person",
                         buyer.Name + " buys " + units + " " + kind + " from " + seller.Name + " for " + price + " gold");
            Note(t, d);
            NpcProfileStore.AddMemory(buyer, "I agreed to buy " + units + " " + kind + " from " + seller.Name + ".");
            NpcProfileStore.AddMemory(seller, buyer.Name + " will buy " + units + " " + kind + " from me.");
        }

        /// <summary>A tenant pays a homeowner a short rent from their purse.</summary>
        static void FormRent(TownState t, TownSim ts, List<NpcProfile> folk, int day, System.Random rng)
        {
            // Reason: F-contract-rent — Reli/Ambition picks the landlord and tenant, not list order.
            NpcProfile landlord = NpcContractRentPick.AmongLandlords(folk);
            if (landlord == null)
                return;
            NpcProfile tenant = NpcContractRentPick.AmongTenants(folk, landlord);
            if (tenant == null)
                return;
            Deal d = New(ts, "rent", landlord, tenant, "", 8, day + 7, "person",
                         tenant.Name + " pays " + landlord.Name + " 8 gold rent within a week");
            Note(t, d);
            NpcProfileStore.AddMemory(tenant, "I owe " + landlord.Name + " 8 gold rent.");
            NpcProfileStore.AddMemory(landlord, tenant.Name + " owes me a week's rent.");
        }

        /// <summary>A traveler pays a guard for road escort (uses Escort field when they leave).</summary>
        static void FormEscort(TownState t, TownSim ts, List<NpcProfile> folk, int day, System.Random rng)
        {
            // Reason: F-contract-escort — Reli/Ambition picks the guard and traveler, not list order.
            NpcProfile guard = NpcContractEscortPick.AmongGuards(folk);
            if (guard == null)
                return;
            NpcProfile traveler = NpcContractEscortPick.AmongTravelers(folk, guard);
            if (traveler == null)
                return;
            Deal d = New(ts, "escort", guard, traveler, "", 12, day + 5, "person",
                         traveler.Name + " pays " + guard.Name + " 12 gold for road escort");
            LifeState lt = NpcSimStore.Life(traveler);
            lt.Escort = guard.Key;
            Note(t, d);
            NpcProfileStore.AddMemory(traveler, "I hired " + guard.Name + " to escort me on the road.");
            NpcProfileStore.AddMemory(guard, traveler.Name + " hired me as escort.");
        }

        static Deal New(TownSim ts, string kind, NpcProfile from, NpcProfile to, string goods, int amount, int due, string payFrom, string terms)
        {
            Deal d = new Deal
            {
                Id = NpcSimStore.NextId(),
                Kind = kind,
                FromKey = from.Key, FromName = from.Name,
                ToKey = to.Key, ToName = to.Name,
                Goods = goods ?? "", Amount = amount, DueDay = due,
                PayFrom = payFrom, Status = "open", Terms = terms
            };
            ts.Contracts.Add(d);
            NpcHandover.Dbg("H202", "contract form", "{\"kind\":" + NpcHandover.Q(kind) + ",\"from\":" + NpcHandover.Q(from.Name) +
                ",\"to\":" + NpcHandover.Q(to.Name) + ",\"amount\":" + amount + ",\"due\":" + due + ",\"terms\":" + NpcHandover.Q(NpcProfileStore.Clip(terms, 120)) + "}");
            return d;
        }

        static void Tick(TownState t, TownSim ts, List<NpcProfile> folk, Deal d, int day)
        {
            NpcProfile from = Find(folk, d.FromKey);
            NpcProfile to = Find(folk, d.ToKey);
            if (from == null || to == null || from.Status == "dead" || to.Status == "dead")
            {
                Breach(t, ts, d, from, to, "a party is gone", day);
                return;
            }
            if (d.Kind == "delivery")
                TickDelivery(t, ts, d, from, to, day);
            else if (d.Kind == "purchase")
                TickPurchase(t, ts, d, from, to, day);
            else if (d.Kind == "rent")
                TickRent(t, ts, d, from, to, day);
            else if (d.Kind == "escort")
                TickEscort(t, ts, d, from, to, day);
            if ((d.Status == "open" || d.Status == "partial") && d.DueDay >= 0 && day > d.DueDay)
                Breach(t, ts, d, from, to, "the deadline passed", day);
        }

        static void TickDelivery(TownState t, TownSim ts, Deal d, NpcProfile maker, NpcProfile shop, int day)
        {
            int need = d.Amount - d.Delivered;
            if (need <= 0)
            {
                Done(t, d, maker, shop);
                return;
            }
            int have = NpcInventory.Count(maker, d.Goods);
            int give = Mathf.Min(need, have, 2);
            if (give <= 0)
                return;
            NpcInventory.Take(maker, d.Goods, give);
            NpcInventory.Add(shop, d.Goods, give);
            d.Delivered += give;
            d.Status = "partial";
            int duePay = give * NpcPrices.Of(ts, d.Goods);
            int paid = Pay(shop, maker, duePay, d.PayFrom, "contract delivery");
            d.Paid += paid;
            NpcHandover.Dbg("H202", "contract deliver", "{\"shop\":" + NpcHandover.Q(shop.ShopName) + ",\"maker\":" + NpcHandover.Q(maker.Name) +
                ",\"kind\":" + NpcHandover.Q(d.Goods) + ",\"units\":" + give + ",\"paid\":" + paid + ",\"left\":" + (d.Amount - d.Delivered) + "}");
            if (d.Delivered >= d.Amount)
                Done(t, d, maker, shop);
        }

        static void TickPurchase(TownState t, TownSim ts, Deal d, NpcProfile seller, NpcProfile buyer, int day)
        {
            int need = d.Amount - d.Delivered;
            if (need <= 0)
            {
                Done(t, d, seller, buyer);
                return;
            }
            int give = Mathf.Min(need, NpcInventory.Count(seller, d.Goods), 2);
            int price = give * NpcPrices.Of(ts, d.Goods);
            if (give <= 0 || buyer.Gold < price)
                return;
            NpcInventory.Take(seller, d.Goods, give);
            NpcInventory.Add(buyer, d.Goods, give);
            buyer.Gold -= price;
            seller.Gold += price;
            int wid = NpcLedger.Record("transfer", "completed", buyer.Key, buyer.Name, buyer.Region, buyer.Town,
                                      "contract purchase", "paid " + price + " gold to " + seller.Name, 0);
            NpcLedger.SetTarget(wid, seller);
            d.Delivered += give;
            d.Paid += price;
            d.Status = "partial";
            NpcHandover.Dbg("H202", "contract purchase", "{\"buyer\":" + NpcHandover.Q(buyer.Name) + ",\"seller\":" + NpcHandover.Q(seller.Name) +
                ",\"kind\":" + NpcHandover.Q(d.Goods) + ",\"units\":" + give + ",\"paid\":" + price + "}");
            if (d.Delivered >= d.Amount)
                Done(t, d, seller, buyer);
        }

        static void TickRent(TownState t, TownSim ts, Deal d, NpcProfile landlord, NpcProfile tenant, int day)
        {
            if (d.Paid >= d.Amount)
            {
                Done(t, d, landlord, tenant);
                return;
            }
            int due = d.Amount - d.Paid;
            if (tenant.Gold < due)
                return;
            tenant.Gold -= due;
            landlord.Gold += due;
            int wid = NpcLedger.Record("transfer", "completed", tenant.Key, tenant.Name, tenant.Region, tenant.Town,
                                      "contract rent", "paid " + due + " gold to " + landlord.Name, 0);
            NpcLedger.SetTarget(wid, landlord);
            d.Paid += due;
            NpcHandover.Dbg("H202", "contract rent", "{\"tenant\":" + NpcHandover.Q(tenant.Name) + ",\"landlord\":" + NpcHandover.Q(landlord.Name) +
                ",\"paid\":" + due + "}");
            Done(t, d, landlord, tenant);
        }

        static void TickEscort(TownState t, TownSim ts, Deal d, NpcProfile guard, NpcProfile traveler, int day)
        {
            if (d.Paid >= d.Amount)
            {
                Done(t, d, guard, traveler);
                return;
            }
            if (traveler.Gold < d.Amount)
                return;
            traveler.Gold -= d.Amount;
            guard.Gold += d.Amount;
            int wid = NpcLedger.Record("transfer", "completed", traveler.Key, traveler.Name, traveler.Region, traveler.Town,
                                      "contract escort", "paid " + d.Amount + " gold to " + guard.Name, 0);
            NpcLedger.SetTarget(wid, guard);
            d.Paid = d.Amount;
            LifeState lt = NpcSimStore.Life(traveler);
            lt.Escort = guard.Key;
            NpcHandover.Dbg("H202", "contract escort", "{\"traveler\":" + NpcHandover.Q(traveler.Name) + ",\"guard\":" + NpcHandover.Q(guard.Name) +
                ",\"paid\":" + d.Amount + "}");
            Done(t, d, guard, traveler);
        }

        static int Pay(NpcProfile from, NpcProfile to, int gold, string payFrom, string why)
        {
            if (gold <= 0 || from == null || to == null)
                return 0;
            int paid = 0;
            if (payFrom == "shop" && from.HasShop)
            {
                paid = Mathf.Min(gold, from.ShopAccount);
                from.ShopAccount -= paid;
            }
            else
            {
                paid = Mathf.Min(gold, from.Gold);
                from.Gold -= paid;
            }
            if (paid <= 0)
                return 0;
            to.Gold += paid;
            int wid = NpcLedger.Record("transfer", "completed", from.Key, from.Name, from.Region, from.Town, why,
                                      "paid " + paid + " gold to " + to.Name, 0);
            NpcLedger.SetTarget(wid, to);
            return paid;
        }

        static void Done(TownState t, Deal d, NpcProfile a, NpcProfile b)
        {
            d.Status = "done";
            Shape(a, 3);
            Shape(b, 2);
            NpcWorldStore.Record(t, d.Terms + " - fulfilled.");
            NpcHandover.Dbg("H202", "contract done", "{\"kind\":" + NpcHandover.Q(d.Kind) + ",\"from\":" + NpcHandover.Q(d.FromName) +
                ",\"to\":" + NpcHandover.Q(d.ToName) + ",\"paid\":" + d.Paid + ",\"delivered\":" + d.Delivered + "}");
        }

        static void Breach(TownState t, TownSim ts, Deal d, NpcProfile from, NpcProfile to, string why, int day)
        {
            if (d.Status == "done" || d.Status == "breached" || d.Status == "refunded")
                return;
            // Reason: partial work already paid stays; unused advance goes back when the till/person can.
            int unit = d.Kind == "delivery" || d.Kind == "purchase" ? NpcPrices.Of(ts, d.Goods) : 3;
            if (d.Paid > d.Delivered * unit && from != null && to != null && d.Kind == "delivery")
            {
                int refund = Mathf.Min(d.Paid - d.Delivered * unit, from.Gold);
                if (refund > 0)
                {
                    from.Gold -= refund;
                    if (to.HasShop)
                        to.ShopAccount += refund;
                    else
                        to.Gold += refund;
                    d.Status = "refunded";
                    NpcHandover.Dbg("H202", "contract refund", "{\"kind\":" + NpcHandover.Q(d.Kind) + ",\"refund\":" + refund +
                        ",\"why\":" + NpcHandover.Q(why) + "}");
                }
            }
            if (d.Status != "refunded")
                d.Status = "breached";
            Shape(from, -4);
            Shape(to, -1);
            string text = d.Terms + " - broken (" + why + ").";
            NpcWorldStore.Record(t, text);
            if (from != null)
                NpcProfileStore.AddMemory(from, "I failed a contract: " + d.Terms);
            if (to != null)
                NpcProfileStore.AddMemory(to, "A contract failed: " + d.Terms);
            NpcHandover.Dbg("H202", "contract breach", "{\"kind\":" + NpcHandover.Q(d.Kind) + ",\"from\":" + NpcHandover.Q(d.FromName) +
                ",\"to\":" + NpcHandover.Q(d.ToName) + ",\"why\":" + NpcHandover.Q(why) + ",\"status\":" + NpcHandover.Q(d.Status) + "}");
        }

        static void Shape(NpcProfile p, int delta)
        {
            if (p == null)
                return;
            LifeState l = NpcSimStore.Life(p);
            if (l.Reliable <= 0)
                l.Reliable = 50;
            l.Reliable = Mathf.Clamp(l.Reliable + delta, 0, 100);
        }

        static int Reli(NpcProfile p)
        {
            LifeState l = NpcSimStore.Life(p);
            return l.Reliable > 0 ? l.Reliable : 50;
        }

        static NpcProfile Find(List<NpcProfile> folk, string key)
        {
            if (string.IsNullOrEmpty(key) || folk == null)
                return null;
            return folk.Find(x => x.Key == key);
        }

        static void Note(TownState t, Deal d)
        {
            NpcWorldStore.Record(t, "Contract: " + d.Terms + ".");
        }
    }
}
