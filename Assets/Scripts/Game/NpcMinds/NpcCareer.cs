// NPC Minds - careers (T4.12): seek work, change trade, hire on, open a stall when skill and coin allow.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcCareer
    {
        static readonly string[] Trades = {
            "farmer", "fisher", "hunter", "cook", "weaver", "tailor", "smith", "merchant",
            "herbalist", "alchemist", "carpenter", "labourer", "miner"
        };

        /// <summary>One person day: idle folk seek hire or change trade; savers may open a shop.</summary>
        public static void Day(NpcProfile p, LifeState l, List<NpcProfile> folk, TownState t, System.Random rng)
        {
            if (p == null || l == null || !SocietySim.CanAct(p) || p.Occupation == "child" || p.Occupation == "guard")
                return;
            if (NpcBusiness.Employed(p) || p.HasShop)
                return;
            // Reason: F-career-hire — first TryHire shop ignored HireScore; warm shops hire first.
            if (l.IdleDays >= 3 && folk != null && rng != null && rng.Next(2) == 0)
            {
                NpcProfile shop = NpcShopHirePick.Among(p, folk, p.Occupation, rng);
                if (shop != null)
                {
                    int wage = NpcEconomy.DayWage(p.Occupation);
                    if (wage < 5)
                        wage = 5;
                    if (NpcBusiness.TryHire(shop, p, wage))
                    {
                        NpcHandover.Dbg("H207", "career hire", "{\"npc\":" + NpcHandover.Q(p.Name) +
                            ",\"shop\":" + NpcHandover.Q(shop.ShopName) + ",\"wage\":" + wage + ",\"idle\":" + l.IdleDays + "}");
                        return;
                    }
                }
            }
            // Reason: still idle and ambitious -> change to a trade the town needs.
            if (l.IdleDays >= 5 && l.Ambition >= 45 && rng != null && rng.Next(3) == 0)
            {
                string was = p.Occupation ?? "";
                string next = PickTrade(folk, was, rng);
                if (!string.IsNullOrEmpty(next) && next != was)
                {
                    p.Occupation = next;
                    l.Xp = Mathf.Max(0, l.Xp / 2);
                    l.IdleDays = 0;
                    NpcProfileStore.AddMemory(p, "I left being " + NpcWords.A(was) + " and took up work as " + NpcWords.A(next) + ".");
                    if (t != null)
                        NpcWorldStore.Record(t, p.Name + " changed trade from " + was + " to " + next + ".");
                    NpcHandover.Dbg("H207", "career change", "{\"npc\":" + NpcHandover.Q(p.Name) +
                        ",\"from\":" + NpcHandover.Q(was) + ",\"to\":" + NpcHandover.Q(next) + "}");
                    return;
                }
            }
            // Reason: skill + coin open a stall (SocietySim also opens; this catches ambitious savers earlier).
            if (!p.HasShop && p.Gold >= 250 && p.Goods != null && p.Goods.Count >= 2 && l.Xp >= 20 &&
                l.Ambition >= 55 && rng != null && rng.Next(8) == 0)
            {
                p.HasShop = true;
                // Reason: F-stall-seller — abstract shop-setup sink skipped builders; pay SmithPick.
                PayStallSetup(p, folk);
                p.ShopName = p.Name + "'s stall";
                NpcBusiness.Opened(p);
                NpcProfileStore.AddMemory(p, "I opened " + p.ShopName + " with my savings.");
                if (t != null)
                    NpcWorldStore.Record(t, p.Name + " opened " + p.ShopName + ".");
                NpcHandover.Dbg("H207", "career shop", "{\"npc\":" + NpcHandover.Q(p.Name) +
                    ",\"shop\":" + NpcHandover.Q(p.ShopName) + ",\"gold\":" + p.Gold + ",\"xp\":" + l.Xp + "}");
            }
        }

        const int StallSetup = 150;

        /// <summary>F-stall-seller: pay a living builder for stall setup, else boundary sink.</summary>
        public static int PayStallSetup(NpcProfile p, List<NpcProfile> folk)
        {
            if (p == null || p.Gold < StallSetup)
                return 0;
            NpcProfile hand = NpcSmithPick.AmongBuilders(p, folk != null ? folk : NpcProfileStore.AllInTown(p.Region, p.Town), null);
            if (hand != null)
            {
                NpcLedger.Transfer(p, hand, StallSetup, "opened a stall");
                return StallSetup;
            }
            NpcLedger.BoundarySpend(p, StallSetup, "shop setup", "opened a stall");
            return StallSetup;
        }

        static string PickTrade(List<NpcProfile> folk, string avoid, System.Random rng)
        {
            var counts = new Dictionary<string, int>();
            foreach (string j in Trades)
                counts[j] = 0;
            if (folk != null)
                foreach (NpcProfile p in folk)
                {
                    string j = p.Occupation ?? "";
                    if (counts.ContainsKey(j))
                        counts[j] = counts[j] + 1;
                }
            string best = Trades[rng.Next(Trades.Length)];
            int least = 999;
            foreach (KeyValuePair<string, int> kv in counts)
            {
                if (kv.Key == avoid)
                    continue;
                if (kv.Value < least)
                {
                    least = kv.Value;
                    best = kv.Key;
                }
            }
            return best;
        }
    }
}
