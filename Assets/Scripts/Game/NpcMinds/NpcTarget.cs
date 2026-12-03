// NPC Minds - identify the NPC in front of the player (static shop/house NPCs and walking townsfolk)
using UnityEngine;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;

namespace NpcMinds
{
    public class NpcTarget
    {
        const float MaxTalkDistance = 6f;

        public string Key;
        public string Name;
        public string Race;
        public string Gender;
        public string Role;
        public string Place;
        public string Town;
        public string Region;
        public bool IsGuard;
        public StaticNPC Static;
        public MobilePersonNPC Mobile;
        public string BuildingType = "";
        public bool IsProtected;      // quest, story (individual faction), service provider, child or guard
        public bool IsStaff;          // works in this shop/tavern/guild (a tavern guest is not staff)
        public bool Story;            // a quest person or one of the game's named individuals
        public bool Body;             // a picture NPC Minds put up for this person (not a flat of the game's layout)
        public bool CanLeavePost = true;  // may leave for a while to act with the player (never quest/story people or children)
        public string LegacyKey;      // older key of the same person, for profiles saved before the key changed

        public static NpcTarget FindFaced()
        {
            if (!GameManager.HasInstance || GameManager.Instance.MainCamera == null)
                return null;

            Camera cam = GameManager.Instance.MainCamera;
            Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            int mask = ~(1 << LayerMask.NameToLayer("Player"));
            RaycastHit hit;
            if (!Physics.SphereCast(ray, 0.25f, out hit, MaxTalkDistance, mask, QueryTriggerInteraction.Collide))
                return null;

            StaticNPC staticNpc = hit.collider.GetComponentInParent<StaticNPC>();
            if (staticNpc != null)
                return FromStatic(staticNpc);

            MobilePersonNPC mobile = hit.collider.GetComponentInParent<MobilePersonNPC>();
            if (mobile != null)
                return FromMobile(mobile);

            return null;
        }

        /// <summary>NPC currently open in the vanilla talk window, if any.</summary>
        public static NpcTarget FromTalkManager()
        {
            if (!GameManager.HasInstance || GameManager.Instance.TalkManager == null)
                return null;
            TalkManager tm = GameManager.Instance.TalkManager;
            if (tm.CurrentNPCType == TalkManager.NPCType.Static && tm.StaticNPC != null)
                return FromStatic(tm.StaticNPC);
            if (tm.CurrentNPCType == TalkManager.NPCType.Mobile && tm.MobileNPC != null)
                return FromMobile(tm.MobileNPC);
            return null;
        }

        public static NpcTarget FromStatic(StaticNPC npc)
        {
            var t = BaseTarget();
            t.Static = npc;
            StaticNPC.NPCData data = npc.Data;
            t.Name = npc.DisplayName;
            t.Gender = data.gender.ToString();
            t.Race = RaceName(data.race);
            t.IsStaff = IsStaffOf(data.factionID, t.BuildingType);
            t.Key = KeyOf(t, npc);
            t.Story = IsStory(npc);
            // Reason: a child's picture stands for a child only until that person comes of age (Request M).
            bool child = npc.IsChildNPC && !NpcLifeStage.GrownKey(t.Key);
            t.Role = child ? "Child" : RoleFromFaction(data.factionID, t.IsStaff);
            if (data.hash == 0)
                t.LegacyKey = t.Region + "|" + t.Town + "|" + data.buildingKey + "|0";
            t.IsProtected = child || t.Story || t.IsStaff;
            // Reason: staff may step away from their post for a plan (their service waits until they return);
            // quest and main-story people never do.
            t.CanLeavePost = !(child || t.Story);
            // Reason: a picture NPC Minds put up for one of its own people is that person, wherever it stands.
            NpcProfile own = NpcBody.ProfileOf(npc);
            if (own != null)
            {
                bool young = NpcLifeStage.IsChild(own);
                t.Key = own.Key;
                t.LegacyKey = null;
                t.Name = own.Name;
                t.Town = own.Town;
                t.Region = own.Region;
                t.Race = own.Race;
                t.Gender = own.Gender;
                t.Body = true;
                t.Story = own.StoryPerson;
                t.IsStaff = own.WorkKey != 0 && own.WorkKey == NpcPartnerBody.CurrentBuilding();
                t.IsProtected = own.Protected;
                t.Role = young ? "Child" : string.IsNullOrEmpty(own.Role) ? "Townsperson" : own.Role;
                t.CanLeavePost = !(young || own.StoryPerson);
            }
            return t;
        }

        /// <summary>Key of a static NPC in the currently loaded scene (used to hide absent residents).</summary>
        public static string KeyOf(StaticNPC npc)
        {
            NpcProfile own = NpcBody.ProfileOf(npc);
            return own != null ? own.Key : KeyOf(BaseTarget(), npc);
        }

        // Reason: several NPCs in one building can have hash 0; without the name seed they all shared one profile.
        static string KeyOf(NpcTarget t, StaticNPC npc)
        {
            string id = npc.Data.hash != 0 ? npc.Data.hash.ToString() : "n" + npc.Data.nameSeed;
            return t.Region + "|" + t.Town + "|" + npc.Data.buildingKey + "|" + id;
        }

        /// <summary>
        /// Shop, tavern and bank keepers are merchants; everyone working in a guild hall, temple or palace belongs there.
        /// Reason: tavern guests stand inside a service building too, but they are ordinary townsfolk.
        /// </summary>
        static bool IsStaffOf(int factionId, string buildingType)
        {
            if (!IsServiceBuilding(buildingType))
                return false;
            if (buildingType == "GuildHall" || buildingType == "Temple" || buildingType == "Palace")
                return true;
            FactionFile.FactionData fd;
            return factionId != 0 && GameManager.Instance.PlayerEntity.FactionData.GetFactionData(factionId, out fd) &&
                   fd.sgroup == (int)FactionFile.SocialGroups.Merchants;
        }

        /// <summary>A quest person or one of the game's named individuals: their part in the story never changes.</summary>
        public static bool IsStory(StaticNPC npc)
        {
            return IsQuestNpc(npc) || IsIndividual(npc.Data.factionID);
        }

        public static bool IsQuestNpc(StaticNPC npc)
        {
            return npc.GetComponent<DaggerfallWorkshop.Game.Questing.QuestResourceBehaviour>() != null;
        }

        static bool IsIndividual(int factionId)
        {
            FactionFile.FactionData fd;
            return factionId != 0 && GameManager.Instance.PlayerEntity.FactionData.GetFactionData(factionId, out fd) &&
                   fd.type == (int)FactionFile.FactionTypes.Individual;
        }

        /// <summary>Shops, guilds, temples, taverns, banks, palaces: their keeper must always be there.</summary>
        public static bool IsServiceBuilding(string buildingType)
        {
            if (string.IsNullOrEmpty(buildingType))
                return false;
            return !(buildingType.StartsWith("House") || buildingType == "None" || buildingType == "Ship" || buildingType == "Town23" ||
                     buildingType.StartsWith("Special"));
        }

        public static NpcTarget FromMobile(MobilePersonNPC npc)
        {
            var t = BaseTarget();
            t.Mobile = npc;
            t.Name = string.IsNullOrEmpty(npc.NameNPC) ? "a stranger" : npc.NameNPC;
            t.Gender = npc.Gender.ToString();
            t.Race = RaceName(npc.Race);
            t.IsGuard = npc.IsGuard;
            t.Role = npc.IsGuard ? "City Watch guard" : "Townsperson";
            // Reason: two street walkers can share a display name; face+outfit+gender keep separate lives.
            t.LegacyKey = StreetLegacyKey(t.Region, t.Town, t.Name);
            t.Key = StreetKeyOf(t.Region, t.Town, t.Name, npc.PersonFaceRecordId, npc.PersonOutfitVariant, t.Gender);
            t.BuildingType = "";
            t.IsProtected = npc.IsGuard;
            // Reason: a fighter clicked as this person must open their life, not a new street key.
            NpcFighterWho tagged = npc.GetComponent<NpcFighterWho>();
            if (tagged != null && !string.IsNullOrEmpty(tagged.Key))
            {
                NpcProfile known = NpcProfileStore.FindByKey(tagged.Key);
                if (known != null)
                {
                    t.Key = known.Key;
                    t.Name = known.Name;
                    t.Town = known.Town;
                    t.Region = known.Region;
                    t.Race = known.Race;
                    t.Gender = known.Gender;
                    t.Role = string.IsNullOrEmpty(known.Role) ? "Townsperson" : known.Role;
                    t.IsGuard = false;
                    return t;
                }
            }
            // Reason: the walking body of a partner or outing companion keeps their own profile wherever they are.
            NpcProfile own = NpcPartnerBody.ProfileOf(npc);
            if (own != null)
            {
                t.Key = own.Key;
                t.Name = own.Name;
                t.Town = own.Town;
                t.Region = own.Region;
                // Reason: the body may wear a stand-in sprite (a High Elf drawn as a Breton) - the person keeps their own race.
                t.Race = own.Race;
                t.Gender = own.Gender;
            }
            return t;
        }

        public static string StreetLegacyKey(string region, string town, string name)
        {
            return region + "|" + town + "|street|" + name;
        }

        public static string StreetKeyOf(string region, string town, string name, int face, int outfit, string gender)
        {
            return StreetLegacyKey(region, town, name) + "|" + face + "|" + outfit + "|" + gender;
        }

        /// <summary>H258: same display name, different face/outfit → distinct keys; legacy is name-only.</summary>
        public static string TestStreetKeys()
        {
            string legacy = StreetLegacyKey("Daggerfall", "Gothway Garden", "Same Name");
            string a = StreetKeyOf("Daggerfall", "Gothway Garden", "Same Name", 10, 1, "Female");
            string b = StreetKeyOf("Daggerfall", "Gothway Garden", "Same Name", 11, 2, "Female");
            bool differ = a != b;
            bool legacyOk = a.StartsWith(legacy + "|") && b.StartsWith(legacy + "|") &&
                            !a.Equals(legacy) && a.Contains("|10|1|Female");
            bool ok = differ && legacyOk;
            NpcHandover.Dbg("H258", "street keys", "{\"differ\":" + NpcHandover.B(differ) +
                ",\"legacyOk\":" + NpcHandover.B(legacyOk) + ",\"ok\":" + NpcHandover.B(ok) + "}");
            return "differ=" + differ + " legacyOk=" + legacyOk + " ok=" + ok;
        }

        static NpcTarget BaseTarget()
        {
            var t = new NpcTarget();
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            t.Region = gps != null ? gps.CurrentRegionName : "the Iliac Bay";
            t.Town = (gps != null && gps.CurrentLocation.Loaded) ? gps.CurrentLocation.Name : "the wilds";
            t.Place = t.Town;

            PlayerEnterExit pee = GameManager.Instance.PlayerEnterExit;
            if (pee != null && pee.IsPlayerInsideBuilding)
            {
                string building = pee.BuildingDiscoveryData.displayName;
                if (string.IsNullOrEmpty(building))
                    building = pee.BuildingType.ToString();
                t.Place = building + " in " + t.Town;
                t.BuildingType = pee.BuildingType.ToString();
            }
            return t;
        }

        static string RoleFromFaction(int factionId, bool staff)
        {
            if (factionId != 0 && GameManager.Instance.PlayerEntity != null)
            {
                FactionFile.FactionData fd;
                if (GameManager.Instance.PlayerEntity.FactionData.GetFactionData(factionId, out fd) && !string.IsNullOrEmpty(fd.name))
                {
                    if (fd.type == (int)FactionFile.FactionTypes.Individual)
                        return "Notable person";
                    return "Member of " + fd.name;
                }
            }

            PlayerEnterExit pee = GameManager.Instance.PlayerEnterExit;
            if (pee != null && pee.IsPlayerInsideBuilding)
                return staff ? "Works at the " + pee.BuildingType : IsServiceBuilding(pee.BuildingType.ToString()) ? "Visitor here, not one of the staff" : "Resident";
            return "Resident";
        }

        static string RaceName(Races race)
        {
            if (race == Races.None && GameManager.Instance.PlayerGPS != null)
                race = GameManager.Instance.PlayerGPS.GetRaceOfCurrentRegion();
            return race == Races.None ? "Breton" : race.ToString();
        }
    }
}
