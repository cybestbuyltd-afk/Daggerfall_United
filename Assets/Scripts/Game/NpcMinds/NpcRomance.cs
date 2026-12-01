// NPC Minds - romance with the player: flirting, sweethearts and a partner who shares her real house
// (it becomes the player's home in that region). Partners never vanish with town life: only death,
// or a kidnapping the player can rescue them from.
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcRomance
    {
        public const string Sweetheart = "sweetheart", Partner = "partner";
        const int SweetheartOpinion = 40, PartnerOpinion = 60, BreakUpOpinion = -20;
        const int KidnapChanceInverse = 90, KidnapCalmDays = 7, RescueOpinion = 25;

        public static bool IsBonded(NpcProfile p)
        {
            return p != null && !string.IsNullOrEmpty(p.Bond);
        }

        public static string Her(NpcProfile p) { return p.Gender == "Male" ? "his" : "her"; }
        public static string Them(NpcProfile p) { return p.Gender == "Male" ? "him" : "her"; }

        /// <summary>Romance steps and "spread the word" from the reply. Returns a line for the player, or empty.</summary>
        public static string Apply(NpcProfile p, NpcReply r)
        {
            string extra = "";
            if (r.SpreadWord && p.Disposition >= -10)
                SpreadHelpWord(p);
            if (!NpcMindsConfig.Settings.AllowRomance || string.IsNullOrEmpty(r.Romance) || p.Occupation == "child")
                return extra;
            // Reason: only real courting stirs jealousy; "none" or a stray word from the AI is not romance.
            if (r.Romance == "flirt" || r.Romance == "marry" || r.Romance == Sweetheart || r.Romance == Partner)
                NpcFeelings.OnRomance(p, r);

            switch (r.Romance)
            {
                case "marry":
                    NpcSession s = NpcSession.Current;
                    extra = NpcPartnerLife.Propose(p, s != null && s.Profile == p ? s.Target : null);
                    break;
                case "flirt":
                    NpcProfileStore.AddMemory(p, "The stranger flirted with me, and I liked it.");
                    break;
                case Sweetheart:
                    if (p.Bond == "" && p.Disposition >= SweetheartOpinion)
                        extra = BecomeSweethearts(p);
                    break;
                case Partner:
                    if (p.Bond != Partner && p.Bond != NpcPartnerLife.Spouse && p.Disposition >= PartnerOpinion)
                        extra = BecomePartners(p);
                    // Reason: "ask again to be shown the home" must work - a partner whose home is not shared yet shares it now.
                    else if ((p.Bond == Partner || p.Bond == NpcPartnerLife.Spouse) && NpcWorldStore.World.SharedHomeOwner != p.Key &&
                             p.Town == GameManager.Instance.PlayerGPS.CurrentLocation.Name && EnsureHome(p))
                        extra = "(" + ShareHome(p) + ")";
                    break;
                case "break_up":
                    if (p.Bond != "")
                        extra = BreakUp(p);
                    break;
            }
            return extra;
        }

        static void SpreadHelpWord(NpcProfile p)
        {
            TownState town = NpcWorldStore.Town(p.Region, p.Town);
            if (town.HelpOfferedDay == NpcProfileStore.CurrentDay())
                return;
            town.HelpOfferedDay = NpcProfileStore.CurrentDay();
            town.HelpVisits = 0;
            NpcProfileStore.AddMemory(p, "The stranger offers help to anyone in need. I promised to tell people.");
            NpcWorldStore.AddGossip(town, p.Name + " says the stranger will help anyone in need who asks.", 2);
        }

        static string BecomeSweethearts(NpcProfile p)
        {
            p.Bond = Sweetheart;
            p.BondSinceDay = NpcProfileStore.CurrentDay();
            NpcProfileStore.AddMemory(p, "The stranger and I are sweethearts now.");
            TownState town = NpcWorldStore.Town(p.Region, p.Town);
            NpcWorldStore.AddEvent(town, p.Name + " is courting the stranger.");
            Jealousy(p, town);
            EnsureHome(p);
            return "(" + p.Name + " is now your sweetheart.)";
        }

        static string BecomePartners(NpcProfile p)
        {
            WorldState w = NpcWorldStore.World;
            NpcProfile old = Taken(p);
            if (old != null)
                return "(You already share a home with " + old.Name + ".)";
            if (p.Bond == "")
                Jealousy(p, NpcWorldStore.Town(p.Region, p.Town));
            p.Bond = Partner;
            p.BondSinceDay = NpcProfileStore.CurrentDay();
            w.PartnerKey = p.Key;
            NpcProfileStore.AddMemory(p, "The stranger is my partner now. My home is theirs.");
            NpcWorldStore.AddEvent(NpcWorldStore.Town(p.Region, p.Town), p.Name + " and the stranger now share a home.");
            if (!EnsureHome(p))
                return "(" + p.Name + " is now your partner. Ask again in " + p.Town + " to be shown " + Her(p) + " home.)";
            return "(" + p.Name + " is now your partner. " + ShareHome(p) + ")";
        }

        /// <summary>The one the player already lives with, when that is not this person; null when the player is free.</summary>
        internal static NpcProfile Taken(NpcProfile p)
        {
            WorldState w = NpcWorldStore.World;
            NpcProfile old = string.IsNullOrEmpty(w.PartnerKey) || (p != null && w.PartnerKey == p.Key) ? null : NpcProfileStore.FindByKey(w.PartnerKey);
            // Reason: the one the player married is still the one they live with - only "partner" counted, so
            // the player could take a second partner beside a wife or husband.
            return old != null && (old.Bond == Partner || old.Bond == NpcPartnerLife.Spouse) && old.Status != "dead" ? old : null;
        }

        static string BreakUp(NpcProfile p)
        {
            string was = p.Bond;
            p.Bond = "";
            p.Disposition = Mathf.Min(p.Disposition, BreakUpOpinion + 10);
            NpcProfileStore.AddMemory(p, "The stranger and I are no longer together.");
            NpcFeelings.Feel(p, 0, 25, 0, was == Sweetheart ? 40 : 60, 0, "the stranger and I broke apart");
            if (was != Sweetheart && NpcWorldStore.World.PartnerKey == p.Key)
                NpcWorldStore.World.PartnerKey = "";
            NpcPartnerBody.EndOuting(p, null);
            return "(" + p.Name + " is no longer your " + was + ".)";
        }

        /// <summary>A married NPC's spouse finds out and turns against the player.</summary>
        static void Jealousy(NpcProfile p, TownState town)
        {
            if (string.IsNullOrEmpty(p.Spouse))
                return;
            NpcProfile spouse = NpcProfileStore.FindByName(p.Region, p.Town, p.Spouse);
            if (spouse != null)
            {
                spouse.Disposition = Mathf.Min(spouse.Disposition, -50);
                NpcProfileStore.AddMemory(spouse, "My spouse " + p.Name + " is carrying on with the stranger. I will not stand for it.");
            }
            NpcWorldStore.AddGossip(town, p.Name + " is carrying on with the stranger behind " + p.Spouse + "'s back!", -4);
        }

        /// <summary>Finds (or assigns) their real house in town and marks it on the map. False if the player is elsewhere or every house is full.</summary>
        public static bool EnsureHome(NpcProfile p)
        {
            if (p.HomeKey != 0)
                return true;
            GameManager gm = GameManager.Instance;
            if (!gm.PlayerGPS.CurrentLocation.Loaded || gm.PlayerGPS.CurrentLocation.Name != p.Town)
                return false;
            BuildingDirectory dir = gm.StreamingWorld.GetCurrentBuildingDirectory();
            if (dir == null)
                return false;

            List<NpcProfile> folk = NpcProfileStore.AllInTown(p.Region, p.Town);
            // Reason: house NPCs already live somewhere real; their key is region|town|buildingKey|hash - take it only if there is room.
            string[] parts = p.Key.Split('|');
            int key;
            if (parts.Length == 4 && int.TryParse(parts[2], out key) && key != 0 && IsHouse(dir, key) && !NpcSiteDoors.IsSiteKey(key) &&
                NpcHomes.Occupants(folk, key) < NpcHomes.Cap)
            {
                NpcHomes.Take(p, key);
                return true;
            }
            key = NpcHomes.FreeHouse(NpcHomes.AllHouses(dir), folk, p);
            if (key == 0)
            {
                // Reason: every house is full - they stay homeless until a bed frees or the town builds.
                p.Home = NpcHomes.Homeless;
                NpcSimStore.Life(p).Home = NpcHomes.Homeless;
                return false;
            }
            NpcHomes.Take(p, key);
            return true;
        }

        static bool IsHouse(BuildingDirectory dir, int key)
        {
            BuildingSummary b;
            return dir.GetBuildingSummary(key, out b) && b.BuildingType >= DFLocation.BuildingTypes.House1 &&
                   b.BuildingType <= DFLocation.BuildingTypes.House4 && b.FactionId == 0;
        }

        /// <summary>Makes the partner's house the player's home in this region (unlocked, restful, saved with the game).</summary>
        internal static string ShareHome(NpcProfile p)
        {
            GameManager gm = GameManager.Instance;
            int region = gm.PlayerGPS.CurrentRegionIndex;
            BuildingDirectory dir = gm.StreamingWorld.GetCurrentBuildingDirectory();
            // Reason: someone living in a house the town built carries the key of the plan that house borrowed.
            // By that key the player was given the house the plan came from - another family's home - under the
            // built house's name. The home that is shared is the one they live in, by its own door.
            int key = NpcSiteDoors.HomeDoor(p);
            Project site = NpcSiteDoors.IsSiteKey(key) ? NpcSiteDoors.BuiltOn(p, p.HomeKey, true) : null;
            BuildingSummary house;
            if (region < 0 || dir == null)
                return p.HomeName + " is marked on your map.";
            if (site != null && !dir.GetBuildingSummary(key, out house))
                NpcSiteDoors.Mark(site);
            if (!dir.GetBuildingSummary(key, out house))
                return site != null ? p.HomeName + " is not ready to be your home yet - ask again later." : p.HomeName + " is marked on your map.";
            DaggerfallWorkshop.Game.Serialization.HouseData_v1 mine = DaggerfallWorkshop.Game.Banking.DaggerfallBankManager.Houses[region];
            if (mine != null && mine.buildingKey > 0 && mine.buildingKey != key)
                return "You already own a house in this region, so " + p.HomeName + " stays " + Her(p) + "s - it is marked on your map.";
            DaggerfallWorkshop.Game.Banking.DaggerfallBankManager.AllocateHouseToPlayer(house, region);
            NpcSharedHome.Lent(p, region, key);
            // Reason: the game writes "<player>'s residence" on the house it hands over; the map carries the name
            // the household goes by - a built house's own name at its own door.
            if (site == null)
                NpcHouseName.Publish(p.HomeKey, true);
            else if (!string.IsNullOrEmpty(site.Name))
                gm.PlayerGPS.DiscoverBuilding(key, site.Name);
            return p.HomeName + " is your home now too - marked on your map.";
        }

        /// <summary>A tavern in the current town to go to together; marked on the map.</summary>
        public static int FindTavern(out string name)
        {
            return FindTavern(null, out name);
        }

        /// <summary>Prefers the tavern named in the hint (what was said), so they go where they said they would.</summary>
        public static int FindTavern(string hint, out string name)
        {
            int named = NpcTownGuide.TavernNamed(hint, out name);
            if (named != 0)
            {
                GameManager.Instance.PlayerGPS.DiscoverBuilding(named);
                return named;
            }
            name = "the tavern";
            BuildingDirectory dir = GameManager.Instance.StreamingWorld.GetCurrentBuildingDirectory();
            if (dir == null)
                return 0;
            List<BuildingSummary> taverns = dir.GetBuildingsOfType(DFLocation.BuildingTypes.Tavern);
            if (taverns.Count == 0)
                return 0;
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            BuildingSummary pick = taverns[0];
            foreach (BuildingSummary b in taverns)
                if (gps.HasDiscoveredBuilding(b.buildingKey))
                {
                    pick = b;
                    break;
                }
            gps.DiscoverBuilding(pick.buildingKey);
            PlayerGPS.DiscoveredBuilding found;
            if (gps.GetDiscoveredBuilding(pick.buildingKey, out found) && !string.IsNullOrEmpty(found.displayName))
                name = found.displayName;
            return pick.buildingKey;
        }

        /// <summary>Prompt lines about the relationship with the player.</summary>
        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            if (!NpcMindsConfig.Settings.AllowRomance)
                return;
            if (p.Bond == Sweetheart)
                sb.Append("You and the player are sweethearts (since ").Append(NpcDays.Date(p.BondSinceDay)).Append("). You care for them and show it.\n");
            else if (p.Bond == Partner)
                sb.Append("The player is your partner; you share your home (").Append(string.IsNullOrEmpty(p.HomeName) ? "your house" : p.HomeName)
                  .Append(") and your life. You love them and show it.\n");
            else if (p.Bond == NpcPartnerLife.Spouse)
                sb.Append("The player is your husband or wife, wed since ").Append(NpcDays.Date(p.BondSinceDay)).Append("; you share ")
                  .Append(string.IsNullOrEmpty(p.HomeName) ? "your house" : p.HomeName).Append(" and your whole life.\n");
            if (!IsBonded(p))
            {
                foreach (NpcProfile lover in NpcProfileStore.AllBonded())
                    if (lover.Town == p.Town && lover.Status != "dead")
                    {
                        sb.Append("Everyone in town knows the player is with ").Append(lover.Name).Append(" (their ").Append(lover.Bond).Append(").\n");
                        break;
                    }
            }
            NpcPartnerBody.DescribeOuting(sb, p);
        }

        public static void Rules(StringBuilder sb)
        {
            if (!NpcMindsConfig.Settings.AllowRomance)
                return;
            sb.Append("romance: the player may flirt with you. React as fits your personality, opinion, age and whether you are married ")
              .Append("(a married person may refuse, or be tempted). Feelings grow slowly over several talks. ")
              .Append("\"flirt\" = you enjoyed their flirting; \"sweetheart\" = you agree to be together (only with real feelings, opinion 40+); ")
              .Append("\"partner\" = you agree to share your home and life (only after courting, opinion 60+); ")
              .Append("\"marry\" = you accept the player's proposal of marriage (only if already partners for some days and opinion 75+); ")
              .Append("\"break_up\" = you end it. Else empty.\n");
            sb.Append("spread_word: true only when the player asks you to tell people that anyone in need can come to them, and you agree.\n");
        }

        /// <summary>Town day: a partner or sweetheart may be kidnapped (rarely); the player can rescue them.</summary>
        public static void Day(TownState t, List<NpcProfile> folk, int day, System.Random rng)
        {
            if (!NpcMindsConfig.Settings.AllowRomance)
                return;
            foreach (NpcProfile p in folk)
            {
                if (!IsBonded(p) || p.Status != "home" || day < p.BondSinceDay + KidnapCalmDays || rng.Next(KidnapChanceInverse) != 0)
                    continue;
                string dungeon = SocietySim.RandomDungeon(rng);
                if (dungeon == null)
                    return;
                NpcPartnerBody.EndOuting(p, null);
                p.Status = "kidnapped";
                p.AwayPlace = dungeon;
                NpcFeelings.Feel(p, 0, 10, 70, 40, 0, "I was dragged off by kidnappers");
                p.StatusUntilDay = -1;
                p.BondSinceDay = day;
                string text = p.Name + " was kidnapped and dragged off to " + dungeon + "!";
                NpcWorldStore.AddEvent(t, text);
                NpcWorldStore.AddNews(p.Region, p.Town, text);
                // Reason: a rescue is a real errand - the den is marked on the travel map and real kidnappers wait inside.
                NpcWorldPlaces.Place den = NpcWorldPlaces.ByName(dungeon);
                if (den != null)
                {
                    NpcWorldPlaces.MarkFor(p, den);
                    NpcLeads.Add(p, den, NpcLeads.Foes, DaggerfallWorkshop.MobileTypes.Rogue, 3);
                }
                // #region agent log
                NpcHandover.Dbg("H18", "kidnap den", "{\"who\":" + NpcHandover.Q(p.Name) + ",\"den\":" + NpcHandover.Q(dungeon) + ",\"marked\":" + NpcHandover.B(den != null) + "}");
                // #endregion
                NpcNotes.Add("Rescue", p.Name + ", " + p.Town, text + " Go to " + dungeon + (den != null ? " (marked on your travel map)" : " (ask around where it is)") + "; kidnappers guard it. Rescue them.");
                NpcHud.Say("Terrible news: " + text, 8f);
                return;
            }
        }
    }
}
