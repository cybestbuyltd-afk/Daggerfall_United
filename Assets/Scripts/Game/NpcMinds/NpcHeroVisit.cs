// NPC Minds - the rival agent of the Emperor comes to town (Living World: Heroes).
// The agent travels the Bay on the map. When their road brings them to this town, the town's own people host
// them: an innkeeper gives them a room and is paid out of the agent's own purse, remembers the guest, and the
// town records the coming and the going. Nobody is placed in the street; the agent is a guest at the inn.
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.Utility;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace NpcMinds
{
    public static class NpcHeroVisit
    {
        const int Room = 10;            // gold for a room and a meal

        /// <summary>One town day: the agent arrives, stays, or has gone.</summary>
        public static void Day(TownState t, List<NpcProfile> folk, int day)
        {
            if (t == null || folk == null)
                return;
            LivingHeroes.AgentNow a = LivingHeroes.Agent();
            string guest = Guest(t);
            bool here = a != null && a.Life != "Dead" && Here(t, a);
            if (here && guest != a.Name)
            {
                NpcProfile keeper = Keeper(folk, day);
                int paid = keeper != null ? LivingHeroes.Spend(Room) : 0;
                if (paid > 0)
                    NpcLedger.BoundaryGain(keeper, paid, a.Name + ", a traveller", "a room and a meal");
                if (keeper != null)
                    NpcProfileStore.AddMemory(keeper, a.Name + ", an agent of the Emperor, took a room with me" +
                        (paid > 0 ? " and paid " + paid + " gold" : "") + (a.Goal.Length > 0 && a.Goal != t.Town ? "; their road goes on to " + a.Goal : "") + ".");
                NpcWorldStore.AddEvent(t, Came(t, a.Name) + (keeper != null ? " " + keeper.Name + " gave them a room" + (paid > 0 ? " for " + paid + " gold." : ".") : ""));
                NpcWorldStore.AddNews(t.Region, t.Town, a.Name + ", an agent of the Emperor, stayed in " + t.Town + ".");
                NpcProfileStore.MarkDirty();
                return;
            }
            if (!here && guest.Length > 0)
                NpcWorldStore.AddEvent(t, guest + ", the agent of the Emperor, left " + t.Town + ".");
        }

        static string Came(TownState t, string name)
        {
            return name + ", an agent of the Emperor, came to " + t.Town + ".";
        }

        // The agent the town's record says is staying here now ("" = none).
        static string Guest(TownState t)
        {
            string came = ", an agent of the Emperor, came to " + t.Town + ".";
            string left = ", the agent of the Emperor, left " + t.Town + ".";
            for (int i = t.Journal.Count - 1; i >= 0; i--)
            {
                string e = t.Journal[i];
                if (e.Contains(left))
                    return "";
                int at = e.IndexOf(came);
                if (at < 0)
                    continue;
                int bar = e.IndexOf('|');
                return e.Substring(bar + 1, at - bar - 1);
            }
            return "";
        }

        static NpcProfile Keeper(List<NpcProfile> folk, int day)
        {
            var keepers = folk.FindAll(p => p != null && SocietySim.CanAct(p) && (p.Occupation == "innkeeper" || p.Occupation == "cook"));
            return keepers.Count == 0 ? null : keepers[day % keepers.Count];
        }

        static bool Here(TownState t, LivingHeroes.AgentNow a)
        {
            int x, y;
            return Pixel(t.Region, t.Town, out x, out y) && x == a.MapX && y == a.MapY;
        }

        // The town's place on the map of the Bay.
        static bool Pixel(string region, string town, out int x, out int y)
        {
            x = y = -1;
            DFLocation loc;
            if (DaggerfallUnity.Instance == null || !DaggerfallUnity.Instance.ContentReader.GetLocation(region, town, out loc))
                return false;
            DFPosition p = MapsFile.LongitudeLatitudeToMapPixel(loc.MapTableData.Longitude, loc.MapTableData.Latitude);
            x = p.X;
            y = p.Y;
            return true;
        }

        /// <summary>The picture test: where the agent is, how far from this town, and who would host them. Nothing is changed.</summary>
        public static string Test(string region, string town)
        {
            TownState t = NpcWorldStore.Town(region, town);
            List<NpcProfile> folk = NpcProfileStore.AllInTown(region, town);
            if (t == null || folk == null || folk.Count == 0)
                return "no town";
            LivingHeroes.AgentNow a = LivingHeroes.Agent();
            if (a == null)
                return "ok=False no agent";
            int x, y;
            bool placed = Pixel(region, town, out x, out y);
            NpcProfile keeper = Keeper(folk, NpcWorldStore.Today());
            return "ok=" + placed + " agent=" + a.Name + " level " + a.Level + ", " + a.Gold + " gold, " + (a.Life.Length > 0 ? a.Life : "alive") +
                   ", doing: " + a.Activity + ", bound for " + a.Goal + " | at map " + a.MapX + "," + a.MapY + ", this town at " + x + "," + y +
                   " (" + (System.Math.Abs(a.MapX - x) + System.Math.Abs(a.MapY - y)) + " away) | here now=" + Here(t, a) + " | guest on record: " + (Guest(t).Length > 0 ? Guest(t) : "none") +
                   " | would be hosted by " + (keeper != null ? keeper.Name + " for " + System.Math.Min(Room, a.Gold) + " gold" : "nobody");
        }
    }
}