// NPC Minds - the danger of a road (Living World: Life, the journeys).
// The pack fills the roads with its own travellers and raiders; here the people on the road are the town's own
// traders, escorts and family visitors (NpcTrips). What is taken from the pack is its rule that a road is as
// dangerous as the country it crosses: settled land is safe, savage land is not. The land is read from the same
// history the pack reads. A trader's chance of being robbed follows it, and traders know which roads are bad.
using System.Collections.Generic;
using System.Text;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcRoad
    {
        /// <summary>How dangerous the country between two towns is, 0 to 100; -1 when the land is not known.</summary>
        public static int Danger(string region, string town, string toRegion, string toTown)
        {
            NpcWorldMap.Town a = NpcWorldMap.At(region, town), b = NpcWorldMap.At(string.IsNullOrEmpty(toRegion) ? region : toRegion, toTown);
            if (a == null || b == null)
                return -1;
            // Reason: the road is judged where it is farthest from both towns' walls - half way.
            float[] land = LivingLegends.Land((a.X + b.X) / 2, (a.Y + b.Y) / 2);
            if (land == null || land.Length < 8)
                return -1;
            return Mathf.Clamp(Mathf.RoundToInt(land[7] * 100f), 0, 100);
        }

        /// <summary>The chance of robbers on this road: halved in the safest country, doubled in the worst.</summary>
        public static int Adjust(int risk, string region, string town, string toRegion, string toTown)
        {
            int danger = Danger(region, town, toRegion, toTown);
            if (danger < 0)
                return risk;
            int now = Mathf.Max(1, risk * (50 + danger * 3 / 2) / 100);
            // #region agent log
            NpcHandover.Dbg("H313", "road danger", "{\"from\":" + NpcHandover.Q(town) + ",\"to\":" + NpcHandover.Q(toTown) + ",\"danger\":" + danger + ",\"risk\":" + risk + ",\"now\":" + now + "}");
            // #endregion
            return now;
        }

        static string Word(int danger)
        {
            return danger >= 67 ? "wild and dangerous country" : danger >= 34 ? "country where one keeps watch" : "settled, safe country";
        }

        /// <summary>Prompt: those who travel for their living know their roads.</summary>
        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            if (p == null || !(p.Occupation == "merchant" || p.Occupation == "guard" || p.Occupation == "hunter" || NpcSimStore.Life(p).TripTown.Length > 0))
                return;
            string roads = "";
            foreach (NpcWorldMap.Town to in NpcWorldMap.Near(p.Region, p.Town, 3))
            {
                int danger = Danger(p.Region, p.Town, to.Region, to.Name);
                if (danger >= 0)
                    roads += (roads.Length > 0 ? "; " : "") + "the road to " + to.Name + " crosses " + Word(danger);
            }
            if (roads.Length > 0)
                sb.Append("THE ROADS (you know them): ").Append(roads).Append(".\n");
        }

        /// <summary>The picture test. Nothing is changed.</summary>
        public static string Test(string region, string town)
        {
            List<NpcWorldMap.Town> near = NpcWorldMap.Near(region, town, 4);
            string roads = "";
            bool known = near.Count > 0;
            foreach (NpcWorldMap.Town to in near)
            {
                int danger = Danger(region, town, to.Region, to.Name);
                known &= danger >= 0;
                roads += (roads.Length > 0 ? " ; " : "") + to.Name + " (" + to.Distance + " squares): danger " + danger + ", " + (danger >= 0 ? Word(danger) : "unknown") +
                         ", robbers 8% -> " + Adjust(8, region, town, to.Region, to.Name) + "%";
            }
            int away = 0;
            List<NpcProfile> folk = NpcProfileStore.AllInTown(region, town);
            if (folk != null)
                foreach (NpcProfile p in folk)
                    if (p != null && p.Status == NpcTrips.Visiting)
                        away++;
            return "ok=" + known + " roads from " + town + ": " + (roads.Length > 0 ? roads : "no town near") + " | of this town on the road now: " + away;
        }
    }
}