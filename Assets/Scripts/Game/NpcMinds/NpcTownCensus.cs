// NPC Minds - everyone the game places in this town's buildings is a person of the town, not only the few
// the street life made. Houses, guilds, taverns, temples and shops. A child is left to NpcTownChildren.
// A named story person is left alone. Nothing here invents a family.
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Banking;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static class NpcTownCensus
    {
        public static int LastPlaced, LastNew;

        /// <summary>Gives a profile to every grown person the layout stands in a building of the loaded town. Returns how many are new.</summary>
        public static int Register(string region, string town, BuildingDirectory dir)
        {
            LastPlaced = LastNew = 0;
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            if (!NpcMindsConfig.Settings.SocietySim || dir == null || gps == null || !gps.CurrentLocation.Loaded ||
                gps.CurrentRegionName != region || gps.CurrentLocation.Name != town)
                return 0;
            var known = new HashSet<string>();
            foreach (NpcProfile p in NpcProfileStore.All())
                if (p != null && p.Key != null)
                    known.Add(p.Key);
            foreach (DFLocation.BuildingTypes type in System.Enum.GetValues(typeof(DFLocation.BuildingTypes)))
                foreach (BuildingSummary b in dir.GetBuildingsOfType(type))
                {
                    if (DaggerfallBankManager.IsHouseOwned(b.buildingKey))
                        continue;
                    DFLocation location;
                    DFBlock.RmbBlockPeopleRecord[] people = NpcLookLayout.PeopleOf(region, town, b.buildingKey, out location);
                    if (people == null)
                        continue;
                    string place = PlaceName(b.buildingKey, type);
                    bool house = type.ToString().StartsWith("House");
                    foreach (DFBlock.RmbBlockPeopleRecord o in people)
                    {
                        if (NpcTownChildren.IsChild(o) || StoryPerson(o.FactionID))
                            continue;
                        LastPlaced++;
                        int seed;
                        string key = NpcTownChildren.KeyOf(region, town, b.buildingKey, o, location.LocationIndex, out seed);
                        if (known.Contains(key))
                        {
                            // Reason: people counted before offices were read get theirs now (only guild posts cost a look-up).
                            string post = house ? "" : NpcOffice.TitleFor(o.FactionID, b.FactionId);
                            if (post.Length > 0)
                                NpcOffice.Stamp(NpcProfileStore.FindByKey(key), post);
                            continue;
                        }
                        if (Make(region, town, b, o, key, seed, gps.GetNameBankOfCurrentRegion(), place, house) == null)
                            continue;
                        known.Add(key);
                        LastNew++;
                    }
                }
            if (LastNew > 0)
                UnityEngine.Debug.Log("NPC Minds census " + town + ": the game places " + LastPlaced + " grown people in its buildings; " +
                                      LastNew + " of them are townspeople from today.");
            return LastNew;
        }

        /// <summary>True when the game itself draws this person standing in the house they live in.</summary>
        public static bool Placed(NpcProfile p)
        {
            if (p == null || p.HomeKey == 0 || string.IsNullOrEmpty(p.Key) || p.Key.Contains("|past"))
                return false;
            return p.Key.StartsWith(p.Region + "|" + p.Town + "|" + p.HomeKey + "|", System.StringComparison.Ordinal);
        }

        /// <summary>
        /// True for a grown person of a house who has no shop, hall or employer to go to: their day is at home.
        /// Reason: the game can only draw such a person in their house. Sent "to work" with no building to work in,
        /// they were hidden all day and every house stood empty (user report, Dec 2).
        /// </summary>
        public static bool KeepsHouse(NpcProfile p)
        {
            if (p == null || p.Role != "Resident" || p.HomeKey == 0 || p.WorkKey != 0 || p.HasShop)
                return false;
            if (!string.IsNullOrEmpty(p.EmployerKey) || p.Occupation == "child" || p.Occupation == "guard")
                return false;
            return p.Key != null && !p.Key.Contains("|past");
        }

        internal static bool StoryPerson(int factionId)
        {
            FactionFile.FactionData fd;
            return factionId != 0 && GameManager.Instance.PlayerEntity.FactionData.GetFactionData(factionId, out fd) &&
                   fd.type == (int)FactionFile.FactionTypes.Individual;
        }

        static string PlaceName(int buildingKey, DFLocation.BuildingTypes type)
        {
            string name = "";
            try
            {
                TalkManager talk = GameManager.Instance.TalkManager;
                if (talk != null)
                    name = talk.GetBuildingNameForBuildingKey(buildingKey);
            }
            catch (System.Exception)
            {
                name = "";
            }
            return string.IsNullOrEmpty(name) ? type.ToString() : name;
        }

        /// <summary>Makes one grown person of a building. The name bank is that of the town's own region.</summary>
        internal static NpcProfile Make(string region, string town, BuildingSummary b, DFBlock.RmbBlockPeopleRecord o, string key, int nameSeed, DaggerfallWorkshop.Game.Utility.NameHelper.BankTypes bank, string place, bool house)
        {
            Genders gender = (o.Flags & 32) == 32 ? Genders.Female : Genders.Male;
            uint was = DFRandom.Seed;
            DFRandom.srand(nameSeed);
            string name = DaggerfallUnity.Instance.NameHelper.FullName(bank, gender);
            DFRandom.Seed = was;
            Races race = StaticNPC.GetRaceFromFaction(o.FactionID);
            bool service = NpcTarget.IsServiceBuilding(b.BuildingType.ToString());
            var target = new NpcTarget
            {
                Key = key, Name = name, Race = race == Races.None ? "Breton" : race.ToString(), Gender = gender.ToString(),
                Role = house ? "Resident" : "Townsperson", Town = town, Region = region,
                BuildingType = b.BuildingType.ToString(),
                Place = place + " in " + town,
                IsProtected = service, CanLeavePost = !service
            };
            NpcProfile p = NpcProfileStore.GetOrCreate(target);
            // Reason: a guild's officer holds that post whether or not the player has ever met them.
            NpcOffice.Stamp(p, NpcOffice.TitleFor(o.FactionID, b.FactionId));
            // Reason: where the game stands them is a fact. It is not a family.
            if (house)
            {
                p.HomeKey = b.buildingKey;
                if (string.IsNullOrEmpty(p.HomeName))
                    p.HomeName = place;
            }
            else
            {
                p.WorkKey = b.buildingKey;
                if (string.IsNullOrEmpty(p.WorkName))
                    p.WorkName = place;
                if (string.IsNullOrEmpty(p.HomeName))
                    p.HomeName = place;
            }
            NpcProfileStore.MarkDirty();
            return p;
        }
    }
}
