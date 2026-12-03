// NPC Minds - finding people. "Where is Uthistyr?", "I'm looking for Dunywyr", "mark him on my map": the person's
// real whereabouts are marked - the place a plan has them waiting, the building they live or work in, the walker
// themself when they are out on the street right now (the marker follows them), or their own house. The AI is told
// the same place before it answers, so the person who points the way and the map always agree. Away, jailed or dead
// people are named as such instead of being marked somewhere they are not.
using System.Text.RegularExpressions;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcPeopleFinder
    {
        internal static readonly Regex Looking = new Regex(
            @"\b(where\s+(is|are|can|could|do|does|would|might|i)|find|found|looking\s+for|look\s+for|seen|mark|show\s+me\s+(the\s+way|where|how\s+to\s+(get|find))|take\s+me\s+to|lead\s+me\s+to|point\s+me|house|home|live|lives)\b",
            RegexOptions.IgnoreCase);

        /// <summary>Where someone really is: a building (Building != 0), a walker on the street, or a reason they are not around.</summary>
        public class Whereabouts
        {
            public int Building;
            public string Place = "";
            public MobilePersonNPC Walker;
            public string Gone;   // "is dead", "is in jail", "is not in town"
            public bool Home;     // their own house: they are shown there when the player goes in
        }

        /// <summary>Marks the person the player is looking for. Returns a line for the talk window, or empty.</summary>
        public static string Apply(NpcProfile speaker, NpcReply r, string playerLine)
        {
            if (string.IsNullOrEmpty(playerLine) || speaker == null)
                return "";
            // Reason: "the way to Uthistyr's house" is judged ask_way; the real person named in the line still decides who is marked.
            // Reason: "where is barborya" was judged "info", so Locate never marked and already-here never ran.
            string meant = NpcMeaning.Now.Player;
            bool looking = Looking.IsMatch(playerLine) ||
                           (NpcMeaning.Judged && (meant == NpcMeaning.FindPerson || meant == NpcMeaning.AskWay));
            // #region agent log
            NpcHandover.Dbg("H49", "find person", "{\"judged\":" + NpcHandover.B(NpcMeaning.Judged) + ",\"meant\":" + NpcHandover.Q(meant) +
                ",\"looking\":" + NpcHandover.B(looking) + "}");
            // #endregion
            if (!looking)
                return "";
            // Reason: "where is Rodoryan" matched another Buckinghouse at a house, while the smith stood in this hall (user, Dec 2).
            StaticNPC here = NamedHere(playerLine, speaker);
            if (here != null)
                return HereLine(here);
            NpcProfile t = ResolveAsked(speaker, playerLine, r != null ? r.Say : null);
            return t != null ? Locate(t) : "";
        }

        /// <summary>Named person in the line, or the last sought person when the line only says he/she/her.</summary>
        static NpcProfile ResolveAsked(NpcProfile speaker, string playerLine, string replyHint)
        {
            NpcProfile t = NpcNamedPeople.Resolve(speaker, playerLine);
            if (t == null && MentionsPronoun(playerLine))
                t = LastSoughtPerson() ?? (!string.IsNullOrEmpty(replyHint) ? NpcNamedPeople.Resolve(speaker, replyHint) : null);
            return t;
        }

        /// <summary>For the prompt, before the AI answers: the one true place of the person the player asks about.</summary>
        public static string Truth(NpcProfile speaker, string playerLine)
        {
            if (string.IsNullOrEmpty(playerLine) || speaker == null)
                return "";
            // Reason: "where is she" / judged find_person must get the same already-here truth as "where is X".
            string meant = NpcMeaning.Now.Player;
            bool looking = Looking.IsMatch(playerLine) ||
                           (NpcMeaning.Judged && (meant == NpcMeaning.FindPerson || meant == NpcMeaning.AskWay));
            if (!looking)
                return "";
            StaticNPC here = NamedHere(playerLine, speaker);
            if (here != null)
                return "\n(The truth the game knows: " + HereLine(here) +
                       " Say exactly that. Do not send the stranger to a house, a House2 or any other building.)";
            NpcProfile t = ResolveAsked(speaker, playerLine, null);
            if (t == null)
                return "";
            RememberSought(t);
            Whereabouts w = Where(t);
            // Reason: any NPC inside the sought house must say so - never invent a guild or offer a map mark.
            if (AlreadyHere(w))
            {
                string room = InThisRoom(t) ? t.Name + " is right here in this room with you"
                    : "this building is " + w.Place + "; " + t.Name + " is not standing in this room right now";
                return "\n(The truth the game knows: you are ALREADY inside " + w.Place + ". " + room +
                       ". Say that plainly. Do NOT send the player elsewhere, invent that " + t.Name +
                       " is at a guild/tavern/shop, or offer to mark the map - they are standing in it now.)";
            }
            string where = w.Gone != null ? t.Name + " " + w.Gone :
                           w.Walker != null ? t.Name + " is out in the streets near here right now" :
                           w.Building != 0 ? t.Name + " is at " + w.Place :
                           t.Name + " is somewhere about town, nobody knows exactly where";
            return "\n(The truth the game knows: " + where + ". If you say where " + t.Name +
                   " is, say exactly this and name no other place, guild or tavern; it gets marked on the player's map. " +
                   "Never say you cannot mark it. Never invent that they are at some other building.)";
        }

        /// <summary>Marks where the person really is and says so.</summary>
        public static string Locate(NpcProfile t)
        {
            Whereabouts w = Where(t);
            if (w.Gone != null)
                return "(" + t.Name + " " + w.Gone + ".)";
            // Reason: a home on the record is not where they are when they are standing in this building.
            if (InThisBuilding(t))
                return "(" + t.Name + " is right here in this building with you.)";
            if (w.Walker != null)
            {
                NpcWaypoint.SetPerson(w.Walker.transform, t.Name);
                return "(" + t.Name + " is out in the streets - follow the marker.)";
            }
            if (w.Building == 0)
                return "(" + t.Name + " is somewhere about town, but not on the streets near you right now.)";
            // Reason: "where is Barbara?" asked inside her house must not pretend the map leads somewhere else.
            if (AlreadyHere(w))
            {
                RememberSought(t);
                // #region agent log
                NpcHandover.Dbg("H188", "already in sought house", "{\"who\":" + NpcHandover.Q(t.Name) + ",\"place\":" + NpcHandover.Q(w.Place) +
                                ",\"inRoom\":" + NpcHandover.B(InThisRoom(t)) + "}");
                // #endregion
                return InThisRoom(t)
                    ? "(" + t.Name + " is right here with you - you are already inside " + w.Place + ".)"
                    : "(You are already inside " + w.Place + ". " + t.Name + " is not in this room right now.)";
            }
            RememberSought(t);
            if (w.Home || NpcPlanDeeds.BuildingOf(t) == 0)
            {
                // Reason: street folk are shown inside as themselves only where they were sent to be.
                soughtBuilding = w.Building;
            }
            NpcWaypoint.Set(w.Building, t.Name + " (" + w.Place + ")");
            return "(" + t.Name + " is at " + w.Place + " - marked on your map.)";
        }

        static void RememberSought(NpcProfile t)
        {
            if (t != null && !string.IsNullOrEmpty(t.Key))
                soughtKey = t.Key;
        }

        /// <summary>Person Locate/Truth last resolved - for "where is she" and pronoun false-whereabouts cuts.</summary>
        public static NpcProfile LastSoughtPerson()
        {
            return string.IsNullOrEmpty(soughtKey) ? null : NpcProfileStore.FindByKey(soughtKey);
        }

        /// <summary>True when the player stands inside the building Where() named for this person.</summary>
        public static bool AlreadyHere(Whereabouts w)
        {
            PlayerEnterExit pee = GameManager.Instance.PlayerEnterExit;
            return w != null && w.Building != 0 && pee != null && pee.IsPlayerInsideBuilding &&
                   pee.BuildingDiscoveryData.buildingKey == w.Building;
        }

        /// <summary>Someone standing in the loaded building, named in full in the line. The speaker is not a find.</summary>
        static StaticNPC NamedHere(string playerLine, NpcProfile speaker)
        {
            if (string.IsNullOrEmpty(playerLine) || !GameManager.Instance.PlayerEnterExit.IsPlayerInsideBuilding)
                return null;
            string l = playerLine.ToLowerInvariant();
            StaticNPC best = null;
            int bestLen = 0;
            foreach (StaticNPC n in ActiveGameObjectDatabase.GetActiveStaticNPCs())
            {
                if (n == null || !n.isActiveAndEnabled || string.IsNullOrEmpty(n.DisplayName))
                    continue;
                if (speaker != null && n.DisplayName == speaker.Name)
                    continue;
                string name = n.DisplayName.ToLowerInvariant();
                int at = l.IndexOf(name);
                if (at < 0 || name.Length < 6)
                    continue;
                bool edge = (at == 0 || !char.IsLetter(l[at - 1])) &&
                            (at + name.Length >= l.Length || !char.IsLetter(l[at + name.Length]));
                if (edge && name.Length > bestLen)
                {
                    best = n;
                    bestLen = name.Length;
                }
            }
            return best;
        }

        static string HereLine(StaticNPC n)
        {
            Office o = NpcOffice.Of(n);
            string duty = o != null && o.Title.Length > 0 ? o.Title : "no service of this house";
            string place = GameManager.Instance.PlayerEnterExit.BuildingDiscoveryData.displayName;
            if (string.IsNullOrEmpty(place))
                place = "this building";
            return "(" + n.DisplayName + " is right here in " + place + " with you - " + duty + ".)";
        }

        /// <summary>True when this person's name is on a static NPC in the building the player is inside.</summary>
        public static bool InThisBuilding(NpcProfile t)
        {
            if (t == null || string.IsNullOrEmpty(t.Name))
                return false;
            PlayerEnterExit pee = GameManager.Instance.PlayerEnterExit;
            if (pee == null || !pee.IsPlayerInsideBuilding)
                return false;
            foreach (StaticNPC n in ActiveGameObjectDatabase.GetActiveStaticNPCs())
                if (n != null && n.isActiveAndEnabled && n.DisplayName == t.Name)
                    return true;
            return false;
        }

        /// <summary>True when this person is among the static NPCs or companions in the current interior.</summary>
        public static bool InThisRoom(NpcProfile t)
        {
            if (t == null || !GameManager.Instance.PlayerEnterExit.IsPlayerInsideBuilding)
                return false;
            Vector3 at = GameManager.Instance.PlayerObject.transform.position;
            foreach (StaticNPC n in ActiveGameObjectDatabase.GetActiveStaticNPCs())
                if (n != null && n.isActiveAndEnabled && NpcBody.NameOf(n) == t.Name &&
                    Vector3.Distance(at, n.transform.position) <= 25f)
                    return true;
            return false;
        }

        // Reason: inventing "out visiting the Fighters Guild" / "is at the temple" - not truthful "you are inside her house".
        static readonly Regex ClaimsElsewhere = new Regex(
            @"\b((is|are|was|were)\s+(at|in|away\s+at|out\s+at|over\s+at)|out\s+visiting|visiting|gone\s+to|headed\s+(to|for)|off\s+to|away\s+(at|in|to))\b",
            RegexOptions.IgnoreCase);
        static readonly Regex NamedPlace = new Regex(
            @"\b(fighters?\s+guild|mages?\s+guild|temple|tavern|inn|shop|guild|palace|castle|market)\b",
            RegexOptions.IgnoreCase);
        static readonly Regex SaysAway = new Regex(
            @"\b(out\s+visiting|visiting|gone\s+to|headed\s+(to|for)|off\s+to|away\s+(at|in|to)|is\s+at\s+the|are\s+at\s+the)\b",
            RegexOptions.IgnoreCase);

        /// <summary>True when the text invents a place for someone that contradicts Where() (any NPC, any town).</summary>
        public static bool FalseWhereabouts(NpcProfile speaker, string text)
        {
            if (speaker == null || string.IsNullOrEmpty(text))
                return false;
            // Reason: "She's out visiting..." has no name - fall back to the person Locate/Truth just resolved.
            NpcProfile who = NpcNamedPeople.Resolve(speaker, text) ??
                             (MentionsPronoun(text) ? LastSoughtPerson() : null);
            if (who == null)
                return false;
            Whereabouts w = Where(who);
            if (w.Gone != null || w.Walker != null)
                return false;
            if (w.Building == 0 || string.IsNullOrEmpty(w.Place))
                return false;
            string lower = text.ToLowerInvariant(), place = w.Place.ToLowerInvariant();
            string shortPlace = place.StartsWith("the ") ? place.Substring(4) : place;
            if (lower.Contains(shortPlace) || lower.Contains(who.Name.ToLowerInvariant() + "'s house") ||
                Regex.IsMatch(lower, @"\b(her|his|their)\s+(house|home|place)\b"))
                return false;
            // Reason: already in their house - cut guild/away inventions only; "you are inside" is true.
            if (AlreadyHere(w))
                return NamedPlace.IsMatch(text) || SaysAway.IsMatch(text);
            if (!ClaimsElsewhere.IsMatch(text))
                return false;
            return NamedPlace.IsMatch(text);
        }

        /// <summary>The one answer to "where is X" that every plan, marker and reply uses.</summary>
        public static Whereabouts Where(NpcProfile t)
        {
            var w = new Whereabouts();
            switch (t.Status)
            {
                case "dead": w.Gone = "is dead"; return w;
                case "jailed": w.Gone = "is in jail"; return w;
                case "away":
                case "exiled": w.Gone = "is not in town" + (string.IsNullOrEmpty(t.AwayPlace) ? "" : " - " + t.AwayPlace); return w;
            }
            if (InThisBuilding(t))
            {
                PlayerEnterExit pee = GameManager.Instance.PlayerEnterExit;
                w.Building = pee.BuildingDiscoveryData.buildingKey;
                w.Place = pee.BuildingDiscoveryData.displayName;
                if (string.IsNullOrEmpty(w.Place))
                    w.Place = "this building";
                return w;
            }
            w.Building = WaitingBuilding(t);
            if (w.Building == 0)
                w.Building = NpcPlanDeeds.BuildingOf(t);
            if (w.Building == 0 && t.Key == soughtKey)
                w.Building = soughtBuilding;
            if (w.Building != 0)
            {
                w.Place = BuildingName(w.Building, t);
                return w;
            }
            w.Walker = OnStreet(t);
            if (w.Walker != null)
                return w;
            // Reason: street folk off the streets are re-rolled by the game and could never be found; they are at
            // their own house (the same one for good), shown there as themselves.
            if (NpcRomance.EnsureHome(t) && t.HomeKey != 0)
            {
                // Reason: somebody living in a house the town built carries the key of the plan it borrowed; by
                // that key the mark stood on the house the plan came from and they were to be shown inside it.
                w.Building = NpcSiteDoors.HomeDoor(t);
                w.Place = t.HomeName;
                w.Home = true;
                return w;
            }
            string tavern;
            w.Building = NpcRomance.FindTavern(null, out tavern);
            w.Place = tavern;
            return w;
        }

        public static string BuildingName(int building, NpcProfile t)
        {
            if (building == NpcSiteDoors.HomeDoor(t) && !string.IsNullOrEmpty(t.HomeName))
                return t.HomeName;
            // Reason: a built house is not in the game's list of buildings - it goes by its own name.
            Project site = NpcSiteDoors.IsSiteKey(building) ? NpcSiteDoors.SiteOf(building) : null;
            if (site != null && !string.IsNullOrEmpty(site.Name))
                return site.Name;
            try
            {
                string name = GameManager.Instance.TalkManager.GetBuildingNameForBuildingKey(building);
                return string.IsNullOrEmpty(name) ? "their place" : name;
            }
            catch (System.Exception) { return "their place"; }
        }

        static string soughtKey;
        static int soughtBuilding;

        /// <summary>Last building Locate marked for a found person (0 if none). Used by test warp F8.</summary>
        public static int LastSoughtBuilding { get { return soughtBuilding; } }

        /// <summary>The street person the player was sent to find in this building, to be shown there.</summary>
        public static NpcProfile SoughtAt(int building)
        {
            if (soughtKey == null || building == 0 || building != soughtBuilding)
                return NpcJobs.GiverAt(building);
            NpcProfile p = NpcProfileStore.FindByKey(soughtKey);
            return p != null && p.Status != "dead" && p.Status != "away" && p.Status != "jailed" && p.Status != "exiled" ? p : null;
        }

        /// <summary>The building this street person was already marked at by the finder, or 0.</summary>
        public static int SoughtBuildingOf(string key)
        {
            return soughtKey != null && soughtKey == key ? soughtBuilding : 0;
        }

        public static void Reset()
        {
            soughtKey = null;
            soughtBuilding = 0;
        }

        /// <summary>A plan has them waiting at a building (a "talk to" step).</summary>
        static int WaitingBuilding(NpcProfile t)
        {
            foreach (ActivePlan plan in NpcPlan.All)
                foreach (PlanStep s in plan.Steps)
                    if (!s.Done && s.Do == "talk" && s.Building != 0 && s.Name == t.Name)
                        return s.Building;
            return 0;
        }

        /// <summary>The walker who is this person, out on the street right now.</summary>
        static MobilePersonNPC OnStreet(NpcProfile t)
        {
            GameManager gm = GameManager.Instance;
            if (gm.PlayerEnterExit.IsPlayerInside)
                return null;
            foreach (GameObject go in ActiveGameObjectDatabase.GetActiveCivilianMobileObjects())
            {
                if (go == null || !go.activeInHierarchy)
                    continue;
                MobilePersonNPC m = go.GetComponent<MobilePersonNPC>();
                if (m != null && !m.IsGuard && m.NameNPC == t.Name && !NpcPartnerBody.IsBody(m))
                    return m;
            }
            return null;
        }

        static bool MentionsPronoun(string text)
        {
            return Regex.IsMatch(text, @"\b(him|her|them|he|she)\b", RegexOptions.IgnoreCase);
        }
    }
}
