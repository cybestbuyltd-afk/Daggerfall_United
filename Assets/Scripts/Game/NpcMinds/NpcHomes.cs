// NPC Minds - household capacity: each house holds a few people; the rest are homeless until a bed is free.
// Reason: EnsureHome used to pick a house by name hash alone, so one building could hold a dozen and most street
// people had HomeKey 0 with no record of being homeless.
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Utility;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using FullSerializer;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static class NpcHomes
    {
        public const int Cap = 4;                 // adults + children who share one house building
        public const string Homeless = "homeless";

        /// <summary>True when this adult has no house building in town.</summary>
        public static bool IsHomeless(NpcProfile p)
        {
            return p != null && p.Occupation != "child" && p.HomeKey == 0 &&
                   (p.Status == "home" || p.Status == "injured" || p.Status == "hiding");
        }

        /// <summary>How many townsfolk already live in this building (one of the game's own houses).</summary>
        public static int Occupants(List<NpcProfile> folk, int homeKey)
        {
            int n = 0;
            if (homeKey == 0 || folk == null)
                return 0;
            // Reason: the family of a built house carries the key of the plan it borrowed; they do not fill the
            // beds of the house that plan came from.
            foreach (NpcProfile p in folk)
                if (p != null && p.HomeKey == homeKey && p.Status != "dead" && p.Status != "exiled" &&
                    (NpcSiteDoors.IsSiteKey(homeKey) || NpcSiteDoors.BuiltOn(p, homeKey, true) == null))
                    n++;
            return n;
        }

        /// <summary>How many live in this person's own house, themselves included - a built house and the house
        /// its plan came from are two houses.</summary>
        public static int Housemates(List<NpcProfile> folk, NpcProfile host)
        {
            if (host == null || host.HomeKey == 0 || folk == null)
                return 0;
            Project site = NpcSiteDoors.BuiltOn(host, host.HomeKey, true);
            int n = 0;
            foreach (NpcProfile p in folk)
                if (p != null && p.HomeKey == host.HomeKey && p.Status != "dead" && p.Status != "exiled" &&
                    NpcSiteDoors.BuiltOn(p, host.HomeKey, true) == site)
                    n++;
            return n;
        }

        /// <summary>
        /// F-homes-soft: without a live BuildingDirectory, still stamp HomeKey=0 adults as homeless
        /// so remotes are not left blank (full Settle still needs the directory).
        /// F-homes-kin: try spouse/parent bed first so SoftMark does not strand married folk.
        /// </summary>
        public static int SoftMark(List<NpcProfile> folk)
        {
            if (folk == null)
                return 0;
            int n = 0;
            foreach (NpcProfile p in folk)
            {
                if (!IsHomeless(p))
                    continue;
                // Reason: F-homes-kin - a known kin roof needs no BuildingDirectory.
                if (TryJoinKin(folk, p))
                {
                    n++;
                    continue;
                }
                if (p.Home == Homeless)
                    continue;
                p.Home = Homeless;
                LifeState l = NpcSimStore.Life(p);
                if (l != null)
                    l.Home = Homeless;
                n++;
            }
            // Reason: F-homes-kids - SoftMark skipped children; remotes left HomeKey=0 kids off the roof.
            n += SoftKids(folk);
            if (n > 0)
                NpcProfileStore.MarkDirty();
            return n;
        }

        /// <summary>F-join-kin: among roofed parents, prefer warm BallotLean (SoftKids).</summary>
        public static NpcProfile AmongParents(NpcProfile kid, List<NpcProfile> folk)
        {
            if (kid == null || folk == null)
                return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile o = folk[i];
                if (o == null || o.HomeKey == 0 || o.Occupation == "child" ||
                    o.Status == "dead" || o.Status == "exiled" || !NpcFamily.IsChildOf(kid, o))
                    continue;
                if (Housemates(folk, o) >= Cap)
                    continue;
                // Reason: F-join-kin — first parent Find ignored warmth; warm roof wins.
                int lean = NpcTiesRich.BallotLean(kid, o) + NpcTiesRich.BallotLean(o, kid);
                if (lean > bestScore)
                {
                    bestScore = lean;
                    best = o;
                }
            }
            return best;
        }

        /// <summary>F-join-kin: among spouse/parent hosts with room, prefer warm BallotLean.</summary>
        public static NpcProfile AmongKinHosts(NpcProfile p, List<NpcProfile> folk)
        {
            if (p == null || folk == null)
                return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile o = folk[i];
                if (o == null || o == p || o.HomeKey == 0 ||
                    o.Status == "dead" || o.Status == "exiled")
                    continue;
                if (!(o.Name == p.Spouse || p.Name == o.Spouse || NpcFamily.IsChildOf(p, o)))
                    continue;
                if (Housemates(folk, o) >= Cap)
                    continue;
                // Reason: F-join-kin — first kin Find ignored warmth; warm roof wins.
                int lean = NpcTiesRich.BallotLean(p, o) + NpcTiesRich.BallotLean(o, p);
                if (lean > bestScore)
                {
                    bestScore = lean;
                    best = o;
                }
            }
            return best;
        }

        /// <summary>F-homes-kids: HomeKey=0 children move under a parent's roof when there is room.</summary>
        public static int SoftKids(List<NpcProfile> folk)
        {
            if (folk == null)
                return 0;
            int n = 0;
            foreach (NpcProfile c in folk)
            {
                if (c == null || c.Occupation != "child" || c.HomeKey != 0 ||
                    c.Status == "dead" || c.Status == "exiled")
                    continue;
                NpcProfile parent = AmongParents(c, folk);
                if (parent == null)
                    continue;
                c.HomeKey = parent.HomeKey;
                if (!string.IsNullOrEmpty(parent.HomeName))
                    c.HomeName = parent.HomeName;
                c.Home = "";
                LifeState l = NpcSimStore.Life(c);
                if (l != null)
                    l.Home = "";
                n++;
            }
            return n;
        }

        /// <summary>F-homes-kin: join spouse or parent under Cap when they already have a HomeKey.</summary>
        public static bool TryJoinKin(List<NpcProfile> folk, NpcProfile p)
        {
            if (p == null || folk == null || p.HomeKey != 0)
                return false;
            // Reason: F-homes-kin / F-join-kin — Spouse may be one-sided; warmest eligible roof wins.
            NpcProfile kin = AmongKinHosts(p, folk);
            if (kin == null)
                return false;
            // Reason: named before moving in, so the house is never put on the map under the joiner's own name.
            if (!string.IsNullOrEmpty(kin.HomeName))
                p.HomeName = kin.HomeName;
            Take(p, kin.HomeKey);
            NpcProfileStore.AddMemory(p, "I share a roof with " + kin.Name + ".");
            return true;
        }

        /// <summary>
        /// Puts every adult under Cap or marks them homeless. Call while the player is in that town so the
        /// building directory is available. Returns how many were housed and how many stay homeless.
        /// </summary>
        public static void Settle(TownState t, List<NpcProfile> folk, out int housed, out int homeless, out int freed)
        {
            housed = 0;
            homeless = 0;
            freed = 0;
            // Reason: an empty house of the council's goes to someone without a house before beds are shared out.
            if (t != null)
                NpcBuiltHomes.GiveEmpty(t, NpcSimStore.Town(t.Region, t.Town), folk);
            BuildingDirectory dir = BuildingDir(t);
            if (dir == null || folk == null)
            {
                // Reason: F-homes-soft - remotes have no directory; SoftMark still records the truth.
                SoftMark(folk);
                return;
            }
            // Reason: spouses apart, shop keys and stray lodgers are repaired first; whoever lost a bed is housed below.
            NpcHouseholds.Heal(t, folk, dir);
            List<int> houses = AllHouses(dir);
            // Reason: overcrowded houses free the newest arrivals first so long-settled families keep their bed.
            foreach (int key in houses)
            {
                // Reason: only this house's own people - a built house on the same plan key is another house.
                var here = folk.FindAll(p => p.HomeKey == key && p.Status != "dead" && p.Status != "exiled" &&
                                             NpcSiteDoors.BuiltOn(p, key, true) == null);
                here.Sort((a, b) => b.ArrivedDay.CompareTo(a.ArrivedDay));
                for (int i = Cap; i < here.Count; i++)
                {
                    // Reason: the game's own figures of a house are not turned out because the house is full.
                    if (NpcTownCensus.Placed(here[i]))
                        continue;
                    ClearHome(here[i]);
                    freed++;
                }
            }
            foreach (NpcProfile p in folk)
            {
                if (p.Occupation == "child" || p.Status == "dead" || p.Status == "exiled" || p.Protected)
                    continue;
                if (p.HomeKey != 0)
                {
                    if (p.Home == Homeless)
                        p.Home = "";
                    continue;
                }
                int key = FreeHouse(houses, folk, p);
                if (key != 0)
                {
                    Take(p, key);
                    housed++;
                }
                else
                {
                    p.Home = Homeless;
                    homeless++;
                }
            }
            // #region agent log
            NpcHandover.Dbg("H186", "homes settled", "{\"town\":" + NpcHandover.Q(t.Town) + ",\"houses\":" + houses.Count +
                            ",\"housed\":" + housed + ",\"homeless\":" + homeless + ",\"freed\":" + freed + ",\"cap\":" + Cap + "}");
            // #endregion
        }

        /// <summary>A free house under Cap, preferring an empty one; 0 if every house is full.</summary>
        public static int FreeHouse(List<int> houses, List<NpcProfile> folk, NpcProfile who)
        {
            if (houses == null || houses.Count == 0)
                return 0;
            int best = 0, bestN = Cap;
            // Reason: stable per person so the same name keeps trying the same first house when rooms free up.
            int start = (who.Name.GetHashCode() & 0x7fffffff) % houses.Count;
            for (int i = 0; i < houses.Count; i++)
            {
                int key = houses[(start + i) % houses.Count];
                int n = Occupants(folk, key);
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

        public static void Take(NpcProfile p, int homeKey)
        {
            p.HomeKey = homeKey;
            // Reason: who joins people already living there lives under their house name - a house is not renamed
            // after a lodger; only somebody moving into an empty house gives it their own name. A name brought
            // along from elsewhere (a rented room, a house given up) is kept only when the people here use it.
            string had = p.HomeName;
            if (string.IsNullOrEmpty(had) || !NpcProfileStore.AllInTown(p.Region, p.Town).Exists(o => o != p && o.Status != "dead" &&
                    o.Status != "exiled" && o.HomeKey == homeKey && o.HomeName == had))
                p.HomeName = NpcHouseName.For(p, homeKey);
            p.Home = "";
            LifeState l = NpcSimStore.Life(p);
            l.Home = "";
            // Reason: the map shows the house under the name of its household (NpcHouseName), not of the last comer.
            if (GameManager.Instance.PlayerGPS != null && GameManager.Instance.PlayerGPS.CurrentLocation.Name == p.Town)
                NpcHouseName.Publish(homeKey, true);
        }

        public static void ClearHome(NpcProfile p)
        {
            p.HomeKey = 0;
            p.HomeName = "";
            p.Home = Homeless;
            NpcSimStore.Life(p).Home = Homeless;
        }

        /// <summary>Where a homeless person sleeps tonight: a paid inn bed, or rough outdoors.</summary>
        public static string SleepWhere(NpcProfile p, LifeState l, TownSim ts)
        {
            if (p.HomeKey != 0)
                return "at home";
            if (p.Gold >= 2 && ts != null)
            {
                // Reason: F-inn-seller — purse dump skipped living hosts; bed coin pays InnPick.
                NpcProfile host = NpcInnPick.Among(p, NpcProfileStore.AllInTown(p.Region, p.Town), null);
                if (host != null)
                    NpcLedger.Transfer(p, host, 2, "inn bed for the night");
                else
                {
                    p.Gold -= 2;
                    ts.Purse += 2;
                }
                l.Home = "inn";
                return "at the inn";
            }
            l.Home = "rough";
            return "sleeping rough";
        }

        public static List<int> AllHouses(BuildingDirectory dir)
        {
            var keys = new List<int>();
            if (dir == null)
                return keys;
            for (var t = DFLocation.BuildingTypes.House1; t <= DFLocation.BuildingTypes.House4; t++)
                foreach (BuildingSummary b in dir.GetBuildingsOfType(t))
                    // Reason: a house the town built has its own door in this list, but it is the home of the family
                    // it was built for (they carry the plan's key), never an empty house to hand to somebody else.
                    if (b.FactionId == 0 && !NpcSiteDoors.IsSiteKey(b.buildingKey))
                        keys.Add(b.buildingKey);
            return keys;
        }

        static BuildingDirectory BuildingDir(TownState t)
        {
            GameManager gm = GameManager.Instance;
            if (gm.PlayerGPS == null || !gm.PlayerGPS.CurrentLocation.Loaded ||
                gm.PlayerGPS.CurrentLocation.Name != t.Town || gm.PlayerGPS.CurrentRegionName != t.Region)
                return null;
            return gm.StreamingWorld.GetCurrentBuildingDirectory();
        }

        /// <summary>T2.06 acceptance: home bed free; inn costs coin; rough when broke.</summary>
        public static string TestSleep(TownSim ts, List<NpcProfile> folk)
        {
            if (ts == null || folk == null)
                return "sleep ok=False need folk";
            NpcProfile housed = folk.Find(x => x != null && SocietySim.CanAct(x) && x.HomeKey != 0);
            NpcProfile broke = folk.Find(x => x != null && SocietySim.CanAct(x) && x.Occupation != "child");
            bool homeOk = false, innOk = false, roughOk = false;
            if (housed != null)
            {
                LifeState lh = NpcSimStore.Life(housed);
                int g0 = housed.Gold;
                string where = SleepWhere(housed, lh, ts);
                homeOk = where == "at home" && housed.Gold == g0 && lh.Home != "inn" && lh.Home != "rough";
            }
            if (broke != null)
            {
                int savedKey = broke.HomeKey;
                broke.HomeKey = 0;
                LifeState lb = NpcSimStore.Life(broke);
                broke.Gold = Mathf.Max(broke.Gold, 5);
                int purse0 = ts.Purse, gold0 = broke.Gold;
                // Reason: the bed coin goes to the innkeeper when the town has one (F-inn-seller), else to the purse.
                NpcProfile host = NpcInnPick.Among(broke, NpcProfileStore.AllInTown(broke.Region, broke.Town), null);
                int host0 = host != null ? host.Gold : 0;
                string inn = SleepWhere(broke, lb, ts);
                bool paid = host != null ? host.Gold == host0 + 2 : ts.Purse == purse0 + 2;
                innOk = inn == "at the inn" && lb.Home == "inn" && broke.Gold == gold0 - 2 && paid;
                lb.Home = "";
                broke.Gold = 0;
                string rough = SleepWhere(broke, lb, ts);
                roughOk = rough == "sleeping rough" && lb.Home == "rough";
                broke.HomeKey = savedKey;
                broke.Gold = Mathf.Max(broke.Gold, gold0);
            }
            bool ok = homeOk && innOk && roughOk;
            string result = "sleep home=" + homeOk + " inn=" + innOk + " rough=" + roughOk + " ok=" + ok;
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "sleep_test.txt"), result);
            }
            catch { }
            return result;
        }

        /// <summary>T2.01 test: settle the current town and report the counts.</summary>
        public static string TestSettle()
        {
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            TownState t = NpcWorldStore.Town(gps.CurrentRegionName, gps.CurrentLocation.Name);
            List<NpcProfile> folk = NpcProfileStore.AllInTown(t.Region, t.Town);
            int over = 0;
            foreach (int key in AllHouses(BuildingDir(t)))
            {
                int n = Occupants(folk, key);
                if (n > Cap)
                    over++;
            }
            int beforeHomeless = folk.FindAll(IsHomeless).Count;
            int housed, homeless, freed;
            Settle(t, folk, out housed, out homeless, out freed);
            over = 0;
            var list = new List<string>();
            foreach (NpcProfile p in folk)
                if (IsHomeless(p))
                    list.Add(p.Name);
            foreach (int key in AllHouses(BuildingDir(t)))
                if (Occupants(folk, key) > Cap)
                    over++;
            NpcProfileStore.MarkDirty();
            NpcWorldStore.MarkDirty();
            NpcSimStore.MarkDirty();
            return "housed " + housed + ", freed " + freed + ", homeless " + homeless + " (was " + beforeHomeless +
                   "), over-cap houses " + over + (list.Count > 0 ? "; e.g. " + string.Join(", ", list.GetRange(0, Mathf.Min(3, list.Count)).ToArray()) : "");
        }
    }
}
