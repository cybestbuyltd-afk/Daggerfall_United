// NPC Minds - the children the game itself places in a town's houses are townspeople from the first visit.
// Reason: such a child became a person only once the player spoke to them. Until then the town did not know them:
// their day never said "play", so no child ever stood in the street of a new game, and a house that a household
// moved into dropped them as a face nobody owned. Nothing is invented here - only the game's own layout is read.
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
    public static class NpcTownChildren
    {
        const int ChildrenFaction = 514, Youngest = 5, Ages = 9;

        /// <summary>The last look at a town: children the layout places in its houses, and how many became townspeople then.</summary>
        public static int LastPlaced, LastNew;

        /// <summary>True for a layout record the game draws as a child (the same rule as StaticNPC.IsChildNPC).</summary>
        public static bool IsChild(DFBlock.RmbBlockPeopleRecord o)
        {
            return TextureReader.IsChildNPCTexture(o.TextureArchive, o.TextureRecord) || o.FactionID == ChildrenFaction;
        }

        /// <summary>The key the standing figure of this layout person carries (NpcTarget.KeyOf), and the seed of their name.</summary>
        public static string KeyOf(string region, string town, int building, DFBlock.RmbBlockPeopleRecord o, int locationIndex, out int nameSeed)
        {
            int hash = StaticNPC.GetPositionHash(o.XPos, o.YPos, o.ZPos);
            // Reason: the same sum StaticNPC.SetLayoutData makes - the name and the key must be the figure's own.
            nameSeed = (int)o.Position ^ building + locationIndex;
            return region + "|" + town + "|" + building + "|" + (hash != 0 ? hash.ToString() : "n" + nameSeed);
        }

        /// <summary>
        /// Makes every child the layout places in a house of the loaded town a townsperson, once. Returns how many are new.
        /// Someone already known under that key (also grown up, dead or moved away) is left exactly as they are.
        /// </summary>
        public static int Register(string region, string town, BuildingDirectory dir)
        {
            LastPlaced = LastNew = 0;
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            if (!NpcMindsConfig.Settings.SocietySim || dir == null || gps == null || !gps.CurrentLocation.Loaded ||
                gps.CurrentRegionName != region || gps.CurrentLocation.Name != town)
                return 0;
            var known = new HashSet<string>();
            foreach (NpcProfile p in NpcProfileStore.All())
                if (p != null && p.Region == region && p.Town == town && p.Key != null)
                    known.Add(p.Key);
            // Reason: the game also stands children in taverns, temples and guilds, not only in houses.
            foreach (DFLocation.BuildingTypes type in System.Enum.GetValues(typeof(DFLocation.BuildingTypes)))
                foreach (BuildingSummary b in dir.GetBuildingsOfType(type))
                {
                    // Reason: the game takes the people out of a house the player owns.
                    if (DaggerfallBankManager.IsHouseOwned(b.buildingKey))
                        continue;
                    DFLocation location;
                    DFBlock.RmbBlockPeopleRecord[] people = NpcLookLayout.PeopleOf(region, town, b.buildingKey, out location);
                    if (people == null)
                        continue;
                    foreach (DFBlock.RmbBlockPeopleRecord o in people)
                    {
                        if (!IsChild(o))
                            continue;
                        LastPlaced++;
                        int seed;
                        string key = KeyOf(region, town, b.buildingKey, o, location.LocationIndex, out seed);
                        if (known.Contains(key) || MovedAway(known, key))
                            continue;
                        if (Make(region, town, b, o, key, seed, gps.GetNameBankOfCurrentRegion()) == null)
                            continue;
                        known.Add(key);
                        LastNew++;
                    }
                }
            foreach (NpcProfile p in NpcProfileStore.AllInTown(region, town))
                if (p != null && (p.Role == "Child" || NpcLifeStage.IsChild(p)))
                    NpcChildMind.Settle(p);
            if (LastNew > 0)
                UnityEngine.Debug.Log("NPC Minds children " + town + ": the game places " + LastPlaced + " in its buildings; " + LastNew +
                                      " of them are townspeople from today.");
            return LastNew;
        }

        /// <summary>True when the person of this key was archived ("|past"): they are not made a second time.</summary>
        static bool MovedAway(HashSet<string> known, string key)
        {
            string past = key + "|past";
            foreach (string k in known)
                if (k.StartsWith(past))
                    return true;
            return false;
        }

        internal static NpcProfile Make(string region, string town, BuildingSummary b, DFBlock.RmbBlockPeopleRecord o, string key, int nameSeed, DaggerfallWorkshop.Game.Utility.NameHelper.BankTypes bank)
        {
            // Reason: one of the game's named people belongs to its story; the story decides about them.
            FactionFile.FactionData fd;
            if (o.FactionID != 0 && GameManager.Instance.PlayerEntity.FactionData.GetFactionData(o.FactionID, out fd) &&
                fd.type == (int)FactionFile.FactionTypes.Individual)
                return null;
            Genders gender = (o.Flags & 32) == 32 ? Genders.Female : Genders.Male;
            // Reason: the seed and name bank of the standing figure (StaticNPC.DisplayName), so the child met in the
            // house is this person by name too. The game's own random numbers are left where they were.
            uint was = DFRandom.Seed;
            DFRandom.srand(nameSeed);
            string name = DaggerfallUnity.Instance.NameHelper.FullName(bank, gender);
            DFRandom.Seed = was;
            Races race = StaticNPC.GetRaceFromFaction(o.FactionID);
            string house = NpcEmptyHomeDoor.OwnerLabel(b.buildingKey, region, town);
            var target = new NpcTarget
            {
                Key = key, Name = name, Race = race == Races.None ? "Breton" : race.ToString(), Gender = gender.ToString(),
                Role = "Child", Town = town, Region = region, BuildingType = b.BuildingType.ToString(),
                Place = (string.IsNullOrEmpty(house) || house == "this house" ? "a house" : house) + " in " + town,
                IsProtected = true, CanLeavePost = false
            };
            NpcProfile c = NpcProfileStore.GetOrCreate(target);
            c.Status = "home";
            c.Gold = 0;
            c.Skill = 0;
            // Reason: the same age for the same child in every game; birthdays fall on different days of the year.
            int h = NpcLook.FlatHash(c) & 0xffffff;
            c.Age = Youngest + h % Ages;
            c.AgeDay = System.Math.Max(0, NpcWorldStore.Today() - h / Ages % NpcLifeStage.Year);
            // Reason: who their parents are is not recorded anywhere, so the record does not name any.
            c.Bio = name + " is a child who lives in " + town + ".";
            NpcLook.Ensure(c);
            NpcProfileStore.MarkDirty();
            return c;
        }
    }
}
