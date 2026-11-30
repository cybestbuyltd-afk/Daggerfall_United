// NPC Minds - supply chain scenario (T4.11): grower -> processor -> seller with conserved coin over days.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcChain
    {
        /// <summary>Each town day: move one step along grower→processor→shop; log coin conservation.</summary>
        public static void Day(TownState t, TownSim ts, List<NpcProfile> folk, int day, System.Random rng)
        {
            if (ts == null || folk == null || folk.Count < 3)
                return;
            // Reason: F-chain-grower — Ambition/Skill picks the chain roles, not list-first farmer/cook/shop.
            NpcProfile grower = NpcChainGrowerPick.AmongGrowers(folk);
            NpcProfile proc = NpcChainGrowerPick.AmongProcs(folk);
            NpcProfile seller = NpcChainGrowerPick.AmongSellers(folk);
            if (grower == null || proc == null || seller == null)
                return;
            int coinBefore = Coin(ts, folk);
            string step = "";
            // Reason: three beats of the chain - harvest, process, stock the stall - one beat each day.
            int beat = day % 3;
            if (beat == 0)
            {
                string kind = NpcInventory.MainKind(grower.Occupation);
                if (string.IsNullOrEmpty(kind))
                    kind = "plant";
                int n = NpcInventory.Add(grower, kind, 1);
                if (n > 0)
                    step = "grow " + kind;
            }
            else if (beat == 1)
            {
                string raw = NpcInventory.FirstKind(grower);
                if (!string.IsNullOrEmpty(raw) && NpcInventory.Count(grower, raw) > 0)
                {
                    NpcInventory.Take(grower, raw, 1);
                    string outKind = NpcInventory.MainKind(proc.Occupation);
                    if (string.IsNullOrEmpty(outKind))
                        outKind = "potion";
                    NpcInventory.Add(proc, outKind, 1);
                    int pay = NpcPrices.Of(ts, raw);
                    if (proc.Gold >= pay)
                    {
                        proc.Gold -= pay;
                        grower.Gold += pay;
                        int wid = NpcLedger.Record("transfer", "completed", proc.Key, proc.Name, proc.Region, proc.Town,
                                                  "chain buy", "paid " + pay + " gold to " + grower.Name, 0);
                        NpcLedger.SetTarget(wid, grower);
                    }
                    step = "process " + raw + "->" + outKind;
                }
            }
            else
            {
                string good = NpcInventory.FirstKind(proc);
                if (!string.IsNullOrEmpty(good) && NpcInventory.Count(proc, good) > 0)
                {
                    NpcInventory.Take(proc, good, 1);
                    NpcInventory.Add(seller, good, 1);
                    int pay = NpcPrices.Of(ts, good);
                    if (seller.HasShop && seller.ShopAccount >= pay)
                    {
                        seller.ShopAccount -= pay;
                        proc.Gold += pay;
                        int wid = NpcLedger.Record("transfer", "completed", seller.Key, seller.ShopName, seller.Region, seller.Town,
                                                  "chain stock", "paid " + pay + " gold to " + proc.Name, 0);
                        NpcLedger.SetTarget(wid, proc);
                    }
                    else if (seller.Gold >= pay)
                    {
                        seller.Gold -= pay;
                        proc.Gold += pay;
                        int wid = NpcLedger.Record("transfer", "completed", seller.Key, seller.Name, seller.Region, seller.Town,
                                                  "chain stock", "paid " + pay + " gold to " + proc.Name, 0);
                        NpcLedger.SetTarget(wid, proc);
                    }
                    step = "sell " + good;
                }
            }
            int coinAfter = Coin(ts, folk);
            // Reason: closed transfers only move coin between parties - town coin total should match before/after.
            if (!string.IsNullOrEmpty(step) || (rng != null && rng.Next(10) == 0))
                NpcHandover.Dbg("H206", "supply chain", "{\"town\":" + NpcHandover.Q(t.Town) + ",\"day\":" + day +
                    ",\"grower\":" + NpcHandover.Q(grower.Name) + ",\"proc\":" + NpcHandover.Q(proc.Name) +
                    ",\"seller\":" + NpcHandover.Q(seller.Name) + ",\"step\":" + NpcHandover.Q(step) +
                    ",\"coinBefore\":" + coinBefore + ",\"coinAfter\":" + coinAfter +
                    ",\"delta\":" + (coinAfter - coinBefore) + "}");
        }

        static int Coin(TownSim ts, List<NpcProfile> folk)
        {
            int g = ts != null ? Mathf.Max(0, ts.Purse) : 0;
            if (folk != null)
                foreach (NpcProfile p in folk)
                {
                    g += p.Gold;
                    if (p.HasShop)
                        g += Mathf.Max(0, p.ShopAccount);
                }
            return g;
        }
    }
}
