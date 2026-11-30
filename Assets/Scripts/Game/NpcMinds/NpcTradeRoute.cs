// NPC Minds - T6.02: goods sold on a trading trip arrive in the destination market.
// Route distance, wagon capacity, weather and road danger cut what gets there; food
// fills FoodStock and can pull a shortage price back down.
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game;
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
    public static class NpcTradeRoute
    {
        const int MealPerUnit = 3, MaxWagon = 4, ImportPay = 3;

        /// <summary>How many units of a planned load survive the road.</summary>
        public static int Capacity(int planned, int distance, bool robbed, bool roadBlocked, int weatherCut)
        {
            if (planned <= 0 || roadBlocked)
                return 0;
            // Reason: farther routes carry less - a short hop keeps a full wagon, a long one shrinks it.
            int cap = Mathf.Max(1, MaxWagon - distance / 12);
            int n = Mathf.Min(planned, cap);
            if (robbed)
                n = n / 2;
            n = Mathf.Max(0, n - Mathf.Max(0, weatherCut));
            return n;
        }

        /// <summary>Storm/rain/snow cost a unit; offscreen days use a light random proxy.</summary>
        public static int WeatherCut(System.Random rng)
        {
            try
            {
                WeatherManager wm = GameManager.Instance != null ? GameManager.Instance.WeatherManager : null;
                if (wm != null)
                {
                    if (wm.IsStorming)
                        return 2;
                    if (wm.IsRaining || wm.IsSnowing)
                        return 1;
                }
            }
            catch { }
            return rng != null && rng.Next(100) < 12 ? 1 : 0;
        }

        /// <summary>Map-square distance to a named town from here, or a safe default.</summary>
        public static int DistanceTo(string fromRegion, string fromTown, string toName)
        {
            if (string.IsNullOrEmpty(toName))
                return 10;
            List<NpcWorldMap.Town> near = NpcWorldMap.Near(fromRegion, fromTown, 8, 80);
            for (int i = 0; i < near.Count; i++)
                if (near[i].Name == toName)
                    return Mathf.Max(1, near[i].Distance);
            return 16;
        }

        /// <summary>Apply road cuts then put surviving units into the destination market or a shop.</summary>
        public static int Deliver(List<string> planned, string destRegion, string destTown,
                                  int distance, bool robbed, System.Random rng, out int sold, out int wares)
        {
            sold = 0;
            wares = 0;
            TownSim dest = NpcSimStore.Town(destRegion, destTown);
            if (dest == null || planned == null || planned.Count == 0)
                return 0;
            int weather = WeatherCut(rng);
            bool blocked = NpcProperty.RoadBlocked(dest);
            sold = Capacity(planned.Count, distance, robbed, blocked, weather);
            int foodIn = 0;
            for (int i = 0; i < sold && i < planned.Count; i++)
            {
                string kind = Kind(planned[i]);
                if (IsFood(kind))
                {
                    int pay = Mathf.Min(ImportPay, Mathf.Max(0, dest.Purse));
                    if (pay > 0)
                        dest.Purse -= pay;
                    dest.FoodStock += MealPerUnit;
                    foodIn += MealPerUnit;
                }
                else
                {
                    StockShop(destRegion, destTown, kind);
                    wares++;
                }
            }
            if (foodIn > 0)
                RecoverPrice(dest);
            TownState t = NpcWorldStore.Town(destRegion, destTown);
            if ((foodIn > 0 || wares > 0) && t != null)
            {
                string note = "Wagons brought " + foodIn + " meals and " + wares + " wares into the market of " + destTown;
                if (weather > 0)
                    note += " - weather took its toll on the load";
                if (robbed)
                    note += " after a robbery on the road";
                if (blocked)
                    note += " (road danger cut the rest)";
                NpcWorldStore.Record(t, note + ".");
            }
            NpcHandover.Dbg("H226", "trade deliver", "{\"town\":" + NpcHandover.Q(destTown) +
                ",\"dist\":" + distance + ",\"planned\":" + planned.Count + ",\"arrive\":" + sold +
                ",\"food\":" + foodIn + ",\"wares\":" + wares + ",\"robbed\":" + NpcHandover.B(robbed) +
                ",\"blocked\":" + NpcHandover.B(blocked) + ",\"weather\":" + weather +
                ",\"stock\":" + dest.FoodStock + ",\"price\":" + dest.FoodPrice + "}");
            return foodIn;
        }

        /// <summary>Shortage eased by import: price steps down toward a fair floor.</summary>
        public static void RecoverPrice(TownSim ts)
        {
            if (ts == null || ts.FoodPrice <= 4)
                return;
            // Reason: each wagon of food that arrives softens a dear market - not a crash to floor.
            ts.FoodPrice = Mathf.Max(4, ts.FoodPrice - 2);
        }

        /// <summary>T6.02 / CONNECT: force a shortage, deliver a wagon, check stock rose and price fell.</summary>
        public static string TestShortageImport()
        {
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            TownState here = NpcWorldStore.Town(gps.CurrentRegionName, gps.CurrentLocation.Name);
            List<NpcWorldMap.Town> near = NpcWorldMap.Near(here.Region, here.Town, 4);
            if (near.Count == 0)
                return "no nearby town";
            NpcWorldMap.Town destMap = near[0];
            TownSim dest = NpcSimStore.Town(destMap.Region, destMap.Name);
            if (dest.FoodStock < 0)
                NpcEconomy.Setup(dest, 20);
            int wasStock = dest.FoodStock;
            int wasPrice = dest.FoodPrice;
            // Reason: CONNECT shortage = dear market with thin stock before the wagon arrives.
            dest.FoodStock = 4;
            dest.FoodPrice = 12;
            dest.Purse = Mathf.Max(dest.Purse, 40);
            dest.Blocked = "";
            bool shortOk = dest.FoodStock <= 4 && dest.FoodPrice >= 12;
            var units = new List<string> { "plant", "plant", "creature", "clothing" };
            var rng = new System.Random(NpcWorldStore.Today() * 17 + destMap.Name.GetHashCode());
            int sold, wares;
            int food = Deliver(units, destMap.Region, destMap.Name, destMap.Distance, false, rng, out sold, out wares);
            bool importOk = food > 0 && sold > 0 && dest.FoodStock > 4;
            bool recoverOk = dest.FoodPrice < 12;
            bool ok = shortOk && importOk && recoverOk;
            NpcSimStore.MarkDirty();
            NpcHandover.Dbg("H226", "trade market test", "{\"dest\":" + NpcHandover.Q(destMap.Name) +
                ",\"wasStock\":" + wasStock + ",\"wasPrice\":" + wasPrice +
                ",\"stock\":" + dest.FoodStock + ",\"price\":" + dest.FoodPrice +
                ",\"sold\":" + sold + ",\"food\":" + food + ",\"wares\":" + wares +
                ",\"ok\":" + NpcHandover.B(ok) + "}");
            string result = "short=" + shortOk + " import=" + importOk + " recover=" + recoverOk +
                            " dest=" + destMap.Name + " sold=" + sold + " food=" + food +
                            " stock=" + dest.FoodStock + " price=" + dest.FoodPrice + " ok=" + ok;
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "shortage_test.txt"), result);
            }
            catch { }
            return result;
        }

        static int StockShop(string region, string town, string kind)
        {
            List<NpcProfile> folk = NpcProfileStore.AllInTown(region, town);
            if (folk == null)
                return 0;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || !p.HasShop || !SocietySim.CanAct(p))
                    continue;
                if (NpcInventory.Add(p, kind, 1) > 0)
                    return 1;
            }
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || p.Occupation != "merchant" || !SocietySim.CanAct(p))
                    continue;
                if (NpcInventory.Add(p, kind, 1) > 0)
                    return 1;
            }
            return 0;
        }

        static bool IsFood(string kind)
        {
            return kind == "plant" || kind == "creature" || kind == "potion";
        }

        static string Kind(string entry)
        {
            if (string.IsNullOrEmpty(entry))
                return "";
            int c = entry.IndexOf(':');
            return c > 0 ? entry.Substring(0, c) : entry;
        }
    }
}
