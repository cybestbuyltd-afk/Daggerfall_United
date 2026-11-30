// NPC Minds - every working adult has a workplace: a town building by trade, or an outdoor area (fields, woods, coast).
// Reason: only building staff had a real workplace; house folk said "at work as a smith" with nowhere to go, and the AI
// invented mines/farms that could not be marked. T2.02 stores WorkKey / WorkPlace so Bio, find-person and walk-to-work
// all read the same place.
using System.Collections.Generic;
using System.Text;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Utility;
using UnityEngine;
using DaggerfallConnect;

namespace NpcMinds
{
    public static class NpcWorkplace
    {
        public const int Cap = 6;                 // adults sharing one shop / hall
        const int MaxMineSquares = 12, CoastSquares = 2, OceanClimate = 223;
        const string Fallback = "labourer";

        // Reason: preferred building kinds per job (first match in town wins); outdoor jobs stay off this list.
        static readonly Dictionary<string, DFLocation.BuildingTypes[]> JobBuildings = new Dictionary<string, DFLocation.BuildingTypes[]>
        {
            { "alchemist", new[] { DFLocation.BuildingTypes.Alchemist } },
            { "smith", new[] { DFLocation.BuildingTypes.Armorer, DFLocation.BuildingTypes.WeaponSmith } },
            { "banker", new[] { DFLocation.BuildingTypes.Bank } },
            { "scholar", new[] { DFLocation.BuildingTypes.Library, DFLocation.BuildingTypes.Bookseller } },
            { "tailor", new[] { DFLocation.BuildingTypes.ClothingStore } },
            { "carpenter", new[] { DFLocation.BuildingTypes.FurnitureStore } },
            { "jeweller", new[] { DFLocation.BuildingTypes.GemStore } },
            { "merchant", new[] { DFLocation.BuildingTypes.GeneralStore, DFLocation.BuildingTypes.PawnShop } },
            { "guild member", new[] { DFLocation.BuildingTypes.GuildHall } },
            { "priest", new[] { DFLocation.BuildingTypes.Temple } },
            { "innkeeper", new[] { DFLocation.BuildingTypes.Tavern } },
            { "cook", new[] { DFLocation.BuildingTypes.Tavern } },
            { "courtier", new[] { DFLocation.BuildingTypes.Palace } },
            { "weaver", new[] { DFLocation.BuildingTypes.ClothingStore } },
        };

        static readonly Dictionary<string, string> Outdoor = new Dictionary<string, string>
        {
            { "farmer", "the fields near {0}" },
            { "hunter", "the woods near {0}" },
            { "herbalist", "the wilds near {0}" },
            { "fisher", "the coast near {0}" },
            { "labourer", "the streets of {0}" },
            { "guard", "the streets of {0}" },
            { "thief", "the streets of {0}" },
            { "adventurer", "the road near {0}" },
        };

        /// <summary>The real mine this miner works, or null (also for any other job).</summary>
        public static NpcWorldPlaces.Place Of(NpcProfile p)
        {
            if (p == null || p.Occupation != "miner")
                return null;
            NpcWorldPlaces.Place mine = NpcWorldPlaces.NearestOfKind("mine");
            return mine != null && mine.Distance <= MaxMineSquares ? mine : null;
        }

        /// <summary>Human label of where they work (building name or outdoor area), or "" if unset.</summary>
        public static string Label(NpcProfile p)
        {
            if (p == null)
                return "";
            if (p.WorkKey != 0 && !string.IsNullOrEmpty(p.WorkName))
                return p.WorkName;
            return p.WorkPlace ?? "";
        }

        /// <summary>True when a working adult still has no building and no outdoor place.</summary>
        public static bool NeedsPlace(NpcProfile p)
        {
            return p != null && p.Occupation != "child" && p.Status != "dead" && p.Status != "exiled" &&
                   p.WorkKey == 0 && string.IsNullOrEmpty(p.WorkPlace);
        }

        /// <summary>Prompt: where they really work. Odd jobs (miner with no mine, fisher inland) are changed first.</summary>
        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            if (p == null || !InTown(p))
                return;
            Fit(p);
            Ensure(p);
            string where = Label(p);
            if (!string.IsNullOrEmpty(where))
                sb.Append("Your workplace is ").Append(where).Append(". Name that place when asked where you work; do not invent another.\n");
            NpcWorldPlaces.Place mine = Of(p);
            if (mine != null)
                sb.Append("You work the mine at ").Append(mine.Name).Append(" (").Append(NpcWorldPlaces.Far(mine.Distance)).Append(' ')
                  .Append(mine.Way).Append(") - a real place on the map; it is deep and dangerous, folk say things lurk below. ")
                  .Append("Call it by that exact name, and set show_way to it when the player wants to go there.\n");
            else if (p.Occupation == "fisher" && !string.IsNullOrEmpty(where))
                sb.Append("You fish the sea off the coast near ").Append(p.Town).Append(".\n");
            sb.Append("Never name a mine, farm, mill, camp or other workplace outside town that is not among the real places you know.\n");
        }

        /// <summary>Bio line so every working adult shows a workplace.</summary>
        public static void BioRows(NpcProfile p, List<string> rows)
        {
            if (p == null || p.Occupation == "child")
                return;
            Fit(p);
            Ensure(p);
            string where = Label(p);
            rows.Add("- Workplace: " + (string.IsNullOrEmpty(where) ? "(none yet)" : where));
        }

        /// <summary>A miner with no mine near, or a fisher far from the sea, takes up other work (bio follows).</summary>
        public static void Fit(NpcProfile p)
        {
            if (p == null || !InTown(p))
                return;
            bool wrong = (p.Occupation == "miner" && Of(p) == null) || (p.Occupation == "fisher" && !Coastal());
            if (!wrong)
                return;
            string old = p.Occupation;
            p.Occupation = Fallback;
            Clear(p);
            if (!string.IsNullOrEmpty(p.Bio))
                p.Bio = p.Bio.Replace(" " + old + " ", " " + Fallback + " ");
            NpcProfileStore.MarkDirty(); // Reason: Fit runs while settling folk; Save was a Profiles hitch.
        }

        /// <summary>Gives every working adult a workplace. Call while the player is in that town.</summary>
        public static void Settle(TownState t, List<NpcProfile> folk, out int placed, out int outdoor, out int missing)
        {
            placed = 0;
            outdoor = 0;
            missing = 0;
            BuildingDirectory dir = BuildingDir(t);
            if (folk == null)
                return;
            foreach (NpcProfile p in folk)
            {
                // Reason: archived "|past" keys are not living townsfolk; Bio and day life ignore them too.
                if (p.Occupation == "child" || p.Status == "dead" || p.Status == "exiled" || (p.Key != null && p.Key.Contains("|past")))
                    continue;
                Fit(p);
                if (!NeedsPlace(p) && Valid(p, dir))
                    continue;
                if (!NeedsPlace(p))
                    Clear(p);
                if (Assign(p, t, folk, dir))
                {
                    if (p.WorkKey != 0) placed++;
                    else outdoor++;
                }
                else
                    missing++;
            }
            // #region agent log
            NpcHandover.Dbg("H189", "workplaces settled", "{\"town\":" + NpcHandover.Q(t.Town) + ",\"placed\":" + placed +
                            ",\"outdoor\":" + outdoor + ",\"missing\":" + missing + "}");
            // #endregion
        }

        /// <summary>One person: staff keep their hall; others get a shop under Cap or an outdoor area.</summary>
        public static void Ensure(NpcProfile p)
        {
            if (p == null || !NeedsPlace(p))
                return;
            TownState t = NpcWorldStore.Town(p.Region, p.Town);
            List<NpcProfile> folk = NpcProfileStore.AllInTown(p.Region, p.Town);
            Assign(p, t, folk, BuildingDir(t));
        }

        public static void Clear(NpcProfile p)
        {
            p.WorkKey = 0;
            p.WorkName = "";
            p.WorkPlace = "";
        }

        /// <summary>T2.02 test: settle workplaces and report how many got a building or outdoor place.</summary>
        public static string TestSettle()
        {
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            TownState t = NpcWorldStore.Town(gps.CurrentRegionName, gps.CurrentLocation.Name);
            List<NpcProfile> folk = NpcProfileStore.AllInTown(t.Region, t.Town);
            int placed, outdoor, missing;
            Settle(t, folk, out placed, out outdoor, out missing);
            int with = 0, without = 0;
            foreach (NpcProfile p in folk)
            {
                if (p.Occupation == "child" || p.Status == "dead" || p.Status == "exiled")
                    continue;
                if (p.WorkKey != 0 || !string.IsNullOrEmpty(p.WorkPlace)) with++;
                else without++;
            }
            NpcProfileStore.MarkDirty();
            NpcWorldStore.MarkDirty();
            NpcSimStore.MarkDirty();
            return "building " + placed + ", outdoor " + outdoor + ", missing " + missing + "; now with place " + with +
                   ", without " + without;
        }

        static bool Assign(NpcProfile p, TownState t, List<NpcProfile> folk, BuildingDirectory dir)
        {
            int staff = StaffKey(p);
            if (staff != 0)
            {
                TakeBuilding(p, staff, BuildingLabel(dir, staff, p.BuildingType));
                return true;
            }
            if (p.Occupation == "miner")
            {
                NpcWorldPlaces.Place mine = Of(p);
                if (mine != null)
                {
                    TakeOutdoor(p, mine.Name);
                    return true;
                }
            }
            DFLocation.BuildingTypes[] kinds;
            if (dir != null && JobBuildings.TryGetValue(p.Occupation ?? "", out kinds))
            {
                int key = FreeBuilding(dir, kinds, folk, p);
                if (key != 0)
                {
                    TakeBuilding(p, key, BuildingLabel(dir, key, kinds[0].ToString()));
                    return true;
                }
            }
            string outdoor;
            if (Outdoor.TryGetValue(p.Occupation ?? "", out outdoor))
            {
                TakeOutdoor(p, string.Format(outdoor, p.Town));
                return true;
            }
            // Reason: unknown trades still need a place so Bio never shows a blank workplace for an adult.
            TakeOutdoor(p, "the streets of " + p.Town);
            return true;
        }

        static void TakeBuilding(NpcProfile p, int key, string name)
        {
            p.WorkKey = key;
            p.WorkName = name;
            p.WorkPlace = "";
            RefreshBio(p);
            if (GameManager.Instance.PlayerGPS != null && GameManager.Instance.PlayerGPS.CurrentLocation.Name == p.Town)
                GameManager.Instance.PlayerGPS.DiscoverBuilding(key, name);
        }

        /// <summary>Reason: OfflineBio must mention the workplace so Bio (not only BioRows) shows it for every adult.</summary>
        static void RefreshBio(NpcProfile p)
        {
            if (p == null || p.BioFromAi)
                return;
            if (string.IsNullOrEmpty(p.Bio) || p.Bio.StartsWith(p.Name + " is a "))
                p.Bio = NpcProfileStore.OfflineBio(p);
        }

        static void TakeOutdoor(NpcProfile p, string place)
        {
            p.WorkKey = 0;
            p.WorkName = "";
            p.WorkPlace = place;
            RefreshBio(p);
        }

        static int FreeBuilding(BuildingDirectory dir, DFLocation.BuildingTypes[] kinds, List<NpcProfile> folk, NpcProfile who)
        {
            var keys = new List<int>();
            foreach (DFLocation.BuildingTypes kind in kinds)
                foreach (BuildingSummary b in dir.GetBuildingsOfType(kind))
                    keys.Add(b.buildingKey);
            if (keys.Count == 0)
                return 0;
            int start = (who.Name.GetHashCode() & 0x7fffffff) % keys.Count;
            int best = 0, bestN = Cap;
            for (int i = 0; i < keys.Count; i++)
            {
                int key = keys[(start + i) % keys.Count];
                int n = Workers(folk, key);
                if (n == 0)
                    return key;
                if (n < bestN)
                {
                    bestN = n;
                    best = key;
                }
            }
            return bestN < Cap ? best : 0;
        }

        static int Workers(List<NpcProfile> folk, int workKey)
        {
            int n = 0;
            if (workKey == 0 || folk == null)
                return 0;
            foreach (NpcProfile p in folk)
                if (p.WorkKey == workKey && p.Status != "dead" && p.Status != "exiled")
                    n++;
            return n;
        }

        /// <summary>Staff of a shop/hall already live in that building key.</summary>
        static int StaffKey(NpcProfile p)
        {
            string[] parts = (p.Key ?? "").Split('|');
            int key;
            if (parts.Length < 4 || !int.TryParse(parts[2], out key) || key == 0)
                return 0;
            return SocietySim.BuildingJob(p.BuildingType) != null ? key : 0;
        }

        static bool Valid(NpcProfile p, BuildingDirectory dir)
        {
            if (!string.IsNullOrEmpty(p.WorkPlace) && p.WorkKey == 0)
                return true;
            if (p.WorkKey == 0 || dir == null)
                return false;
            BuildingSummary b;
            return dir.GetBuildingSummary(p.WorkKey, out b);
        }

        static string BuildingLabel(BuildingDirectory dir, int key, string fallbackType)
        {
            BuildingSummary b;
            string kind = fallbackType;
            if (dir != null && dir.GetBuildingSummary(key, out b))
                kind = b.BuildingType.ToString();
            if (string.IsNullOrEmpty(kind))
                kind = "shop";
            // Reason: "WeaponSmith" -> "the Weapon Smith" so Bio and talk match spoken place names.
            var sb = new StringBuilder("the ");
            for (int i = 0; i < kind.Length; i++)
            {
                if (i > 0 && char.IsUpper(kind[i]))
                    sb.Append(' ');
                sb.Append(i == 0 ? char.ToUpperInvariant(kind[i]) : kind[i]);
            }
            return sb.ToString();
        }

        static bool Coastal()
        {
            var here = GameManager.Instance.PlayerGPS.CurrentMapPixel;
            MapsFile maps = DaggerfallUnity.Instance.ContentReader.MapFileReader;
            for (int dx = -CoastSquares; dx <= CoastSquares; dx++)
                for (int dy = -CoastSquares; dy <= CoastSquares; dy++)
                {
                    int x = here.X + dx, y = here.Y + dy;
                    if (x >= 0 && y >= 0 && x < MapsFile.MaxMapPixelX && y < MapsFile.MaxMapPixelY && maps.GetClimateIndex(x, y) == OceanClimate)
                        return true;
                }
            return false;
        }

        static bool InTown(NpcProfile p)
        {
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            return gps.CurrentLocation.Loaded && gps.CurrentLocation.Name == p.Town;
        }

        static BuildingDirectory BuildingDir(TownState t)
        {
            GameManager gm = GameManager.Instance;
            if (gm.PlayerGPS == null || !gm.PlayerGPS.CurrentLocation.Loaded ||
                gm.PlayerGPS.CurrentLocation.Name != t.Town || gm.PlayerGPS.CurrentRegionName != t.Region)
                return null;
            return gm.StreamingWorld.GetCurrentBuildingDirectory();
        }
    }
}
