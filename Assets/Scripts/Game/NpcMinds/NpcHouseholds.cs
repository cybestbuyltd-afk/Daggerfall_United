// NPC Minds - household repair: who really lives together.
// Reason: test seeding and old fallbacks left spouses in separate houses, strangers sharing one house, and homes on
// shop or placeholder keys (1, 8000+, 9000+, a cookshop). The wrong people stood in houses and nobody could name
// the family they live with. Runs before NpcHomes.Settle, which then houses whoever was left without a real home.
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcHouseholds
    {
        public static int LastInvalid, LastJoined, LastKids, LastOwnHouse, LastBuilt;

        static bool Alive(NpcProfile p)
        {
            return p != null && p.Status != "dead" && p.Status != "exiled";
        }

        static bool IsHouse(Project pr)
        {
            return pr.Kind == "house" || pr.Kind == NpcPublicWorks.TownHouse;
        }

        /// <summary>Every key a person may call home here: vanilla houses plus finished built houses (template and door).</summary>
        public static HashSet<int> Homes(BuildingDirectory dir, TownSim ts)
        {
            var keys = new HashSet<int>();
            if (dir != null)
                for (var t = DFLocation.BuildingTypes.House1; t <= DFLocation.BuildingTypes.House6; t++)
                    foreach (BuildingSummary b in dir.GetBuildingsOfType(t))
                        keys.Add(b.buildingKey);
            if (ts != null && ts.Projects != null)
                foreach (Project pr in ts.Projects)
                    if (pr != null && pr.Status == "done" && pr.TemplateKey != 0 && IsHouse(pr))
                    {
                        keys.Add(pr.TemplateKey);
                        keys.Add(NpcSiteDoors.KeyOf(pr));
                    }
            return keys;
        }

        /// <summary>One id per real household: a built house and the vanilla house it borrowed its key from differ.</summary>
        public static string HomeId(NpcProfile p, TownSim ts)
        {
            if (p == null || p.HomeKey == 0)
                return "";
            // Reason: a finished house that does not stand yet (no plan key - its site was never shown) is nobody's
            // home so far: its owner still lives where they did. Read as a home it had the key 0, and whoever joined
            // the owner there was made homeless together with them, day after day.
            if (ts != null && ts.Projects != null)
                foreach (Project pr in ts.Projects)
                    if (pr != null && pr.Status == "done" && pr.TemplateKey != 0 && IsHouse(pr) &&
                        (NpcSiteDoors.KeyOf(pr) == p.HomeKey || pr.OwnerKey == p.Key ||
                         (pr.TemplateKey == p.HomeKey && !string.IsNullOrEmpty(pr.Name) && p.HomeName == pr.Name)))
                        return "site:" + pr.Id;
            return p.HomeKey.ToString();
        }

        /// <summary>True when both live under one roof. Two families can share a copied plan's key and still be two households.</summary>
        public static bool SameRoof(NpcProfile a, NpcProfile b)
        {
            if (a == null || b == null || a == b || a.HomeKey == 0 || a.HomeKey != b.HomeKey)
                return false;
            if (a.Region != b.Region || a.Town != b.Town)
                return false;
            // Reason: the plan key is shared by the house that lent it and the house that was built from it.
            // HomeId is the roof; the raw key is not.
            TownSim ts = NpcSimStore.Town(a.Region, a.Town);
            string id = HomeId(a, ts);
            return id.Length > 0 && id == HomeId(b, ts);
        }

        static bool HasLease(TownSim ts, NpcProfile p)
        {
            if (ts == null || ts.Leases == null || p == null)
                return false;
            foreach (string row in ts.Leases)
                if (NpcLease.OpenWith(row, p.Key) != null)
                    return true;
            return false;
        }

        /// <summary>F-lodger-pick: among unrelated roommates, prefer coldest lean to host (easiest to vacate).</summary>
        public static NpcProfile AmongLodgers(List<NpcProfile> folk, NpcProfile host, TownSim ts)
        {
            if (folk == null || host == null)
                return null;
            string hid = HomeId(host, ts);
            NpcProfile best = null;
            int bestLean = int.MaxValue;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile o = folk[i];
                if (o == null || o == host || !Alive(o) || o.Occupation == "child")
                    continue;
                if (HomeId(o, ts) != hid || NpcFamily.IsKin(o, host) || HasLease(ts, o) || NpcRomance.IsBonded(o))
                    continue;
                if (folk.Exists(k => k != o && NpcFamily.IsKin(k, o) && HomeId(k, ts) == hid))
                    continue;
                // Reason: F-lodger-pick — first Find ignored who was least attached to the host.
                int lean = NpcTiesRich.BallotLean(o, host) + NpcTiesRich.BallotLean(host, o);
                if (lean < bestLean)
                {
                    bestLean = lean;
                    best = o;
                }
            }
            return best;
        }

        static TownSim healTown;

        static void MoveIn(NpcProfile p, NpcProfile host)
        {
            p.HomeKey = host.HomeKey;
            p.HomeName = string.IsNullOrEmpty(host.HomeName) ? host.Name + "'s house" : host.HomeName;
            // Reason: a built house is told apart from its borrowed vanilla key by name; copying the owner's private
            // label put the mover in the vanilla house and the couple flipped back and forth on every repair.
            string id = HomeId(host, healTown);
            Project site = id.StartsWith("site:") && healTown != null && healTown.Projects != null
                ? healTown.Projects.Find(pr => pr != null && "site:" + pr.Id == id) : null;
            if (site != null)
            {
                p.HomeKey = site.TemplateKey;
                p.HomeName = site.Name;
                host.HomeKey = site.TemplateKey;
                host.HomeName = site.Name;
            }
            p.Home = "";
            NpcSimStore.Life(p).Home = "";
        }

        /// <summary>Repairs this town's households while the building directory is loaded. Returns how many people moved.</summary>
        public static int Heal(TownState t, List<NpcProfile> folk, BuildingDirectory dir)
        {
            LastInvalid = LastJoined = LastKids = LastOwnHouse = LastBuilt = 0;
            if (t == null || folk == null || dir == null)
                return -1;
            TownSim ts = NpcSimStore.Town(t.Region, t.Town);
            healTown = ts;
            HashSet<int> homes = Homes(dir, ts);
            if (homes.Count == 0)
                return -1;
            NpcHomeTrace.Note(folk, t.Region, t.Town, "since the last repair");
            // Reason: a built house is the home of the family it was built for; whoever was put on its door as if
            // it stood empty is moved first, so the steps below see every household as it really is.
            LastBuilt = NpcBuiltHomes.Heal(folk, dir, ts);

            // Reason: a shop, hall or placeholder key is no bed; join a spouse or parent, else Settle finds a free house.
            foreach (NpcProfile p in folk)
            {
                if (!Alive(p) || p.HomeKey == 0 || homes.Contains(p.HomeKey) || NpcRomance.IsBonded(p))
                    continue;
                NpcProfile kin = folk.Find(o => o != p && Alive(o) && homes.Contains(o.HomeKey) &&
                                                (o.Name == p.Spouse || NpcFamily.IsChildOf(p, o)));
                if (kin != null)
                    MoveIn(p, kin);
                else
                {
                    NpcHomes.ClearHome(p);
                    int free = NpcHomes.FreeHouse(NpcHomes.AllHouses(dir), folk, p);
                    if (free != 0)
                        NpcHomes.Take(p, free);
                }
                LastInvalid++;
            }

            // Reason: married couples share a home; the one who owns their house keeps it.
            foreach (NpcProfile p in folk)
            {
                if (!Alive(p) || string.IsNullOrEmpty(p.Spouse) || !homes.Contains(p.HomeKey) || NpcRomance.IsBonded(p))
                    continue;
                NpcProfile s = folk.Find(o => o != p && Alive(o) && o.Name == p.Spouse);
                if (s == null || !homes.Contains(s.HomeKey) || NpcRomance.IsBonded(s) || HomeId(p, ts) == HomeId(s, ts) ||
                    BothBuilt(p, s))
                    continue;
                bool pOwns = Owns(p), sOwns = Owns(s);
                NpcProfile stay = sOwns && !pOwns ? s : pOwns && !sOwns ? p : string.CompareOrdinal(p.Key, s.Key) < 0 ? p : s;
                NpcProfile go = stay == p ? s : p;
                // Reason: Settle evicts above Cap, which would split the couple again; use the other home if it has room.
                if (NpcHomes.Housemates(folk, stay) >= NpcHomes.Cap)
                {
                    if (NpcHomes.Housemates(folk, go) < NpcHomes.Cap)
                    {
                        NpcProfile swap = stay;
                        stay = go;
                        go = swap;
                    }
                    else
                    {
                        // Reason: both homes full - an unrelated lodger of stay's house takes go's old bed instead.
                        NpcProfile host = stay, mover = go;
                        // Reason: F-lodger-pick — first Find ignored who was coldest to the host.
                        NpcProfile lodger = AmongLodgers(folk, host, ts);
                        if (lodger == null)
                            continue;
                        MoveIn(lodger, mover);
                        lodger.HomeName = lodger.Name + "'s house";
                    }
                }
                MoveIn(go, stay);
                NpcProfileStore.AddMemory(go, "I moved in with my spouse " + stay.Name + " at " + stay.HomeName + ".");
                LastJoined++;
            }

            FollowParents(folk, homes, ts);
            OwnHouses(folk, dir, homes, ts);
            FollowParents(folk, homes, ts);
            Unify(folk, ts);
            // Reason: the houses the player has found are shown under the names their households go by now.
            int names = NpcHouseName.PublishAll(folk, dir, ts);
            NpcHomeTrace.Note(folk, t.Region, t.Town, "in the repair");

            int moved = LastInvalid + LastJoined + LastKids + LastOwnHouse + LastBuilt;
            if (moved > 0)
                NpcProfileStore.MarkDirty();
            UnityEngine.Debug.Log("NPC Minds households " + t.Town + ": invalid=" + LastInvalid + " joined=" + LastJoined +
                                  " kids=" + LastKids + " ownHouse=" + LastOwnHouse + " builtHouse=" + LastBuilt +
                                  " namesSetRight=" + names);
            return moved;
        }

        static string healedTownDay = "";

        public static void ResetDay()
        {
            healedTownDay = "";
        }

        /// <summary>Once per town per day while the player is there (the daily Settle only runs when days pass).</summary>
        public static void HealOnce(TownSim ts)
        {
            GameManager gm = GameManager.Instance;
            if (gm.PlayerGPS == null || !gm.PlayerGPS.CurrentLocation.Loaded || gm.StreamingWorld == null)
                return;
            string region = gm.PlayerGPS.CurrentRegionName, town = gm.PlayerGPS.CurrentLocation.Name;
            string id = region + "|" + town + "|" + NpcWorldStore.Today();
            if (id == healedTownDay)
                return;
            var t = new TownState { Region = region, Town = town };
            BuildingDirectory dir = gm.StreamingWorld.GetCurrentBuildingDirectory();
            // Reason: the children the game places in this town's houses are known before the households are looked at.
            NpcTownChildren.Register(region, town, dir);
            NpcTownCensus.Register(region, town, dir);
            // Reason: households are repaired after the family rows exist, so a couple is not split as strangers.
            NpcFoundingKin.Link(region, town);
            // Reason: right after a load the building directory can still be empty; retry instead of losing the day.
            if (Heal(t, NpcProfileStore.AllInTown(region, town), dir) >= 0)
                healedTownDay = id;
        }

        static bool Owns(NpcProfile p)
        {
            // Reason: NpcResidence.HealStrangers always returns a build's owner to it; moving them out flip-flopped.
            if (healTown != null && healTown.Projects != null &&
                healTown.Projects.Exists(pr => pr != null && pr.Status == "done" && IsHouse(pr) && pr.OwnerKey == p.Key))
                return true;
            return !string.IsNullOrEmpty(p.HomeName) && p.HomeName == p.Name + "'s house";
        }

        static void FollowParents(List<NpcProfile> folk, HashSet<int> homes, TownSim ts)
        {
            foreach (NpcProfile c in folk)
            {
                if (!Alive(c) || c.Occupation != "child" || NpcRomance.IsBonded(c))
                    continue;
                NpcProfile parent = folk.Find(o => Alive(o) && o.Occupation != "child" && homes.Contains(o.HomeKey) &&
                                                   NpcFamily.IsChildOf(c, o));
                if (parent == null || HomeId(c, ts) == HomeId(parent, ts))
                    continue;
                MoveIn(c, parent);
                LastKids++;
            }
        }

        /// <summary>
        /// Unrelated people with no lease move, with their own kin, into an empty house when one exists.
        /// Reason: lodging with strangers is only true when the town has no free bed; it was a hash accident.
        /// </summary>
        static void OwnHouses(List<NpcProfile> folk, BuildingDirectory dir, HashSet<int> homes, TownSim ts)
        {
            var empty = new List<int>();
            foreach (int key in NpcHomes.AllHouses(dir))
                if (NpcHomes.Occupants(folk, key) == 0 && (ts == null || ts.Projects == null ||
                    !ts.Projects.Exists(pr => pr != null && pr.TemplateKey == key)))
                    empty.Add(key);
            var groups = new Dictionary<string, List<NpcProfile>>();
            foreach (NpcProfile p in folk)
            {
                if (!Alive(p) || !homes.Contains(p.HomeKey))
                    continue;
                string id = HomeId(p, ts);
                if (!groups.ContainsKey(id))
                    groups[id] = new List<NpcProfile>();
                groups[id].Add(p);
            }
            foreach (List<NpcProfile> g in groups.Values)
            {
                if (g.Count < 2 || empty.Count == 0)
                    continue;
                NpcProfile owner = Owner(g, ts);
                foreach (NpcProfile o in g.ToArray())
                {
                    if (empty.Count == 0)
                        break;
                    if (o == owner || o.Occupation == "child" || Related(o, owner, g) || HasLease(ts, o) ||
                        NpcRomance.IsBonded(o) || o.HomeKey != owner.HomeKey)
                        continue;
                    // Reason: someone the game itself draws in this house is no stray lodger. Moved out, their
                    // figure was hidden here and they stood nowhere.
                    if (NpcTownCensus.Placed(o))
                        continue;
                    int key = empty[0];
                    empty.RemoveAt(0);
                    var unit = g.FindAll(x => x == o || (x != owner && NpcFamily.IsKin(x, o) && !NpcFamily.IsKin(x, owner)));
                    foreach (NpcProfile u in unit)
                    {
                        u.HomeKey = key;
                        u.HomeName = o.Name + "'s house";
                        u.Home = "";
                        NpcSimStore.Life(u).Home = "";
                        g.Remove(u);
                        LastOwnHouse++;
                    }
                    NpcProfileStore.AddMemory(o, "I moved into a house of my own, " + o.HomeName + ".");
                }
            }
        }

        static bool Related(NpcProfile o, NpcProfile owner, List<NpcProfile> g)
        {
            if (NpcFamily.IsKin(o, owner))
                return true;
            // Reason: the owner's spouse's child or parent is family of the household too.
            foreach (NpcProfile x in g)
                if (x != o && NpcFamily.IsKin(x, owner) && NpcFamily.IsKin(x, o))
                    return true;
            return false;
        }

        /// <summary>The person the house is named after, else the site owner, else the longest settled.</summary>
        internal static NpcProfile Owner(List<NpcProfile> g, TownSim ts)
        {
            NpcProfile best = null;
            int bestN = 0;
            // Reason: when two people each call the house theirs (a newcomer kept an old name), the name most of the
            // household uses stands, then the longer settled - not whoever comes first in the town's list.
            foreach (NpcProfile p in g)
            {
                if (!Owns(p))
                    continue;
                int n = g.FindAll(o => o.HomeName == p.HomeName).Count;
                if (best == null || n > bestN || (n == bestN && p.ArrivedDay < best.ArrivedDay))
                {
                    best = p;
                    bestN = n;
                }
            }
            if (best != null)
                return best;
            if (ts != null && ts.Projects != null)
                foreach (NpcProfile p in g)
                    if (ts.Projects.Exists(pr => pr != null && pr.OwnerKey == p.Key && IsHouse(pr)))
                        return p;
            best = g[0];
            foreach (NpcProfile p in g)
                if (p.ArrivedDay < best.ArrivedDay)
                    best = p;
            return best;
        }

        /// <summary>Everyone in one vanilla house carries the same house name, so talk and HomeOf agree.</summary>
        static void Unify(List<NpcProfile> folk, TownSim ts)
        {
            var groups = new Dictionary<string, List<NpcProfile>>();
            foreach (NpcProfile p in folk)
            {
                if (!Alive(p) || p.HomeKey == 0)
                    continue;
                string id = HomeId(p, ts);
                if (id.StartsWith("site:"))
                    continue;
                if (!groups.ContainsKey(id))
                    groups[id] = new List<NpcProfile>();
                groups[id].Add(p);
            }
            foreach (List<NpcProfile> g in groups.Values)
            {
                NpcProfile owner = Owner(g, ts);
                string label = string.IsNullOrEmpty(owner.HomeName) ? owner.Name + "'s house" : owner.HomeName;
                // Reason: a house called after somebody who died or moved out is called after who lives in it now.
                if (NpcHouseName.NamedAfterAbsent(label, g))
                    label = NpcHouseName.Head(g).Name + "'s house";
                foreach (NpcProfile p in g)
                    p.HomeName = label;
            }
        }

        /// <summary>Counts what is still wrong: spouses apart, homes on non-house keys, unrelated lodgers without a lease.</summary>
        public static string Audit(TownState t, List<NpcProfile> folk)
        {
            GameManager gm = GameManager.Instance;
            BuildingDirectory dir = gm.StreamingWorld != null ? gm.StreamingWorld.GetCurrentBuildingDirectory() : null;
            TownSim ts = NpcSimStore.Town(t.Region, t.Town);
            healTown = ts;
            HashSet<int> homes = Homes(dir, ts);
            int apart = 0, invalid = 0, strangers = 0;
            string apartWho = "";
            var groups = new Dictionary<string, List<NpcProfile>>();
            foreach (NpcProfile p in folk)
            {
                if (!Alive(p) || p.HomeKey == 0 || NpcRomance.IsBonded(p))
                    continue;
                if (!homes.Contains(p.HomeKey))
                    invalid++;
                NpcProfile s = string.IsNullOrEmpty(p.Spouse) ? null : folk.Find(o => o != p && Alive(o) && o.Name == p.Spouse);
                if (s != null && s.HomeKey != 0 && !NpcRomance.IsBonded(s) && HomeId(p, ts) != HomeId(s, ts) && !BothBuilt(p, s))
                {
                    apart++;
                    if (apartWho.Length < 120 && string.CompareOrdinal(p.Key, s.Key) < 0)
                        apartWho += (apartWho.Length > 0 ? "," : "") + p.Name.Split(' ')[0] + "/" + s.Name.Split(' ')[0];
                }
                string id = HomeId(p, ts);
                if (!groups.ContainsKey(id))
                    groups[id] = new List<NpcProfile>();
                groups[id].Add(p);
            }
            foreach (List<NpcProfile> g in groups.Values)
            {
                NpcProfile owner = Owner(g, ts);
                foreach (NpcProfile o in g)
                    if (o != owner && o.Occupation != "child" && !Related(o, owner, g) && !HasLease(ts, o))
                        strangers++;
            }
            return "homes=" + homes.Count + " invalid=" + invalid + " spousesApart=" + (apart / 2) + " lodgers=" + strangers +
                   (apartWho.Length > 0 ? " apart(" + apartWho + ")" : "");
        }

        /// <summary>Each spouse owns a finished build: two real homes, not a household to merge.</summary>
        static bool BothBuilt(NpcProfile a, NpcProfile b)
        {
            if (healTown == null || healTown.Projects == null)
                return false;
            return healTown.Projects.Exists(pr => pr != null && pr.Status == "done" && IsHouse(pr) && pr.OwnerKey == a.Key) &&
                   healTown.Projects.Exists(pr => pr != null && pr.Status == "done" && IsHouse(pr) && pr.OwnerKey == b.Key);
        }
    }
}
