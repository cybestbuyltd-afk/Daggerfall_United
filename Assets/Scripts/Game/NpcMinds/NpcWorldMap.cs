// NPC Minds - every real town of the Iliac Bay, read once from the game's own map file, so people can move to (and
// come from) real towns in any region - never invented places. Distances are in map squares.
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;

namespace NpcMinds
{
    public static class NpcWorldMap
    {
        public class Town
        {
            public string Name, Region;
            public int X, Y;
            public int Distance;
        }

        static List<Town> all;

        static void Load()
        {
            if (all != null)
                return;
            all = new List<Town>();
            MapsFile maps = DaggerfallUnity.Instance.ContentReader.MapFileReader;
            for (int r = 0; r < maps.RegionCount; r++)
            {
                DFRegion region = maps.GetRegion(r);
                if (region.MapTable == null || region.MapNames == null)
                    continue;
                string regionName = maps.GetRegionName(r);
                int count = Mathf.Min(region.MapTable.Length, region.MapNames.Length);
                for (int i = 0; i < count; i++)
                {
                    DFRegion.LocationTypes t = region.MapTable[i].LocationType;
                    if (t != DFRegion.LocationTypes.TownCity && t != DFRegion.LocationTypes.TownHamlet && t != DFRegion.LocationTypes.TownVillage)
                        continue;
                    var at = MapsFile.LongitudeLatitudeToMapPixel(region.MapTable[i].Longitude, region.MapTable[i].Latitude);
                    all.Add(new Town { Name = region.MapNames[i], Region = regionName, X = at.X, Y = at.Y });
                }
            }
        }

        /// <summary>The real town of this name (in this region first), or null.</summary>
        public static Town At(string region, string town)
        {
            try
            {
                Load();
            }
            catch (System.Exception)
            {
                return null;
            }
            return all.Find(x => x.Name == town && x.Region == region) ?? all.Find(x => x.Name == town);
        }

        /// <summary>Real towns nearest to this one (any region), nearest first, within maxDistance map squares.</summary>
        public static List<Town> Near(string region, string town, int max, int maxDistance = 40)
        {
            var found = new List<Town>();
            try
            {
                Load();
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("NPC Minds world map: " + ex.Message);
                return found;
            }
            Town me = all.Find(x => x.Name == town && x.Region == region) ?? all.Find(x => x.Name == town);
            if (me == null)
                return found;
            foreach (Town o in all)
            {
                if (o == me)
                    continue;
                int d = Mathf.Max(Mathf.Abs(o.X - me.X), Mathf.Abs(o.Y - me.Y));
                if (d > maxDistance)
                    continue;
                found.Add(new Town { Name = o.Name, Region = o.Region, X = o.X, Y = o.Y, Distance = d });
            }
            found.Sort((a, b) => a.Distance.CompareTo(b.Distance));
            if (found.Count > max)
                found.RemoveRange(max, found.Count - max);
            return found;
        }

        /// <summary>Real towns within reach map squares of a map square, nearest first.</summary>
        public static List<Town> Around(int x, int y, int reach)
        {
            var found = new List<Town>();
            try
            {
                Load();
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("NPC Minds world map: " + ex.Message);
                return found;
            }
            foreach (Town o in all)
            {
                int d = Mathf.Max(Mathf.Abs(o.X - x), Mathf.Abs(o.Y - y));
                if (d <= reach)
                    found.Add(new Town { Name = o.Name, Region = o.Region, X = o.X, Y = o.Y, Distance = d });
            }
            found.Sort((a, b) => a.Distance.CompareTo(b.Distance));
            return found;
        }

        /// <summary>"Daggerfall" or "Shedungent (in Daggerfall)" when the town lies in another region.</summary>
        public static string Label(Town t, string homeRegion)
        {
            return t.Region == homeRegion ? t.Name : t.Name + " (in " + t.Region + ")";
        }
    }
}
