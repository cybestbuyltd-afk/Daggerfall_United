// NPC Minds - T6.07 / T3.11: news from another town arrives only after the road-time for that distance.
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
    public static class NpcNewsTravel
    {
        const int MinDays = 1, MaxDays = 7;

        /// <summary>Days for word to travel from one town to another (map squares / 4).</summary>
        public static int Delay(string region, string fromTown, string toTown)
        {
            if (string.IsNullOrEmpty(fromTown) || fromTown == toTown)
                return 0;
            List<NpcWorldMap.Town> near = NpcWorldMap.Near(region, toTown, 12, 80);
            for (int i = 0; i < near.Count; i++)
                if (near[i].Name == fromTown)
                    return Mathf.Clamp(near[i].Distance / 4, MinDays, MaxDays);
            return MaxDays;
        }

        /// <summary>Parse "Day N: ..." prefix; -1 if missing.</summary>
        public static int NewsDay(string tagged)
        {
            if (string.IsNullOrEmpty(tagged) || !tagged.StartsWith("Day "))
                return -1;
            int colon = tagged.IndexOf(':');
            if (colon < 5)
                return -1;
            int day;
            return int.TryParse(tagged.Substring(4, colon - 4).Trim(), out day) ? day : -1;
        }

        /// <summary>True when a listener in toTown can already have heard news that left fromTown on newsDay.</summary>
        public static bool Arrived(string region, string fromTown, string toTown, int newsDay, int today)
        {
            if (newsDay < 0)
                return true;
            return today >= newsDay + Delay(region, fromTown, toTown);
        }

        /// <summary>T6.07: post news in A; B must not hear same day; after delay it does.</summary>
        public static string TestTravel()
        {
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            if (gps == null || !gps.CurrentLocation.Loaded)
                return "no town";
            string region = gps.CurrentRegionName, here = gps.CurrentLocation.Name;
            List<NpcWorldMap.Town> near = NpcWorldMap.Near(region, here, 4);
            if (near.Count == 0)
                return "no neighbor";
            NpcWorldMap.Town other = near[0];
            int today = NpcWorldStore.Today();
            string marker = "TEST news travel marker " + today + "-" + other.Name;
            NpcWorldStore.AddNews(region, other.Name, marker);
            int delay = Delay(region, other.Name, here);
            bool early = !Heard(region, here, marker);
            // Reason: temporarily pretend enough days passed by checking Arrived with a future today.
            bool lateOk = Arrived(region, other.Name, here, today, today + delay);
            bool ok = early && lateOk && delay >= MinDays;
            NpcHandover.Dbg("H231", "news travel test", "{\"from\":" + NpcHandover.Q(other.Name) +
                ",\"to\":" + NpcHandover.Q(here) + ",\"delay\":" + delay +
                ",\"earlyBlocked\":" + NpcHandover.B(early) + ",\"afterDelay\":" + NpcHandover.B(lateOk) +
                ",\"ok\":" + NpcHandover.B(ok) + "}");
            return "from=" + other.Name + " delay=" + delay + " earlyBlocked=" + early +
                   " afterDelay=" + lateOk + " ok=" + ok;
        }

        static bool Heard(string region, string town, string marker)
        {
            List<string> news = NpcWorldStore.NewsFor(region, town, 20);
            for (int i = 0; i < news.Count; i++)
                if (news[i].Contains(marker))
                    return true;
            return false;
        }
    }
}
