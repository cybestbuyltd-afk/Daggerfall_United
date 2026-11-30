// NPC Minds - pick a town building model whose type matches the works (house≠tavern/granary interior), and prefer a
// TemplateKey no other enterable site already uses so two doors never open the same rooms.
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static class NpcSiteModel
    {
        /// <summary>True when the finished site should borrow doors/rooms (player can walk in).</summary>
        public static bool Enterable(Project pr)
        {
            if (pr == null) return false;
            string k = pr.Kind ?? "";
            return k == "house" || k == "shop" || k == NpcPublicWorks.TownHouse ||
                   k == NpcWorksPick.Hall || k == NpcWorksPick.Guildhall || k == NpcPublicWorks.Watchhouse;
        }

        /// <summary>Building types that match this works and (for shops) the owner's trade.</summary>
        public static DFLocation.BuildingTypes[] TypesFor(Project pr)
        {
            if (pr == null)
                return HouseTypes();
            if (pr.Kind == "shop")
                return ShopTypes(NpcProfileStore.FindByKey(pr.OwnerKey));
            if (pr.Kind == NpcWorksPick.Hall)
                // Reason: prefer a civic plan; a house plan is allowed so the hall always has rooms. Never a shop.
                return new[]
                {
                    DFLocation.BuildingTypes.Palace, DFLocation.BuildingTypes.GuildHall, DFLocation.BuildingTypes.Temple,
                    DFLocation.BuildingTypes.House1, DFLocation.BuildingTypes.House3, DFLocation.BuildingTypes.House4
                };
            if (pr.Kind == NpcWorksPick.Guildhall)
                return new[]
                {
                    DFLocation.BuildingTypes.GuildHall, DFLocation.BuildingTypes.Palace, DFLocation.BuildingTypes.Temple,
                    DFLocation.BuildingTypes.House1, DFLocation.BuildingTypes.House3, DFLocation.BuildingTypes.House4
                };
            if (pr.Kind == NpcPublicWorks.Watchhouse)
                return new[] { DFLocation.BuildingTypes.House2, DFLocation.BuildingTypes.House3, DFLocation.BuildingTypes.House4 };
            // Reason: granary/market/farm are mesh-only (no doors) - still pick a plain house mesh for the roof.
            return HouseTypes();
        }

        static DFLocation.BuildingTypes[] HouseTypes()
        {
            // Reason: House2 blocks often load tavern-like rooms/NPCs; prefer plain residences first.
            return new[]
            {
                DFLocation.BuildingTypes.House1, DFLocation.BuildingTypes.House3,
                DFLocation.BuildingTypes.House4, DFLocation.BuildingTypes.House2
            };
        }

        static DFLocation.BuildingTypes[] ShopTypes(NpcProfile owner)
        {
            string job = owner != null ? (owner.Occupation ?? "") : "";
            switch (job)
            {
                case "herbalist":
                case "alchemist":
                    return new[] { DFLocation.BuildingTypes.Alchemist };
                case "smith":
                    return new[] { DFLocation.BuildingTypes.WeaponSmith, DFLocation.BuildingTypes.Armorer };
                case "jeweller":
                    return new[] { DFLocation.BuildingTypes.GemStore };
                case "tailor":
                case "weaver":
                    return new[] { DFLocation.BuildingTypes.ClothingStore };
                case "cook":
                    // Reason: cookshop must not borrow a Tavern block (bartender/barmaid rooms look like "the house is a tavern").
                    return new[] { DFLocation.BuildingTypes.GeneralStore };
                case "farmer":
                case "fisher":
                case "hunter":
                    return new[] { DFLocation.BuildingTypes.GeneralStore };
                default:
                    return new[] { DFLocation.BuildingTypes.GeneralStore, DFLocation.BuildingTypes.PawnShop };
            }
        }

        /// <summary>True when this TemplateKey's BuildingType is allowed for the project kind.</summary>
        public static bool FitsKey(Project pr, int key)
        {
            // Reason: another site's private key has no rooms in the town blocks; copying it left a doorless house.
            if (pr == null || key == 0 || NpcSiteDoors.IsSiteKey(key))
                return false;
            BuildingDirectory dir = GameManager.Instance.StreamingWorld.GetCurrentBuildingDirectory();
            if (dir == null)
                return false;
            BuildingSummary sum;
            if (!dir.GetBuildingSummary(key, out sum) || sum.ModelID == 0)
                return false;
            if (!Allowed(pr, sum.BuildingType))
                return false;
            // Reason: a House* record on a FARM/MARK block is a barn. Homes must copy a RESI plan.
            if (pr.Kind == "house" || pr.Kind == NpcPublicWorks.TownHouse)
                return ResidencePlan(key);
            if (pr.Kind == NpcWorksPick.Hall || pr.Kind == NpcWorksPick.Guildhall || pr.Kind == NpcPublicWorks.Watchhouse)
                return !StoragePlan(key);
            return true;
        }

        static bool Allowed(Project pr, DFLocation.BuildingTypes t)
        {
            foreach (DFLocation.BuildingTypes want in TypesFor(pr))
                if (want == t)
                    return true;
            return false;
        }

        /// <summary>Sets ModelId + TemplateKey from a matching town building. Non-enterable: TemplateKey stays 0.</summary>
        public static void Pick(Project pr, TownSim ts)
        {
            BuildingDirectory dir = GameManager.Instance.StreamingWorld.GetCurrentBuildingDirectory();
            if (dir == null || pr == null)
                return;
            DFLocation.BuildingTypes[] types = TypesFor(pr);
            var picks = new List<BuildingSummary>();
            foreach (DFLocation.BuildingTypes t in types)
                foreach (BuildingSummary b in dir.GetBuildingsOfType(t))
                    if (b.ModelID != 0 && !NpcSiteDoors.IsSiteKey(b.buildingKey))
                        picks.Add(b);
            if (picks.Count == 0 && pr.Kind == "shop")
            {
                // Reason: tiny towns may lack an Alchemist block - fall back to any shop, never a house or tavern.
                foreach (DFLocation.BuildingTypes t in new[]
                {
                    DFLocation.BuildingTypes.GeneralStore, DFLocation.BuildingTypes.PawnShop,
                    DFLocation.BuildingTypes.Alchemist, DFLocation.BuildingTypes.WeaponSmith
                })
                    foreach (BuildingSummary b in dir.GetBuildingsOfType(t))
                        if (b.ModelID != 0 && !NpcSiteDoors.IsSiteKey(b.buildingKey))
                            picks.Add(b);
            }
            if (picks.Count == 0)
                return;
            var used = UsedKeys(ts, pr);
            var usedModels = UsedModels(ts, pr);
            bool civic = pr.Kind == NpcWorksPick.Hall || pr.Kind == NpcWorksPick.Guildhall;
            // Reason: prefer an unused plan and a fresh mesh; the last pass reuses a plan so there is always a door.
            BuildingSummary chosen = picks[Mathf.Abs(pr.Id) % picks.Count];
            bool found = false;
            for (int pass = 0; pass < 5 && !found; pass++)
            {
                for (int i = 0; i < picks.Count; i++)
                {
                    BuildingSummary b = picks[(Mathf.Abs(pr.Id) + i) % picks.Count];
                    if (pass < 4 && used.Contains(b.buildingKey))
                        continue;
                    bool home = pr.Kind == "house" || pr.Kind == NpcPublicWorks.TownHouse;
                    // Reason: farm and market blocks are the granary the player walked into.
                    if (home && !ResidencePlan(b.buildingKey))
                        continue;
                    if (!home && StoragePlan(b.buildingKey) && pr.Kind != "shop")
                        continue;
                    if (civic && pass == 0 && !CivicType(b.BuildingType))
                        continue;
                    if (pass == 0 && (usedModels.Contains(b.ModelID) || (home && (b.FactionId != 0 || b.BuildingType == DFLocation.BuildingTypes.House2))))
                        continue;
                    if (pass == 1 && home && (b.FactionId != 0 || b.BuildingType == DFLocation.BuildingTypes.House2))
                        continue;
                    if (pass == 2 && home && b.BuildingType == DFLocation.BuildingTypes.House2)
                        continue;
                    chosen = b;
                    found = true;
                    break;
                }
            }
            pr.ModelId = chosen.ModelID;
            bool homeKind = pr.Kind == "house" || pr.Kind == NpcPublicWorks.TownHouse;
            // Reason: never give a house the barn plan, even when every other plan is already used.
            if (!Enterable(pr) || (homeKind && !ResidencePlan(chosen.buildingKey)))
                pr.TemplateKey = 0;
            else
                pr.TemplateKey = chosen.buildingKey;
            NpcSimStore.MarkDirty();
        }

        static bool CivicType(DFLocation.BuildingTypes t)
        {
            return t == DFLocation.BuildingTypes.Palace || t == DFLocation.BuildingTypes.GuildHall ||
                   t == DFLocation.BuildingTypes.Temple;
        }

        static int blockMap;
        static DFBlock[] blockCache;

        /// <summary>True when this building's rooms are a residence block, not a barn or market.</summary>
        static bool ResidencePlan(int key)
        {
            string n = BlockName(key);
            if (n.Length < 4)
                return true;
            return n.StartsWith("RESI", System.StringComparison.OrdinalIgnoreCase);
        }

        static bool StoragePlan(int key)
        {
            string n = BlockName(key);
            if (n.Length < 4)
                return false;
            return n.StartsWith("FARM", System.StringComparison.OrdinalIgnoreCase) ||
                   n.StartsWith("MARK", System.StringComparison.OrdinalIgnoreCase);
        }

        static string BlockName(int key)
        {
            try
            {
                PlayerGPS gps = GameManager.Instance.PlayerGPS;
                DaggerfallLocation loc = GameManager.Instance.StreamingWorld.CurrentPlayerLocationObject;
                if (gps == null || loc == null || !gps.CurrentLocation.Loaded)
                    return "";
                if (blockCache == null || blockMap != gps.CurrentMapID)
                {
                    DFLocation location = gps.CurrentLocation;
                    // Reason: the parameter is declared 'in'. The game's own compiler (core build) wants the plain
                    // call; the mod compiler that builds the .dfmod is older and only accepts 'ref' there.
#if DFU_CORE_NPC
                    blockCache = RMBLayout.GetLocationBuildingData(location);
#else
                    blockCache = RMBLayout.GetLocationBuildingData(ref location);
#endif
                    blockMap = gps.CurrentMapID;
                }
                StaticBuilding building;
                List<StaticDoor> doors;
                if (blockCache == null || !NpcSiteBuild.FindTemplate(loc, key, out building, out doors) || doors == null || doors.Count == 0)
                    return "";
                int idx = doors[0].blockIndex;
                for (int i = 0; i < blockCache.Length; i++)
                    if (blockCache[i].Index == idx && blockCache[i].Name != null)
                        return blockCache[i].Name;
            }
            catch { }
            return "";
        }

        static bool HasPlainHouse(BuildingDirectory dir, HashSet<int> used)
        {
            if (dir == null)
                return false;
            foreach (DFLocation.BuildingTypes t in new[]
            {
                DFLocation.BuildingTypes.House1, DFLocation.BuildingTypes.House3, DFLocation.BuildingTypes.House4
            })
                foreach (BuildingSummary b in dir.GetBuildingsOfType(t))
                    if (b.ModelID != 0 && b.FactionId == 0 && (used == null || !used.Contains(b.buildingKey)))
                        return true;
            return false;
        }

        static HashSet<int> UsedKeys(TownSim ts, Project self)
        {
            var used = new HashSet<int>();
            if (ts == null)
                return used;
            foreach (Project o in ts.Projects)
            {
                if (o == null || o == self || o.TemplateKey == 0)
                    continue;
                if (!Enterable(o))
                    continue;
                if (o.Status == "done" || o.Status == "building" || o.Status == "stalled")
                    used.Add(o.TemplateKey);
            }
            return used;
        }

        static HashSet<uint> UsedModels(TownSim ts, Project self)
        {
            var used = new HashSet<uint>();
            if (ts == null)
                return used;
            foreach (Project o in ts.Projects)
            {
                if (o == null || o == self || o.ModelId == 0)
                    continue;
                if (o.Status == "done" || o.Status == "building" || o.Status == "stalled")
                    used.Add(o.ModelId);
            }
            return used;
        }

        /// <summary>Clear TemplateKey on granary/market/farm/repair so they never open house rooms.</summary>
        public static bool StripMeshOnly(TownSim ts)
        {
            if (ts == null)
                return false;
            bool any = false;
            foreach (Project pr in ts.Projects)
            {
                if (pr == null || pr.TemplateKey == 0 || Enterable(pr))
                    continue;
                if (pr.Status != "done" && pr.Status != "building" && pr.Status != "stalled")
                    continue;
                pr.TemplateKey = 0;
                any = true;
            }
            if (any)
                NpcSimStore.MarkDirty();
            return any;
        }

        /// <summary>Fix wrong kinds (house→tavern), shared keys across kinds, and missing meshes; rebuild shown meshes.</summary>
        public static int Heal(TownSim ts, System.Action<int> forget)
        {
            if (ts == null)
                return 0;
            int n = 0;
            // Reason: strip mesh-only keys without Forget/MoveIn (Forget was sites≈2s; key clear is enough).
            foreach (Project pr in ts.Projects)
            {
                if (pr == null || (pr.Status != "done" && pr.Status != "building" && pr.Status != "stalled"))
                    continue;
                if (Enterable(pr) || pr.TemplateKey == 0)
                    continue;
                pr.TemplateKey = 0;
                n++;
                NpcSimStore.MarkDirty();
            }
            var seen = new HashSet<int>();
            int rebound = 0;
            foreach (Project pr in ts.Projects)
            {
                if (pr == null || (pr.Status != "done" && pr.Status != "building" && pr.Status != "stalled"))
                    continue;
                if (!Enterable(pr))
                    continue;
                if (pr.TemplateKey != 0)
                    seen.Add(pr.TemplateKey);
                // Reason: Barbara's "house" opened a tavern - TemplateKey must still be a fitting type.
                bool wrongType = pr.TemplateKey != 0 && !FitsKey(pr, pr.TemplateKey);
                bool tavernish = false;
                if (!wrongType && pr.TemplateKey != 0 && (pr.Kind == "house" || pr.Kind == NpcPublicWorks.TownHouse))
                {
                    BuildingDirectory d2 = GameManager.Instance.StreamingWorld.GetCurrentBuildingDirectory();
                    BuildingSummary s2;
                    if (d2 != null && d2.GetBuildingSummary(pr.TemplateKey, out s2))
                    {
                        if (s2.BuildingType == DFLocation.BuildingTypes.Tavern)
                            tavernish = true;
                        else if (s2.BuildingType == DFLocation.BuildingTypes.House2 || s2.FactionId != 0)
                            tavernish = HasPlainHouse(d2, seen);
                    }
                }
                // Reason: a repeated floor plan is fine. No plan, or a shop/tavern plan on a house, is not.
                bool bad = pr.ModelId == 0 || pr.TemplateKey == 0 || wrongType || tavernish;
                if (!bad)
                    continue;
                // Reason: rebind every bad key this pass; Forget stays one mesh (caller).
                if (rebound > 8)
                    break;
                uint oldM = pr.ModelId;
                int oldT = pr.TemplateKey;
                pr.ModelId = 0;
                pr.TemplateKey = 0;
                Pick(pr, ts);
                if (pr.TemplateKey != 0 && !FitsKey(pr, pr.TemplateKey))
                    pr.TemplateKey = 0;
                if (pr.TemplateKey != 0)
                    seen.Add(pr.TemplateKey);
                if (pr.ModelId != oldM || pr.TemplateKey != oldT)
                {
                    if (forget != null)
                        forget(pr.Id);
                    if (pr.Status == "done" && (pr.Kind == "house" || pr.Kind == NpcPublicWorks.TownHouse))
                        NpcProperty.MoveIn(pr, ts);
                    n++;
                    rebound++;
                }
            }
            return n;
        }

        /// <summary>Owner's house/shop/tavern get unique labels; map discovery republished.</summary>
        public static bool HealNames(TownSim ts)
        {
            if (ts == null)
                return false;
            bool any = false;
            foreach (Project pr in ts.Projects)
            {
                if (pr == null || pr.Status != "done")
                    continue;
                string want = PlaceName(pr);
                if (string.IsNullOrEmpty(want) || pr.Name == want)
                    continue;
                pr.Name = want;
                any = true;
                NpcProfile own = NpcProfileStore.FindByKey(pr.OwnerKey);
                if (own != null && (pr.Kind == "house" || pr.Kind == NpcPublicWorks.TownHouse) && own.HomeName != want)
                    own.HomeName = want;
                if (own != null && pr.Kind == "shop" && own.ShopName != want)
                    own.ShopName = want;
            }
            if (any)
            {
                NpcSimStore.MarkDirty();
                // Reason: Save() here dumped Profiles while naming many sites (chord folk growth hitch).
                NpcProfileStore.MarkDirty();
            }
            // Reason: even when Names already match, map/discovery may still hold the vanilla NameSeed.
            NpcSiteLabels.Publish(ts);
            return any;
        }

        public static string HomeName(Project pr)
        {
            return PlaceName(pr);
        }

        /// <summary>Unique display name for a finished system/townsfolk build (house, shop, tavern, civic).</summary>
        public static string PlaceName(Project pr)
        {
            if (pr == null)
                return "";
            string kind = pr.Kind ?? "";
            NpcProfile own = NpcProfileStore.FindByKey(pr.OwnerKey);
            string who = own != null ? own.Name : pr.OwnerName;
            string first = "";
            if (!string.IsNullOrEmpty(who) && !who.StartsWith("the council"))
                first = who.Split(' ')[0];
            if (kind == "house" || kind == NpcPublicWorks.TownHouse)
                return string.IsNullOrEmpty(first) ? pr.Name : first + "'s house";
            if (kind == "shop")
                return string.IsNullOrEmpty(first) ? (string.IsNullOrEmpty(pr.Name) ? "town shop" : pr.Name) : first + "'s shop";
            if (kind == "tavern")
                return string.IsNullOrEmpty(first) ? (string.IsNullOrEmpty(pr.Name) ? "town tavern" : pr.Name) : "The " + first + " Arms";
            if (kind == "guildhall")
                return string.IsNullOrEmpty(first) ? (string.IsNullOrEmpty(pr.Name) ? "guildhall" : pr.Name) : first + "'s guildhall";
            // Reason: civic mesh works keep their project title (granary/market/road) — already unique per town.
            return pr.Name;
        }

        /// <summary>Debug: counts of house TemplateKey building types (want House2 low).</summary>
        public static string HomeTypeSummary(TownSim ts)
        {
            if (ts == null)
                return "";
            BuildingDirectory dir = GameManager.Instance.StreamingWorld.GetCurrentBuildingDirectory();
            if (dir == null)
                return "nodir";
            int h1 = 0, h2 = 0, h3 = 0, h4 = 0, other = 0;
            foreach (Project pr in ts.Projects)
            {
                if (pr == null || pr.Status != "done" || pr.TemplateKey == 0)
                    continue;
                if (pr.Kind != "house" && pr.Kind != NpcPublicWorks.TownHouse)
                    continue;
                BuildingSummary s;
                if (!dir.GetBuildingSummary(pr.TemplateKey, out s))
                { other++; continue; }
                if (s.BuildingType == DFLocation.BuildingTypes.House1) h1++;
                else if (s.BuildingType == DFLocation.BuildingTypes.House2) h2++;
                else if (s.BuildingType == DFLocation.BuildingTypes.House3) h3++;
                else if (s.BuildingType == DFLocation.BuildingTypes.House4) h4++;
                else other++;
            }
            return "H1=" + h1 + ",H2=" + h2 + ",H3=" + h3 + ",H4=" + h4 + (other > 0 ? ",?=" + other : "");
        }
    }
}
