// NPC Minds - household budgets (T4.09): rent, food reserve, tools, and a savings target that shapes spending.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcBudget
    {
        const int FoodReserveMeals = 2, InnRent = 6, RoomRent = 8, ToolFix = 4;

        /// <summary>One person day: pay lodging, keep meal coin aside, mend tools, chase a savings target.</summary>
        public static void Day(NpcProfile p, LifeState l, TownSim ts, List<NpcProfile> folk, System.Random rng)
        {
            if (p == null || l == null || ts == null || !SocietySim.CanAct(p) || p.Occupation == "child")
                return;
            if (l.SaveTarget <= 0)
                l.SaveTarget = 40 + (l.Ambition > 0 ? l.Ambition / 2 : 25);
            int foodNeed = FoodReserveMeals * Mathf.Max(MinFoodPrice(ts), ts.FoodPrice);
            int spentRent = PayRent(p, l, folk, ts);
            int spentTool = MendTools(p, l);
            // Reason: hold meal coin before discretionary spend so hunger is not caused by vanity purchases.
            int reserved = foodNeed + Mathf.Max(0, l.SaveTarget - p.Gold) / 4;
            int keep = Mathf.Max(foodNeed + 10, reserved);
            int over = p.Gold - keep;
            int spentLux = SpendLux(p, ts, over);
            if (spentRent > 0 || spentTool > 0 || spentLux > 0 || rng == null || rng.Next(20) == 0)
                NpcHandover.Dbg("H204", "budget day", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"gold\":" + p.Gold +
                    ",\"save\":" + l.SaveTarget + ",\"rent\":" + spentRent + ",\"tool\":" + spentTool +
                    ",\"lux\":" + spentLux + ",\"foodReserve\":" + foodNeed + "}");
        }

        static int MinFoodPrice(TownSim ts)
        {
            return ts != null ? Mathf.Max(2, ts.FoodPrice) : 3;
        }

        /// <summary>F-lux-seller: clothes/drink surplus to MarketSeller when any sell.</summary>
        static int SpendLux(NpcProfile p, TownSim ts, int over)
        {
            if (over <= 0 || p == null || ts == null)
                return 0;
            int spentLux = Mathf.Min(20, Mathf.Max(1, over / 10));
            // Reason: F-lux-seller — purse dump skipped tradesfolk; warm merchants get the custom.
            NpcProfile seller = NpcMarketPick.Among(p, NpcProfileStore.AllInTown(p.Region, p.Town), null);
            if (seller != null)
            {
                NpcLedger.Transfer(p, seller, spentLux, "household spend");
                return spentLux;
            }
            p.Gold -= spentLux;
            ts.Purse += spentLux;
            NpcLedger.Record("transfer", "completed", p.Key, p.Name, p.Region, p.Town,
                             "household spend", "spent " + spentLux + " gold on clothes and drink", 0);
            return spentLux;
        }

        /// <summary>F-lux-seller: one discretionary spend for heal.</summary>
        public static int SpendLuxNow(NpcProfile p, TownSim ts, int over)
        {
            return SpendLux(p, ts, over);
        }

        static int PayRent(NpcProfile p, LifeState l, List<NpcProfile> folk, TownSim ts)
        {
            // Reason: once a week - daily rent emptied every purse overnight.
            int day = NpcProfileStore.CurrentDay();
            if (day % 7 != 0)
                return 0;
            int due = 0;
            NpcProfile landlord = null;
            if (l.Home == "inn")
                due = InnRent;
            else if (l.Home == "homeless" || l.Home == "rough")
                due = 0;
            else if (p.HomeKey != 0 && folk != null)
            {
                // Reason: F-rent-landlord — first richer Find ignored warmth; Among picks by BallotLean.
                landlord = NpcLandlordPick.Among(p, folk, null);
                if (landlord != null)
                    due = RoomRent;
            }
            if (due <= 0 || p.Gold < due)
                return 0;
            return SettleRent(p, l, folk, ts, landlord, due);
        }

        /// <summary>F-rent-inn: settle one inn week now (heal bypasses the weekly gate).</summary>
        public static int PayInnRentNow(NpcProfile p, LifeState l, List<NpcProfile> folk, TownSim ts)
        {
            if (p == null || l == null || ts == null || l.Home != "inn" || p.Gold < InnRent)
                return 0;
            return SettleRent(p, l, folk, ts, null, InnRent);
        }

        /// <summary>F-rent-landlord: settle one room share now (heal bypasses the weekly gate).</summary>
        public static int PayRoomRentNow(NpcProfile p, LifeState l, List<NpcProfile> folk, TownSim ts)
        {
            if (p == null || l == null || ts == null || p.HomeKey == 0 || p.Gold < RoomRent)
                return 0;
            NpcProfile landlord = NpcLandlordPick.Among(p, folk, null);
            if (landlord == null)
                return 0;
            return SettleRent(p, l, folk, ts, landlord, RoomRent);
        }

        static int SettleRent(NpcProfile p, LifeState l, List<NpcProfile> folk, TownSim ts,
                              NpcProfile landlord, int due)
        {
            // Reason: F-rent-inn — inn weekly rent had no landlord and dumped to purse; pay InnPick.
            if (landlord == null && l.Home == "inn")
                landlord = NpcInnPick.Among(p, folk != null ? folk : NpcProfileStore.AllInTown(p.Region, p.Town), null);
            if (landlord != null)
            {
                NpcLedger.Transfer(p, landlord, due, "household rent");
            }
            else
            {
                p.Gold -= due;
                ts.Purse += due;
                NpcLedger.Record("transfer", "completed", p.Key, p.Name, p.Region, p.Town,
                                 "household rent", "paid " + due + " gold for lodging", 0);
            }
            return due;
        }

        static int MendTools(NpcProfile p, LifeState l)
        {
            if (l.Tool < 0 || l.Tool >= 60 || p.Gold < ToolFix)
                return 0;
            // Reason: F-tool-seller — abstract toolwright sink skipped living smiths; pay SmithPick.
            NpcProfile smith = NpcSmithPick.Among(p, NpcProfileStore.AllInTown(p.Region, p.Town), null);
            if (smith != null)
                NpcLedger.Transfer(p, smith, ToolFix, "mended tools");
            else
                NpcLedger.BoundarySpend(p, ToolFix, "toolwright", "mended tools");
            l.Tool = Mathf.Min(100, l.Tool + 25);
            return ToolFix;
        }

        /// <summary>F-tool-seller: one tool mend for heal.</summary>
        public static int MendToolsNow(NpcProfile p, LifeState l)
        {
            if (p == null || l == null)
                return 0;
            return MendTools(p, l);
        }
    }
}
