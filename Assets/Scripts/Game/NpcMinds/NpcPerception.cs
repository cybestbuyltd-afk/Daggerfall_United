// NPC Minds - what a person can perceive where they stand, and how they know the rest (fixes.md item 3).
// Reason: asked to "describe the area" a person had only the name of the building and could invent the room;
// asked for the way out they had no door to point at; the weather was told to everyone, also indoors; and nothing
// told seen-now apart from remembered, heard and not known. Everything here is read from the game: the layout's
// own furniture and things (named by NpcRoomThings), the interior's real exit door, the sky as seen or heard.
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Utility;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using FullSerializer;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace NpcMinds
{
    public static class NpcPerception
    {
        const float SightRange = 14f, PeopleRange = 25f, DoorSight = 30f, StreetRange = 32f;
        const float FloorGap = 1.8f;
        const int MaxNear = 12, MaxRest = 10, MaxBuildings = 5;

        class Thing
        {
            public string One, Many;
            public int Near, Rest;
        }

        /// <summary>Test help: the lists of the last scan, as they were written into the prompt.</summary>
        public static string LastNear = "", LastRest = "", LastExit = "", LastPlace = "";

        static List<Thing> lastThings = new List<Thing>();
        static bool lastBelongs;

        /// <summary>Test help: the names (singular) the last prompt allowed this person to speak of - in sight, or anywhere in a building they belong to.</summary>
        public static List<string> LastAllowed(bool inSightOnly)
        {
            var names = new List<string>();
            foreach (Thing t in lastThings)
                if (t.Near > 0 || (!inSightOnly && lastBelongs && t.Rest > 0))
                    names.Add(t.One);
            return names;
        }

        /// <summary>Prompt lines after the place line: the building, the things in sight, the way out.</summary>
        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            LastNear = LastRest = LastExit = LastPlace = "";
            lastThings = new List<Thing>();
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.PlayerObject == null || gm.PlayerEnterExit == null || p == null)
                return;
            PlayerEnterExit pee = gm.PlayerEnterExit;
            try
            {
                if (pee.IsPlayerInsideBuilding)
                    Indoors(sb, p, gm, pee);
                else if (!pee.IsPlayerInsideDungeon)
                    Street(sb, gm);
            }
            catch (System.Exception ex)
            {
                // Reason: a prompt must never fail over a room list; without it the person simply knows less.
                Debug.LogWarning("NPC Minds perception: " + ex.Message);
            }
        }

        /// <summary>True when this person lives or works in the building the player stands in.</summary>
        public static bool Belongs(NpcProfile p, int building, out bool lives)
        {
            lives = NpcSiteDoors.LivesHere(p, building);
            if (lives || NpcSiteDoors.WorksHere(p, building))
                return true;
            // Reason: a person the game itself placed in this building (their key names it) is of the house too.
            int placed;
            string place;
            if (!NpcLookLayout.OfLayout(p, out placed, out place) || placed != building)
                return false;
            PlayerEnterExit pee = GameManager.Instance.PlayerEnterExit;
            lives = pee != null && pee.IsPlayerInsideBuilding && pee.BuildingDiscoveryData.buildingKey == building
                ? KindWord(pee.BuildingType) == "a house" : NpcSiteDoors.IsResidence(building);
            return true;
        }

        static void Indoors(StringBuilder sb, NpcProfile p, GameManager gm, PlayerEnterExit pee)
        {
            int building = pee.BuildingDiscoveryData.buildingKey;
            bool lives;
            bool belongs = Belongs(p, building, out lives);
            // Reason: the kind of building is read from the interior that is really loaded (pee.BuildingType); the
            // map's note for this door can be older or renamed and called a tavern "a house".
            LastPlace = KindWord(pee.BuildingType) + (belongs ? (lives ? ", your own home" : ", where you work") : ", not your own");
            sb.Append("- This building is ").Append(KindWord(pee.BuildingType)).Append(". ")
              .Append(belongs ? (lives ? "It is your own home: you know every room of it." : "You work here: you know the place well.")
                              : "It is not your home and not your workplace: you are here as a guest or visitor and know only what you can see.")
              .Append('\n');

            var things = new List<Thing>();
            bool known = Scan(gm, pee, building, things);
            lastThings = things;
            lastBelongs = belongs;
            if (known)
            {
                LastNear = Join(things, true, MaxNear);
                LastRest = belongs ? Join(things, false, MaxRest) : "";
                if (LastNear.Length > 0)
                    sb.Append("- In plain sight from where you both stand: ").Append(LastNear).Append(".\n");
                else
                    sb.Append("- Nothing worth naming stands in plain sight right here - bare floor and walls.\n");
                if (LastRest.Length > 0)
                    sb.Append("- Elsewhere in this building, out of sight from here (you know it because you belong here): ").Append(LastRest).Append(".\n");
                else if (!belongs)
                    sb.Append("- What is in the other rooms you have not seen.\n");
            }
            else
                sb.Append("- You have no clear list of what stands in this room: speak of the room only in general words and name no furniture.\n");

            LastExit = WayOut(gm, pee.Interior);
            if (LastExit.Length > 0)
                sb.Append("- The way out: ").Append(LastExit).Append(" If the player asks for the way out or seems lost, tell them exactly this.\n");
        }

        /// <summary>The named things the layout puts in this building, split into in sight and out of sight. False when unknown.</summary>
        static bool Scan(GameManager gm, PlayerEnterExit pee, int building, List<Thing> things)
        {
            DaggerfallInterior interior = pee.Interior;
            if (interior == null)
                return false;
            Vector3 eye = gm.MainCamera != null ? gm.MainCamera.transform.position : gm.PlayerObject.transform.position + Vector3.up * 0.8f;
            // Reason: a house the town built is furnished by NpcSiteInterior, not by the plan it borrowed.
            Transform ours = interior.transform.Find(NpcSiteInterior.RootName);
            if (ours != null)
            {
                foreach (Transform t in ours.GetComponentsInChildren<Transform>(false))
                {
                    string n = t != null ? t.name ?? "" : "";
                    int dash = n.LastIndexOf('-');
                    uint model;
                    if (!n.StartsWith("furn-") || dash < 0 || !uint.TryParse(n.Substring(dash + 1), out model))
                        continue;
                    Add(things, NpcRoomThings.OfModel(model), Seen(eye, t.position, SightRange));
                }
                return true;
            }
            PlayerGPS gps = gm.PlayerGPS;
            DFBlock.RmbBlockData inside;
            DFLocation where;
            if (gps == null || !gps.CurrentLocation.Loaded ||
                !NpcLookLayout.InteriorOf(gps.CurrentRegionName, gps.CurrentLocation.Name, building, out inside, out where))
                return false;
            Transform root = interior.transform;
            if (inside.Block3dObjectRecords != null)
                foreach (DFBlock.RmbBlock3dObjectRecord o in inside.Block3dObjectRecords)
                {
                    string[] name = NpcRoomThings.OfModel(o.ModelIdNum);
                    if (name == null)
                        continue;
                    // Reason: the same two placements DaggerfallInterior.AddModels uses (props keep their Y, the rest flip it).
                    Vector3 local = (o.ObjectType == 3 ? new Vector3(o.XPos, o.YPos, o.ZPos) : new Vector3(o.XPos, -o.YPos, o.ZPos)) * MeshReader.GlobalScale;
                    Add(things, name, Seen(eye, root.TransformPoint(local), SightRange));
                }
            if (inside.BlockFlatObjectRecords != null)
                foreach (DFBlock.RmbBlockFlatObjectRecord o in inside.BlockFlatObjectRecords)
                {
                    string[] name = NpcRoomThings.OfFlat(o.TextureArchive, o.TextureRecord);
                    if (name == null)
                        continue;
                    Vector3 local = new Vector3(o.XPos, -o.YPos, o.ZPos) * MeshReader.GlobalScale;
                    Add(things, name, Seen(eye, root.TransformPoint(local), SightRange));
                }
            return true;
        }

        static void Add(List<Thing> things, string[] name, bool near)
        {
            if (name == null)
                return;
            Thing t = things.Find(x => x.One == name[0]);
            if (t == null)
            {
                t = new Thing { One = name[0], Many = name[1] };
                things.Add(t);
            }
            if (near) t.Near++; else t.Rest++;
        }

        /// <summary>True when a person standing there is in sight of the two who talk (same floor, no wall between).</summary>
        public static bool InSight(Vector3 where)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.PlayerObject == null)
                return true;
            Vector3 eye = gm.MainCamera != null ? gm.MainCamera.transform.position : gm.PlayerObject.transform.position + Vector3.up * 0.8f;
            // Reason: a person's position is their middle, about a metre above the floor a thing stands on.
            return Seen(eye, where - Vector3.up * 0.9f, PeopleRange);
        }

        /// <summary>In sight: on this floor, within reach, and no wall between the eye and the thing.</summary>
        static bool Seen(Vector3 eye, Vector3 thing, float range)
        {
            Vector3 flat = thing - eye;
            float dy = flat.y;
            flat.y = 0f;
            // Reason: the eye is about 1.7 m above the floor a thing stands on.
            if (flat.magnitude > range || dy > FloorGap || dy < -FloorGap - 1.7f)
                return false;
            // Reason: a table in the way hides the foot of a chair, not the chair - a wall stops the high line too.
            return Clear(eye, thing + Vector3.up * 0.5f, 1.0f) || Clear(eye, thing + Vector3.up * 1.5f, 0.6f);
        }

        static bool Clear(Vector3 eye, Vector3 target, float own)
        {
            RaycastHit hit;
            if (!Physics.Linecast(eye, target, out hit))
                return true;
            // Reason: the thing's own shape stops the line just before its middle; a person in the way is not a wall.
            if (Vector3.Distance(hit.point, target) < own)
                return true;
            Transform t = hit.collider != null ? hit.collider.transform : null;
            return t != null && (t.GetComponentInParent<StaticNPC>() != null || t.GetComponentInParent<MobilePersonNPC>() != null ||
                                 t.GetComponentInParent<DaggerfallEntityBehaviour>() != null);
        }

        static string Join(List<Thing> things, bool near, int max)
        {
            var parts = new List<string>();
            foreach (Thing t in things)
            {
                int n = near ? t.Near : t.Rest;
                if (n <= 0 || parts.Count >= max)
                    continue;
                parts.Add(n == 1 ? NpcWords.A(t.One) : Count(n) + " " + t.Many);
            }
            return string.Join(", ", parts.ToArray());
        }

        static string Count(int n)
        {
            switch (n)
            {
                case 2: return "two";
                case 3: return "three";
                case 4: return "four";
                case 5: return "five";
                case 6: return "six";
                default: return "several";
            }
        }

        /// <summary>Where the door out of this building really is, as seen from the player; "" when the interior has none.</summary>
        public static string WayOut(GameManager gm, DaggerfallInterior interior)
        {
            if (interior == null)
                return "";
            Transform pl = gm.PlayerObject.transform;
            Vector3 door, normal;
            if (!interior.FindClosestInteriorDoor(pl.position, out door, out normal))
                return "";
            Vector3 to = door - pl.position;
            float dy = to.y;
            to.y = 0f;
            int steps = Mathf.Max(1, Mathf.RoundToInt(to.magnitude / 0.75f));
            string floor = dy > FloorGap ? ", up the stairs on the floor above" : dy < -FloorGap ? ", down the stairs on the floor below" : ", on this same floor";
            Vector3 eye = gm.MainCamera != null ? gm.MainCamera.transform.position : pl.position + Vector3.up * 0.8f;
            bool seen = to.magnitude <= DoorSight && Mathf.Abs(dy) <= FloorGap && Clear(eye, door, 1.2f);
            return "the door to the street is about " + steps + " steps away, " + NpcSurroundings.Side(pl, door) + floor +
                   (seen ? " - you can both see it from here." : " - it is not in sight from this spot, but that is where it is.");
        }

        /// <summary>Outdoors: the nearest buildings with a door in reach, by their real names, as seen from the player.</summary>
        static void Street(StringBuilder sb, GameManager gm)
        {
            DaggerfallLocation loc = gm.StreamingWorld != null ? gm.StreamingWorld.CurrentPlayerLocationObject : null;
            BuildingDirectory dir = gm.StreamingWorld != null ? gm.StreamingWorld.GetCurrentBuildingDirectory() : null;
            if (loc == null || dir == null || loc.StaticDoorCollections == null)
                return;
            Transform pl = gm.PlayerObject.transform;
            var near = new List<KeyValuePair<float, string>>();
            var seen = new HashSet<int>();
            foreach (DaggerfallStaticDoors collection in loc.StaticDoorCollections)
            {
                if (collection == null || collection.Doors == null)
                    continue;
                foreach (StaticDoor d in collection.Doors)
                {
                    if (d.doorType != DoorTypes.Building || seen.Contains(d.buildingKey))
                        continue;
                    Vector3 pos = collection.transform.rotation * d.buildingMatrix.MultiplyPoint3x4(d.centre) + collection.transform.position;
                    float far = Vector3.Distance(pos, pl.position);
                    if (far > StreetRange)
                        continue;
                    seen.Add(d.buildingKey);
                    near.Add(new KeyValuePair<float, string>(far, Building(dir, d.buildingKey) + ", its door " + Mathf.RoundToInt(far) + " m away " +
                                                                  NpcSurroundings.Side(pl, pos)));
                }
            }
            near.Sort((a, b) => a.Key.CompareTo(b.Key));
            if (near.Count == 0)
            {
                sb.Append("- No door of any building is close by.\n");
                return;
            }
            var parts = new List<string>();
            for (int i = 0; i < near.Count && i < MaxBuildings; i++)
                parts.Add(near[i].Value);
            LastNear = string.Join("; ", parts.ToArray());
            sb.Append("- Buildings whose doors you can see from here: ").Append(LastNear).Append(".\n");
        }

        static string Building(BuildingDirectory dir, int key)
        {
            BuildingSummary b;
            string kind = dir.GetBuildingSummary(key, out b) ? KindWord(b.BuildingType) : "a building";
            string name = "";
            if (NpcSiteDoors.IsResidence(key))
            {
                // Reason: a house is only called somebody's when a household of the town is recorded there.
                name = NpcHouseName.Of(key, NpcProfileStore.AllInTown(GameManager.Instance.PlayerGPS.CurrentRegionName,
                                                                        GameManager.Instance.PlayerGPS.CurrentLocation.Name),
                                       NpcSimStore.Town(GameManager.Instance.PlayerGPS.CurrentRegionName, GameManager.Instance.PlayerGPS.CurrentLocation.Name));
                return name != "" ? name : kind;
            }
            try
            {
                name = GameManager.Instance.TalkManager.GetBuildingNameForBuildingKey(key);
            }
            catch (System.Exception)
            {
                name = "";
            }
            return string.IsNullOrEmpty(name) ? kind : name + " (" + kind.Replace("a ", "").Replace("an ", "") + ")";
        }

        public static string KindWord(DFLocation.BuildingTypes t)
        {
            switch (t)
            {
                case DFLocation.BuildingTypes.House1:
                case DFLocation.BuildingTypes.House2:
                case DFLocation.BuildingTypes.House3:
                case DFLocation.BuildingTypes.House4:
                case DFLocation.BuildingTypes.House5:
                case DFLocation.BuildingTypes.House6:
                case DFLocation.BuildingTypes.HouseForSale:
                    return "a house";
                case DFLocation.BuildingTypes.Tavern: return "a tavern";
                case DFLocation.BuildingTypes.Temple: return "a temple";
                case DFLocation.BuildingTypes.GuildHall: return "a guild hall";
                case DFLocation.BuildingTypes.Bank: return "a bank";
                case DFLocation.BuildingTypes.Alchemist: return "an alchemist's shop";
                case DFLocation.BuildingTypes.Armorer: return "an armourer's shop";
                case DFLocation.BuildingTypes.WeaponSmith: return "a weaponsmith's shop";
                case DFLocation.BuildingTypes.GeneralStore: return "a general store";
                case DFLocation.BuildingTypes.ClothingStore: return "a clothier's shop";
                case DFLocation.BuildingTypes.Bookseller: return "a bookseller's shop";
                case DFLocation.BuildingTypes.GemStore: return "a jeweller's shop";
                case DFLocation.BuildingTypes.FurnitureStore: return "a furniture shop";
                case DFLocation.BuildingTypes.PawnShop: return "a pawnshop";
                case DFLocation.BuildingTypes.Library: return "a library";
                case DFLocation.BuildingTypes.Palace: return "a palace";
                default: return "a building";
            }
        }

        /// <summary>The sky as this person can know it: seen in the street, heard or not known indoors.</summary>
        public static string Sky()
        {
            GameManager gm = GameManager.Instance;
            WeatherManager w = gm != null ? gm.WeatherManager : null;
            if (w == null || gm.PlayerEnterExit == null)
                return "";
            if (!gm.PlayerEnterExit.IsPlayerInside)
            {
                if (w.IsStorming) return " A storm rages over you.";
                if (w.IsSnowing) return " It is snowing on you both.";
                if (w.IsRaining) return " It is raining on you both.";
                return w.IsOvercast ? " The sky above is grey." : " The sky above is clear.";
            }
            if (gm.PlayerEnterExit.IsPlayerInsideDungeon)
                return " Down here you cannot know what the weather is.";
            if (w.IsStorming) return " You are indoors and can hear a storm outside.";
            if (w.IsRaining) return " You are indoors and can hear rain on the roof.";
            return " You are indoors and have not looked at the sky lately: asked about the weather, say you would have to look outside.";
        }

        /// <summary>How to keep seen, remembered, heard and unknown apart, and how this person takes questions about the place.</summary>
        public static void Rules(StringBuilder sb, NpcProfile p)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.PlayerEnterExit == null || p == null)
                return;
            PlayerEnterExit pee = gm.PlayerEnterExit;
            sb.Append("HOW YOU KNOW WHAT YOU KNOW - keep these apart whenever you speak:\n")
              .Append("- SEEN NOW: only what stands under WHAT YOU SEE AROUND YOU. Speak of it as what is in front of you.\n")
              .Append("- REMEMBERED: your memories, your own life, and your town as you know it (its buildings stand where they stand).\n")
              .Append("- HEARD: town talk, news and gossip. Say it as something you heard, and from whom when you know.\n")
              .Append("- NOT KNOWN: everything else. Say plainly that you do not know or have not seen it; never fill the gap with a guess.\n");
            if (pee.IsPlayerInsideBuilding)
                sb.Append("You are indoors: you cannot see the street, the market or anybody outside from here. What is going on out there right now ")
                  .Append("you do not know - you may say what you remember or were told, as that, never as something you are watching.\n");
            else if (!pee.IsPlayerInsideDungeon)
                sb.Append("You are in the street: you cannot see into the houses and shops around you. Who is inside them right now you only know ")
                  .Append("from your lists, as something you know of their day - not as something you see.\n");
            Manner(sb, p, pee);
        }

        static readonly System.Text.RegularExpressions.Regex AsksPlace = new System.Text.RegularExpressions.Regex(
            @"\bdescribe\b.{0,30}\b(area|room|place|house|home|surroundings|here|shop|building|hall|this)\b|\blook\s+around\b|\bwhere\s+am\s+i\b|" +
            @"\bwhat('s|\s+is|\s+do\s+you\s+(have|keep|see))?\s+(in|around)\s+(here|this|the\s+(room|house|place))\b|\bwhat\s+(is|kind\s+of\s+place\s+is)\s+this(\s+place)?\s*[?.!]*\s*$|" +
            @"\b(tell|talk)\s+me\s+about\s+(this|the|your)\s+(room|house|home|place|area|shop|building|hall)\b|\bwhat\s+do\s+you\s+see\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        static readonly System.Text.RegularExpressions.Regex AsksExit = new System.Text.RegularExpressions.Regex(
            @"\bway\s+out\b|\bexit\b|\bhow\s+do\s+i\s+(get\s+out|leave)\b|\bget\s+out\s+of\s+here\b|\bwhere('s|\s+is)\s+the\s+door\b|\bwhich\s+way\s+(is\s+)?out\b|" +
            @"\bleave\s+(this|the|your)\s+(house|place|building|shop|room|hall)\b|\bi('m|\s+am)\s+lost\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        /// <summary>
        /// Beside the player's own words: asked about the place, how this person takes that; asked for the way out,
        /// where the real door is. Reason: a rule in the middle of a long prompt lost against "answer what they
        /// asked" - a thief on his guard still listed every thing in his house to a stranger.
        /// </summary>
        public static string Truth(NpcProfile p, string playerLine)
        {
            GameManager gm = GameManager.Instance;
            if (p == null || string.IsNullOrEmpty(playerLine) || gm == null || gm.PlayerEnterExit == null || gm.PlayerObject == null)
                return "";
            PlayerEnterExit pee = gm.PlayerEnterExit;
            try
            {
                if (pee.IsPlayerInsideBuilding && AsksExit.IsMatch(playerLine))
                {
                    string exit = WayOut(gm, pee.Interior);
                    return exit.Length == 0 ? "" : "\n(The truth the game knows: " + exit + " Tell them that in your own words; point to no other door. " + NpcBrain.GameTag + ")";
                }
                // Reason: how they take a question about the place is one of the choices NpcStance makes (item 4).
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("NPC Minds perception truth: " + ex.Message);
            }
            return "";
        }

        /// <summary>The way this one person takes a question about the place: open, on their guard, or busy.</summary>
        static void Manner(StringBuilder sb, NpcProfile p, PlayerEnterExit pee)
        {
            sb.Append("When the player asks about this place (\"describe the area\", \"what is in here\", \"where am I\"): ").Append(MannerOf(p, pee))
              .Append(" Whatever your manner, every thing, room, person and door you name must be in the lists above - never invent one.\n");
        }

        /// <summary>The words of the rule for this person (also read by the talk check): the choice NpcStance makes.</summary>
        public static string MannerOf(NpcProfile p, PlayerEnterExit pee)
        {
            return NpcStance.Rule(NpcStance.Decide(p, "Describe the area."), true);
        }

        /// <summary>The player asks what this place is or what is in it.</summary>
        public static bool AsksAboutPlace(string playerLine)
        {
            GameManager gm = GameManager.Instance;
            return !string.IsNullOrEmpty(playerLine) && gm != null && gm.PlayerEnterExit != null && !gm.PlayerEnterExit.IsPlayerInsideDungeon &&
                   AsksPlace.IsMatch(playerLine);
        }

        /// <summary>The two of them stand in the house this person lives in.</summary>
        public static bool AtHome(NpcProfile p)
        {
            GameManager gm = GameManager.Instance;
            PlayerEnterExit pee = gm != null ? gm.PlayerEnterExit : null;
            bool lives = false;
            return p != null && pee != null && pee.IsPlayerInsideBuilding && Belongs(p, pee.BuildingDiscoveryData.buildingKey, out lives) && lives;
        }
    }
}