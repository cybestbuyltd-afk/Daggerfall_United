// NPC Minds - one more "-npclife" check in the world: the home a partner shares with the player.
// Reason: a partner who lives in a house the town built is recorded on the key of the plan that house borrowed
// (D24). Sharing the home by that key handed the player the house the plan came from - another family's home, or
// an empty house - under the built house's name. And the shared home was taken back the moment the partner
// became the player's husband or wife (only the word "partner" counted as being together). The check makes a
// partner in a built house and in a house of the game's own, shares the home, marries, and ends it: the house
// that becomes the player's is the one she lives in, it stays through the wedding, and goes back when it is over.
// Nothing of it stays: the player's own house in the region, the shared-home record and the map are put back.
using System;
using System.Collections.Generic;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Banking;
using DaggerfallWorkshop.Game.Serialization;

namespace NpcMinds
{
    public static class NpcLifeSharedHome
    {
        const string What = "the home a partner shares with the player is the house they live in, and stays shared when they marry";

        static readonly List<int> keys = new List<int>();
        static readonly List<bool> known = new List<bool>();
        static readonly List<PlayerGPS.DiscoveredBuilding> was = new List<PlayerGPS.DiscoveredBuilding>();

        static string OnMap(PlayerGPS gps, int key)
        {
            PlayerGPS.DiscoveredBuilding db;
            return gps.GetDiscoveredBuilding(key, out db) ? (db.displayName ?? "") : "(not on the map)";
        }

        /// <summary>Notes what the map holds for this building, to put it back when the check is over.</summary>
        internal static void Note(PlayerGPS gps, int key)
        {
            PlayerGPS.DiscoveredBuilding db;
            keys.Add(key);
            known.Add(gps.GetDiscoveredBuilding(key, out db));
            was.Add(db);
        }

        internal static void PutBack(PlayerGPS gps)
        {
            for (int i = 0; i < keys.Count; i++)
            {
                PlayerGPS.DiscoveredBuilding now;
                bool isKnown = gps.GetDiscoveredBuilding(keys[i], out now);
                if (!known[i])
                {
                    if (isKnown)
                        gps.UndiscoverBuilding(keys[i]);
                    continue;
                }
                if (isKnown && now.displayName == was[i].displayName)
                    continue;
                gps.DiscoverBuilding(keys[i], was[i].displayName);
                if (!string.IsNullOrEmpty(was[i].customUserDisplayName))
                    gps.SetDiscoveredBuildingCustomName(keys[i], was[i].customUserDisplayName);
            }
            keys.Clear();
            known.Clear();
            was.Clear();
        }

        static bool Alive(NpcProfile p)
        {
            return p != null && p.Status != "dead" && p.Status != "exiled";
        }

        /// <summary>A night at her home, a walk home with her and a meeting at her home go by the door of the house she lives in.</summary>
        static bool Ways(NpcProfile she, int door, int wrong, string town, WorldState w, out string text)
        {
            int today = NpcProfileStore.CurrentDay();
            bool night = NpcPartnerLife.NightAt(door, NpcLifeLive.region, town, today) == she && (wrong == 0 || NpcPartnerLife.NightAt(wrong, NpcLifeLive.region, town, today) != she);
            string walk = NpcPartnerBody.StartOuting(she, NpcPartnerBody.GoHome, null);
            int walkTo = w.OutingBuilding;
            NpcPartnerBody.EndOuting(she, null);
            she.Status = "home";
            string meet = NpcDates.Arrange(she, NpcDates.MeetHome, 12, "");
            int meetAt = w.DateBuilding;
            NpcDates.Clear();
            // Reason: with romance switched off in the settings nobody walks home with the player - not a fault.
            bool asked = !string.IsNullOrEmpty(walk) && !string.IsNullOrEmpty(meet);
            text = "a night in that house is a night with her=" + night +
                   (asked ? ", walking home with her leads to building " + walkTo + ", a meeting at her home is at building " + meetAt
                          : ", the walk home and the meeting at home were NOT RUN (she would not go)");
            return night && (!asked || (walkTo == door && meetAt == door));
        }

        static int Owned(HouseData_v1[] houses, int ri)
        {
            return houses[ri] != null ? houses[ri].buildingKey : 0;
        }

        public static void Check()
        {
            GameManager gm = GameManager.Instance;
            PlayerGPS gps = gm.PlayerGPS;
            string region = NpcLifeLive.region, town = NpcLifeLive.town;
            int ri = gps.CurrentRegionIndex;
            HouseData_v1[] houses = DaggerfallBankManager.Houses;
            WorldState w = NpcWorldStore.World;
            if (houses == null || ri < 0 || ri >= houses.Length || w == null)
            {
                NpcLifeLive.Say("the check on a shared home was NOT RUN - no region to own a house in");
                return;
            }
            // Reason: the player's own house in this region, and whatever was shared, are put back at the end.
            HouseData_v1 had = houses[ri];
            string hadOwner = w.SharedHomeOwner, hadPartner = w.PartnerKey;
            int hadRegion = w.SharedHomeRegion, hadKey = w.SharedHomeKey;
            string outKey = w.OutingKey, outDest = w.OutingDest, dateKey = w.DateKey, dateDest = w.DateDest, datePlace = w.DatePlace;
            int outBuilding = w.OutingBuilding, outUntil = w.OutingUntilMinute, dateBuilding = w.DateBuilding, dateAt = w.DateAtMinute;
            bool outArrived = w.OutingArrived, dateMet = w.DateMet;
            NpcProfile she = null;
            try
            {
                BuildingDirectory dir = gm.StreamingWorld != null ? gm.StreamingWorld.GetCurrentBuildingDirectory() : null;
                TownSim ts = NpcSimStore.Town(region, town);
                if (dir == null || ts == null || ts.Projects == null)
                {
                    NpcLifeLive.Say("the check on a shared home was NOT RUN - the town's list of buildings is not there");
                    return;
                }
                List<NpcProfile> folk = NpcProfileStore.AllInTown(region, town);
                Project site = null;
                foreach (Project pr in ts.Projects)
                {
                    BuildingSummary sum;
                    if (pr != null && pr.Status == "done" && pr.TemplateKey != 0 && pr.Kind == "house" && !string.IsNullOrEmpty(pr.Name) &&
                        dir.GetBuildingSummary(NpcSiteDoors.KeyOf(pr), out sum) && NpcBuiltHomes.Family(folk, pr).Count > 0)
                    {
                        site = pr;
                        break;
                    }
                }
                int own = 0, next = 0;
                foreach (int k in NpcHomes.AllHouses(dir))
                {
                    if (NpcHomes.Occupants(folk, k) != 0 || ts.Projects.Exists(x => x != null && x.TemplateKey == k))
                        continue;
                    if (own == 0)
                        own = k;
                    else if (next == 0)
                        next = k;
                }
                if (own == 0)
                {
                    NpcLifeLive.Say("the check on a shared home was NOT RUN - no empty house here to stand for the partner's home");
                    return;
                }
                NpcProfile other = folk.Find(Alive);
                houses[ri] = new HouseData_v1 { regionIndex = ri };
                w.SharedHomeOwner = "";
                w.SharedHomeKey = 0;
                w.SharedHomeRegion = -1;
                she = NpcProfileStore.GetOrCreate(new NpcTarget
                {
                    Key = region + "|" + town + "|987673|n2", Name = "Check Partner", Race = "Breton", Gender = "Female",
                    Role = "Townsperson", Town = town, Region = region, Place = town
                });
                she.Occupation = "weaver";
                she.Status = "home";
                she.Age = 30;
                she.AgeDay = NpcWorldStore.Today();
                she.BondSinceDay = NpcWorldStore.Today();
                w.PartnerKey = she.Key;
                string builtText = "no built house with a door and a family here - that part was NOT RUN";
                bool builtOk = true;
                if (site != null)
                {
                    // 1. she lives in a built house: that house, by its own door, becomes the player's
                    int plan = site.TemplateKey, door = NpcSiteDoors.KeyOf(site);
                    Note(gps, plan);
                    Note(gps, door);
                    she.HomeKey = plan;
                    she.HomeName = site.Name;
                    she.Bond = NpcRomance.Partner;
                    string planWas = OnMap(gps, plan);
                    string said = NpcRomance.ShareHome(she);
                    int got = Owned(houses, ri);
                    string planNow = OnMap(gps, plan), doorNow = OnMap(gps, door);
                    bool right = got == door && DaggerfallBankManager.IsHouseOwned(door) && !DaggerfallBankManager.IsHouseOwned(plan) &&
                                 w.SharedHomeKey == door && w.SharedHomeOwner == she.Key && doorNow == site.Name && planNow == planWas;
                    string waysText;
                    bool ways = Ways(she, door, plan, town, w, out waysText);
                    // 2. they marry: the home stays shared, and nobody else becomes the partner beside her
                    she.Bond = NpcPartnerLife.Spouse;
                    NpcSharedHome.Check();
                    bool wed = got != 0 && Owned(houses, ri) == got && w.SharedHomeOwner == she.Key;
                    bool taken = other != null && NpcRomance.Taken(other) == she;
                    // 3. it is over: the house goes back
                    she.Bond = "";
                    NpcSharedHome.Check();
                    bool back = Owned(houses, ri) == 0 && string.IsNullOrEmpty(w.SharedHomeOwner);
                    builtOk = right && ways && wed && taken && back;
                    builtText = "she lives in '" + site.Name + "' (built; plan " + plan + ", own door " + door + "): told '" + said +
                                "', the player's house is building " + got + " (the built house=" + (got == door) + "), the built house on the map '" + doorNow +
                                "', the house the plan came from on the map '" + planNow + "' (was '" + planWas + "') (right=" + right +
                                "); " + waysText + " (right=" + ways + "); married: still the player's home=" + wed + ", the player is taken for anybody else=" + taken +
                                "; no longer together: the house went back=" + back;
                }
                // 4. she lives in a house of the game's own: that house, under its household's name
                Note(gps, own);
                houses[ri] = new HouseData_v1 { regionIndex = ri };
                she.HomeKey = own;
                she.HomeName = she.Name + "'s house";
                she.Bond = NpcRomance.Partner;
                NpcRomance.ShareHome(she);
                int got2 = Owned(houses, ri);
                string ownNow = OnMap(gps, own);
                bool right2 = got2 == own && DaggerfallBankManager.IsHouseOwned(own) && w.SharedHomeKey == own && ownNow == she.HomeName;
                string waysText2;
                bool ways2 = Ways(she, own, 0, town, w, out waysText2);
                // 5. she moves: the shared house follows her
                string moveText = "no second empty house, so a move was not asked";
                bool moved = true;
                if (next != 0)
                {
                    Note(gps, next);
                    she.HomeKey = next;
                    she.HomeName = she.Name + "'s house";
                    NpcSharedHome.Check();
                    int got3 = Owned(houses, ri);
                    moved = got3 == next && w.SharedHomeKey == next && !DaggerfallBankManager.IsHouseOwned(own);
                    moveText = "she moves from house " + own + " to house " + next + ": the player's house is building " + got3 + " (followed=" + moved + ")";
                }
                she.Bond = NpcPartnerLife.Spouse;
                NpcSharedHome.Check();
                int stay = next != 0 ? next : got2;
                bool wed2 = stay != 0 && Owned(houses, ri) == stay && w.SharedHomeOwner == she.Key;
                she.Bond = "";
                NpcSharedHome.Check();
                bool back2 = Owned(houses, ri) == 0 && string.IsNullOrEmpty(w.SharedHomeOwner);
                NpcLifeLive.Check(What, builtOk && right2 && ways2 && moved && wed2 && back2,
                    she.Name + ", the player's partner: " + builtText + "; she lives in house " + own + " of the game's own: the player's house is building " + got2 +
                    ", on the map '" + ownNow + "' (right=" + right2 + "); " + waysText2 + " (right=" + ways2 + "); " + moveText +
                    "; married: still the player's home=" + wed2 + "; no longer together: the house went back=" + back2);
            }
            catch (Exception ex)
            {
                NpcLifeLive.Check(What, false, ex.ToString());
            }
            // Reason: the player's house, the shared-home record, the made partner and the map are as they were.
            try
            {
                if (Owned(houses, ri) != 0 && SaveLoadManager.StateManager != null)
                    SaveLoadManager.StateManager.RemovePermanentScene(DaggerfallInterior.GetSceneName(houses[ri].mapID, houses[ri].buildingKey));
            }
            catch (Exception) { }
            houses[ri] = had;
            w.SharedHomeOwner = hadOwner;
            w.SharedHomeRegion = hadRegion;
            w.SharedHomeKey = hadKey;
            w.PartnerKey = hadPartner;
            w.OutingKey = outKey; w.OutingDest = outDest; w.OutingBuilding = outBuilding; w.OutingUntilMinute = outUntil; w.OutingArrived = outArrived;
            w.DateKey = dateKey; w.DateDest = dateDest; w.DatePlace = datePlace; w.DateBuilding = dateBuilding; w.DateAtMinute = dateAt; w.DateMet = dateMet;
            if (she != null)
            {
                she.Bond = "";
                she.HomeKey = 0;
                she.HomeName = "";
                she.Status = "exiled";
            }
            try
            {
                PutBack(gps);
            }
            catch (Exception ex)
            {
                NpcLifeLive.Say("the check on a shared home could not put the map back: " + ex.Message);
            }
        }
    }
}
