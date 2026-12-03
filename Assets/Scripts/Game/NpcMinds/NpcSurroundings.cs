// NPC Minds - what is happening around the NPC right now: who is fighting the player and where, how badly the player
// is hurt, a fresh kill, allies, the crowd, light and place. Reason: the talk AI only knew the town and the player's
// clothes, so a passer-by asked "Who? What are you talking about?" while someone was attacking the player beside them.
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;

namespace NpcMinds
{
    public static class NpcSurroundings
    {
        const float SeeRange = 30f, CrowdRange = 20f, HurtMemory = 20f, KillMemory = 60f, RoomRange = 25f;
        const int MaxFoesShown = 4;

        public class Foe
        {
            public DaggerfallEntityBehaviour Body;
            public string Name = "";
            public string Kind = "";
            public string Gender = "";
            public float Distance;
            public bool OnPlayer;
            public bool Watch;
            public string Where = "";
            public int HealthPct = 100;
        }

        static int lastHealth = -1, hurtBy;
        static float hurtAt = -100f, killAt = -100f;
        static string lastKill = "";

        /// <summary>Every frame: notices the player being struck (game time, so a paused talk does not age it).</summary>
        public static void Tick()
        {
            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            int hp = pe.CurrentHealth;
            if (lastHealth >= 0 && hp < lastHealth)
            {
                hurtAt = Time.time;
                hurtBy = lastHealth - hp;
            }
            lastHealth = hp;
        }

        public static void OnKill(string foe)
        {
            lastKill = foe ?? "";
            killAt = Time.time;
        }

        public static void Reset()
        {
            lastHealth = -1;
            hurtAt = killAt = -100f;
            lastKill = "";
        }

        /// <summary>Hostile creatures and people near the player, nearest first; allies counts those fighting for the player.</summary>
        public static List<Foe> Scan(out int allies)
        {
            var foes = new List<Foe>();
            allies = 0;
            GameManager gm = GameManager.Instance;
            if (gm.PlayerObject == null)
                return foes;
            Transform pl = gm.PlayerObject.transform;
            foreach (DaggerfallEntityBehaviour b in ActiveGameObjectDatabase.GetActiveEnemyBehaviours())
            {
                if (b == null || !b.isActiveAndEnabled)
                    continue;
                EnemyEntity e = b.Entity as EnemyEntity;
                if (e == null || e.CurrentHealth <= 0)
                    continue;
                float d = Vector3.Distance(pl.position, b.transform.position);
                if (d > SeeRange)
                    continue;
                if (e.Team == MobileTeams.PlayerAlly)
                {
                    allies++;
                    continue;
                }
                EnemyMotor motor = b.GetComponent<EnemyMotor>();
                if (motor == null || !motor.IsHostile)
                    continue;
                EnemySenses senses = b.GetComponent<EnemySenses>();
                string kind = TextManager.Instance.GetLocalizedEnemyName(e.MobileEnemy.ID);
                var f = new Foe
                {
                    Body = b,
                    Kind = kind,
                    Name = string.IsNullOrEmpty(e.Name) ? kind : e.Name,
                    Distance = d,
                    OnPlayer = senses != null && senses.Target == gm.PlayerEntityBehaviour,
                    Watch = e.MobileEnemy.ID == (int)MobileTypes.Knight_CityWatch,
                    Where = Side(pl, b.transform.position),
                    HealthPct = e.MaxHealth > 0 ? e.CurrentHealth * 100 / e.MaxHealth : 100,
                };
                NpcProfile known = NpcProfileStore.FindByName(gm.PlayerGPS.CurrentRegionName, CurrentTown(), f.Name);
                if (known != null)
                {
                    f.Kind = "townsperson, " + known.Occupation;
                    f.Gender = known.Gender;
                }
                foes.Add(f);
            }
            foes.Sort((a, b) => a.Distance.CompareTo(b.Distance));
            return foes;
        }

        /// <summary>Someone is fighting the player right now (not the city watch making an arrest).</summary>
        public static Foe Attacker()
        {
            int allies;
            foreach (Foe f in Scan(out allies))
                if (f.OnPlayer && !f.Watch)
                    return f;
            return null;
        }

        /// <summary>Prompt lines: the scene the NPC stands in, which they see as plainly as the player does.</summary>
        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            GameManager gm = GameManager.Instance;
            if (gm.PlayerEntity == null || gm.PlayerObject == null)
                return;
            int allies;
            List<Foe> foes = Scan(out allies);
            sb.Append("WHAT YOU SEE AROUND YOU RIGHT NOW (real - you stand next to the player and see it too):\n");
            sb.Append("- ").Append(Place(gm)).Append('\n');
            // Reason: the room's real things and the real way out, so a description of the place is never made up.
            NpcPerception.Describe(sb, p);

            bool attacked = false;
            for (int i = 0; i < foes.Count && i < MaxFoesShown; i++)
            {
                Foe f = foes[i];
                attacked |= f.OnPlayer;
                sb.Append("- ").Append(f.OnPlayer ? "DANGER: " : "").Append(f.Name);
                if (f.Kind.Length > 0 && f.Kind != f.Name)
                    sb.Append(" (").Append(f.Kind).Append(')');
                sb.Append(f.OnPlayer ? (f.Watch ? " - the city watch - is arresting or fighting the player" : " is ATTACKING THE PLAYER right now")
                                     : " is hostile and close by")
                  .Append(", ").Append(Mathf.RoundToInt(f.Distance)).Append(" m away, ").Append(f.Where)
                  .Append(f.HealthPct < 35 ? " (badly hurt)" : f.HealthPct < 70 ? " (wounded)" : "").Append(".\n");
            }
            // Reason: "nobody is fighting here" right after a killing in the street made the NPC deny it ever happened.
            if (foes.Count == 0 && NpcStreetViolence.Recent(p.Town))
                sb.Append("- The fighting has stopped for now, but there was violence in these streets a short while ago (see below).\n");
            else if (foes.Count == 0)
                sb.Append("- Nobody is fighting or threatening anyone here. If the player claims someone is attacking them, you see no one - say so.\n");

            PlayerEntity pe = gm.PlayerEntity;
            int pct = pe.MaxHealth > 0 ? pe.CurrentHealth * 100 / pe.MaxHealth : 100;
            if (pct < 30)
                sb.Append("- The player is badly wounded and bleeding (").Append(pct).Append("% health).\n");
            else if (pct < 70)
                sb.Append("- The player is hurt (").Append(pct).Append("% health).\n");
            if (Time.time - hurtAt < HurtMemory)
                sb.Append("- You just saw the player struck (").Append(hurtBy).Append(" damage) a few seconds ago.\n");
            if (lastKill.Length > 0 && Time.time - killAt < KillMemory)
                sb.Append("- Moments ago the player killed ").Append(lastKill).Append(" here - you saw it.\n");
            if (gm.WeaponManager != null && !gm.WeaponManager.Sheathed)
                sb.Append("- The player has a weapon drawn.\n");
            Company(sb, p, gm);
            int crowd = Crowd(gm.PlayerObject.transform.position);
            if (!gm.PlayerEnterExit.IsPlayerInside)
                sb.Append(crowd == 0 ? "- The street around you is empty.\n" : "- " + crowd + " other people are in the street nearby.\n");

            if (attacked)
                sb.Append("This is happening in front of you: never say you see nothing or ask who. React at once and briefly, as fits who you are. ")
                  .Append("See the action options for helping.\n");
            // Reason: what is seen now is kept apart from what is remembered, heard, or not known at all.
            NpcPerception.Rules(sb, p);
        }

        /// <summary>
        /// Who came with the player (named, with who they are), the city watch standing near, and the others in the room.
        /// Reason: "we are here with the guards" was met with blank looks - the NPC only knew a count of allies.
        /// </summary>
        static void Company(StringBuilder sb, NpcProfile p, GameManager gm)
        {
            Vector3 at = gm.PlayerObject.transform.position;
            string region = gm.PlayerGPS.CurrentRegionName, town = CurrentTown();
            var with = new List<string>();
            int watchNear = 0;
            bool watchWith = false;
            foreach (DaggerfallEntityBehaviour b in ActiveGameObjectDatabase.GetActiveEnemyBehaviours())
            {
                EnemyEntity e = b != null && b.isActiveAndEnabled ? b.Entity as EnemyEntity : null;
                if (e == null || e.CurrentHealth <= 0 || Vector3.Distance(at, b.transform.position) > SeeRange)
                    continue;
                bool watch = e.MobileEnemy.ID == (int)MobileTypes.Knight_CityWatch;
                if (e.Team != MobileTeams.PlayerAlly)
                {
                    EnemyMotor motor = b.GetComponent<EnemyMotor>();
                    if (watch && (motor == null || !motor.IsHostile))
                        watchNear++;
                    continue;
                }
                string kind = TextManager.Instance.GetLocalizedEnemyName(e.MobileEnemy.ID).ToLowerInvariant();
                string name = string.IsNullOrEmpty(e.Name) ? "a " + kind : e.Name;
                NpcProfile known = string.IsNullOrEmpty(e.Name) ? null : NpcProfileStore.FindByName(region, town, e.Name);
                if (known != null && known.Occupation == "guard")
                    watch = true;
                watchWith |= watch;
                with.Add(name + " (" + (watch ? "city guard" : known != null ? known.Occupation : kind) + ")");
            }
            foreach (GameObject go in ActiveGameObjectDatabase.GetActiveCivilianMobileObjects())
            {
                if (go == null || !go.activeInHierarchy || Vector3.Distance(at, go.transform.position) > SeeRange)
                    continue;
                MobilePersonNPC m = go.GetComponent<MobilePersonNPC>();
                if (m == null)
                    continue;
                if (m.IsGuard)
                    watchNear++;
                else if (NpcPartnerBody.IsBody(m) && !string.IsNullOrEmpty(m.NameNPC) && m.NameNPC != p.Name && Vector3.Distance(at, go.transform.position) <= 8f)
                    with.Add(m.NameNPC);
            }
            // Reason: the plan knows who walks with the player even when a body was lost in a scene change.
            foreach (ActivePlan plan in NpcPlan.All)
            {
                if (plan.Waiting || plan.PartyAway)
                    continue;
                NpcProfile owner = plan.OwnerComes ? NpcProfileStore.FindByKey(plan.OwnerKey) : null;
                if (owner != null && owner.Key != p.Key && !with.Exists(x => x.StartsWith(owner.Name)))
                {
                    with.Add(owner.Name + " (" + (owner.Occupation == "guard" ? "city guard" : owner.Occupation) + ")");
                    watchWith |= owner.Occupation == "guard";
                }
                foreach (string a in plan.Allies)
                {
                    string[] parts = a.Split('|');
                    if (parts[0].Length > 0 && parts[0] != p.Name && !with.Exists(x => x.StartsWith(parts[0])))
                        with.Add(parts[0] + (parts.Length > 1 ? " (" + parts[1].ToLowerInvariant().Replace('_', ' ') + ")" : ""));
                }
            }
            if (with.Count > 0)
                sb.Append("- With the player, standing right beside them (you see them plainly): ").Append(string.Join(", ", with.ToArray())).Append('.')
                  .Append(watchWith ? " The city watch is WITH the player - if they say the guards are here, it is true." : "").Append('\n');
            if (watchNear > 0)
                sb.Append("- ").Append(watchNear).Append(watchNear == 1 ? " guard of the city watch stands" : " guards of the city watch stand").Append(" nearby.\n");
            if (gm.PlayerEnterExit.IsPlayerInsideBuilding)
                Room(sb, p, at);
        }

        /// <summary>The people in the same room as the player: shopkeepers, guests, residents.</summary>
        static void Room(StringBuilder sb, NpcProfile p, Vector3 at)
        {
            var names = new List<string>();
            var unseen = new List<string>();
            int others = 0;
            foreach (StaticNPC n in DaggerfallWorkshop.ActiveGameObjectDatabase.GetActiveStaticNPCs())
            {
                if (n == null || !n.isActiveAndEnabled || Vector3.Distance(at, n.transform.position) > RoomRange)
                    continue;
                string name = NpcBody.NameOf(n);
                if (string.IsNullOrEmpty(name) || name == p.Name)
                    continue;
                // Reason: somebody on another floor or behind a wall is in the building, not in the room.
                if (!NpcPerception.InSight(n.transform.position))
                {
                    if (unseen.Count < 6 && !unseen.Contains(name))
                        unseen.Add(name);
                }
                else if (names.Count < 6 && !names.Contains(name))
                    names.Add(name);
                else
                    others++;
            }
            if (names.Count > 0)
                sb.Append("- Also here in the room: ").Append(string.Join(", ", names.ToArray())).Append(others > 0 ? " and " + others + " more" : "").Append(".\n");
            bool lives;
            if (unseen.Count > 0 && NpcPerception.Belongs(p, GameManager.Instance.PlayerEnterExit.BuildingDiscoveryData.buildingKey, out lives))
                sb.Append("- Elsewhere in this building, not in sight from here (you know they are in because you belong here): ")
                  .Append(string.Join(", ", unseen.ToArray())).Append(".\n");
        }

        // Reason: "I don't know whose house this is" while HomeOf named the owner - cut for every residence, every town.
        static readonly Regex DeniesHereHome = new Regex(
            @"\b(don'?t\s+know|do\s+not\s+know|no\s+idea|not\s+sure|cannot\s+say|can'?t\s+say)\b.{0,48}\b(whose\s+(house|home)|who(se)?\s+(lives?|owns?)|this\s+(house|home|place|residence))\b|" +
            @"\b(just\s+(a|some)\s+(residence|house|home)|some\s+(random\s+)?(house|residence)|a\s+house\s+in\s+(town|the\s+town))\b",
            RegexOptions.IgnoreCase);

        /// <summary>True when the text pretends not to know the house the player actually stands in (any owner, any town).</summary>
        public static bool FalseHere(string text)
        {
            if (string.IsNullOrEmpty(text))
                return false;
            string home = HereHome();
            return home.Length > 0 && DeniesHereHome.IsMatch(text);
        }

        /// <summary>Owner label for the building the player stands in, or "" outdoors / unknown.</summary>
        public static string HereHome()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.PlayerEnterExit == null || !gm.PlayerEnterExit.IsPlayerInsideBuilding)
                return "";
            return HomeOf(gm.PlayerEnterExit.BuildingDiscoveryData.buildingKey, gm);
        }

        static string Place(GameManager gm)
        {
            PlayerEnterExit pee = gm.PlayerEnterExit;
            bool night = DaggerfallUnity.Instance.WorldTime.Now.IsNight;
            if (pee.IsPlayerInsideDungeon)
                return "You are deep in a dungeon, in the dark.";
            if (pee.IsPlayerInsideBuilding)
            {
                // Reason: inside a residence the display name is often bare "Residence"; NPCs must know whose house it is.
                string home = HomeOf(pee.BuildingDiscoveryData.buildingKey, gm);
                if (home.Length > 0)
                    return "You are inside " + home + ". This IS that person's home - never pretend you are somewhere else, " +
                           "or that this house belongs to another, or that you do not know whose house this is. " +
                           "If asked where you are, name " + home + " plainly.";
                string shown = pee.BuildingDiscoveryData.displayName;
                return "You are inside " + (string.IsNullOrEmpty(shown) ? "a building" : shown) + ".";
            }
            string town = CurrentTown();
            return "You are out in the " + (town.Length > 0 ? "streets of " + town : "open country") + (night ? ", at night - it is dark." : ", in daylight.");
        }

        /// <summary>Whose home this building is, from HomeKey (any adult in the current town), or "".</summary>
        static string HomeOf(int building, GameManager gm)
        {
            if (building == 0 || gm.PlayerGPS == null || !gm.PlayerGPS.CurrentLocation.Loaded)
                return "";
            string region = gm.PlayerGPS.CurrentRegionName, town = gm.PlayerGPS.CurrentLocation.Name;
            var names = new List<string>();
            foreach (NpcProfile p in NpcProfileStore.AllInTown(region, town))
                // Reason: a built house's door key is not the HomeKey its residents carry (they keep the template key).
                if (NpcSiteDoors.LivesHere(p, building) && p.Status != "dead" && p.Status != "exiled" && !string.IsNullOrEmpty(p.Name) &&
                    !names.Contains(p.Name))
                    names.Add(string.IsNullOrEmpty(p.HomeName) ? p.Name + "'s house" : p.HomeName);
            if (names.Count == 0)
                return "";
            if (names.Count == 1)
                return names[0];
            return string.Join(" / ", names.ToArray()) + " (shared)";
        }

        static string CurrentTown()
        {
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            return gps != null && gps.CurrentLocation.Loaded ? gps.CurrentLocation.Name : "";
        }

        static int Crowd(Vector3 at)
        {
            int n = 0;
            foreach (GameObject go in ActiveGameObjectDatabase.GetActiveCivilianMobileObjects())
                if (go != null && go.activeInHierarchy && Vector3.Distance(at, go.transform.position) <= CrowdRange)
                    n++;
            // Reason: the NPC being talked to is one of them.
            return Mathf.Max(0, n - 1);
        }

        /// <summary>Where it stands as seen from the player: in front, behind, left or right.</summary>
        internal static string Side(Transform player, Vector3 pos)
        {
            Vector3 to = pos - player.position;
            Vector3 fwd = player.forward;
            to.y = 0f;
            fwd.y = 0f;
            float angle = Vector3.SignedAngle(fwd, to, Vector3.up);
            if (Mathf.Abs(angle) <= 45f)
                return "in front of the player";
            if (Mathf.Abs(angle) >= 135f)
                return "right behind the player";
            return angle > 0f ? "to the player's right" : "to the player's left";
        }
    }
}
