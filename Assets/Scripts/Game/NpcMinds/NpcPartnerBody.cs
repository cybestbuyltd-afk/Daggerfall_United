// NPC Minds - going out together: someone walks with the player to their home, to the tavern or just along,
// and a sweetheart or partner is at home whenever the player comes in. The body is the game's own walking
// townsperson driven by NPC Minds, so it can be talked to like anyone else.
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;

namespace NpcMinds
{
    public static class NpcPartnerBody
    {
        public const string GoHome = "go_home", GoTavern = "go_tavern", GoWalk = "go_walk", Stay = "stay", GoTemple = "go_temple";
        // Reason: the AI already decided they want to go; these only stop people who openly dislike the player.
        public const int OutingOpinion = -10, HomeOpinion = 15;
        const int OutingMinutes = 360;
        const float ThinkInterval = 0.5f;

        // Reason: a few bodies at once - the one out with the player, a partner at home, a date, a plan member and a
        // tavern regular can all be in the same place. A household or a sitting council needs more than three.
        const int MaxBodies = 3, HouseBodies = 6;
        static readonly List<NpcBody> bodies = new List<NpcBody>();
        static readonly List<NpcProfile> wanted = new List<NpcProfile>();
        static Vector3? spawnAt;
        static MobilePersonNPC hideWalker;    // the street walker who left with the player, hidden once the talk closes
        static float nextThink;

        public static bool IsBody(MobilePersonNPC npc)
        {
            return npc != null && (bodies.Exists(b => b.Npc == npc) || NpcScenes.IsBody(npc));
        }

        public static NpcProfile ProfileOf(MobilePersonNPC npc)
        {
            NpcBody b = npc != null ? bodies.Find(x => x.Npc == npc && x.Shown) : null;
            return b != null && b.Key != null ? NpcProfileStore.FindByKey(b.Key) : NpcScenes.ProfileOf(npc);
        }

        /// <summary>Starts an outing from the AI action. Returns the line for the talk window, or empty if they will not go.</summary>
        public static string StartOuting(NpcProfile p, string action, NpcTarget target, string hint = null)
        {
            GameManager gm = GameManager.Instance;
            if (!NpcMindsConfig.Settings.AllowRomance || p.Protected || p.Occupation == "child" || NpcCompanion.Current == p)
                return "";
            if (p.Status != "home" && p.Status != "with_player")
                return "";
            if (p.Disposition < (action == GoHome ? HomeOpinion : OutingOpinion) && !NpcRomance.IsBonded(p))
                return "";
            if (!InTown(p))
                return "";

            WorldState w = NpcWorldStore.World;
            if (!string.IsNullOrEmpty(w.OutingKey) && w.OutingKey != p.Key)
                EndOuting(NpcProfileStore.FindByKey(w.OutingKey), null);

            int building = 0;
            string line;
            if (action == GoHome)
            {
                // Reason: the walk home ends at the door of the house they live in (a built house has its own).
                if (!NpcRomance.EnsureHome(p) || CurrentBuilding() == NpcSiteDoors.HomeDoor(p))
                    return "";
                building = NpcSiteDoors.HomeDoor(p);
                line = "(" + p.Name + " walks with you to " + p.HomeName + " - it is marked on your map.)";
            }
            else if (action == GoTavern)
            {
                string tavern;
                building = NpcRomance.FindTavern(hint, out tavern);
                if (building == 0 || CurrentBuilding() == building)
                    return "";
                line = "(" + p.Name + " comes with you to " + tavern + " - it is marked on your map.)";
            }
            else if (action == GoTemple)
            {
                string temple;
                building = NpcPartnerLife.FindTemple(out temple);
                if (building == 0)
                    return "";
                line = "(" + p.Name + " takes your hand. Walk together to " + temple + " for the wedding - it is marked on your map.)";
            }
            else
            {
                line = "(" + p.Name + " walks along with you.)";
            }

            w.OutingKey = p.Key;
            w.OutingDest = action;
            w.OutingBuilding = building;
            w.OutingUntilMinute = NpcProfileStore.CurrentMinute() + OutingMinutes;
            w.OutingArrived = false;
            p.Status = "with_player";
            if (target != null && target.Mobile != null && !IsBody(target.Mobile))
            {
                NpcLooks.Keep(p, target.Mobile);
                hideWalker = target.Mobile;
                spawnAt = target.Mobile.transform.position;
            }
            else if (target != null && target.Static != null)
            {
                spawnAt = target.Static.transform.position;
            }
            NpcProfileStore.AddMemory(p, action == GoHome ? "I invited the stranger to my home." :
                                         action == GoTavern ? "I went to the tavern with the stranger." : "I went for a walk with the stranger.");
            return line;
        }

        /// <summary>The outing is over: they go home (or stay where they are, if that is home).</summary>
        public static void EndOuting(NpcProfile p, string hud)
        {
            WorldState w = NpcWorldStore.World;
            if (p == null || w.OutingKey != p.Key)
                return;
            w.OutingKey = "";
            w.OutingDest = "";
            w.OutingBuilding = 0;
            w.OutingUntilMinute = -1;
            w.OutingArrived = false;
            if (p.Status == "with_player")
                p.Status = "home";
            if (!string.IsNullOrEmpty(hud))
                NpcHud.Say(hud);
            nextThink = 0f;
        }

        /// <summary>Prompt line while out together.</summary>
        public static void DescribeOuting(StringBuilder sb, NpcProfile p)
        {
            WorldState w = NpcWorldStore.World;
            if (w.OutingKey != p.Key)
                return;
            string where = w.OutingDest == GoHome ? "your home" : w.OutingDest == GoTavern ? "the tavern" :
                           w.OutingDest == GoTemple ? "the temple, to be wed" : "a walk around town";
            sb.Append(w.OutingArrived ? "You are now at " + where + " together with the player. Enjoy it like a real outing: order food or drink, " +
                                        "talk about your day, laugh, notice the people around you (action \"meal\" to share dinner).\n"
                                      : "You are walking with the player to " + where + " right now - you lead the way.\n");
        }

        public static void Rules(StringBuilder sb)
        {
            if (!NpcMindsConfig.Settings.AllowRomance)
                return;
            sb.Append(", \"go_home\" (walk with the player to your home NOW, if you want to invite them)")
              .Append(", \"go_tavern\" (go with the player to the tavern NOW - name it in what you say; a later hour or another day is meet_tavern)")
              .Append(", \"go_walk\" (walk along with the player for a while)")
              .Append(", \"stay\" (stop going along with the player)");
            NpcDates.Rules(sb);
        }

        /// <summary>Hides the bodies before a save is loaded or memory is wiped; Tick shows them again if needed.</summary>
        public static void Reset()
        {
            foreach (NpcBody b in bodies)
                b.Hide();
            hideWalker = null;
            spawnAt = null;
            wanted.Clear();
            nextThink = 0f;
        }

        /// <summary>Called every frame in game state.</summary>
        public static void Tick()
        {
            if (GameManager.IsGamePaused || GameManager.Instance.PlayerObject == null)
                return;
            if (hideWalker != null)
            {
                if (hideWalker.Motor != null)
                    hideWalker.Motor.gameObject.SetActive(false);
                hideWalker = null;
            }
            foreach (NpcBody b in bodies)
                if (b.Shown && b.Go != null && !b.Go.activeSelf)
                {
                    // Reason: something else hid the body (a scene change, another script) - they are not dead, show them again later.
                    if (b.WasKilled())
                        OnBodyKilled(b);
                    else
                    {
                        Debug.Log("NPC Minds: body of " + b.Key + " was hidden without a kill; it will be shown again.");
                        b.Shown = false;
                        b.Key = null;
                    }
                    return;
                }
            if (Time.realtimeSinceStartup >= nextThink)
            {
                nextThink = Time.realtimeSinceStartup + ThinkInterval;
                WhoShouldBeHere();
            }
            foreach (NpcBody b in bodies)
                if (b.Shown && !wanted.Exists(p => p.Key == b.Key))
                    b.Hide();

            int scene = SceneId();
            WorldState w = NpcWorldStore.World;
            for (int slot = 0; slot < wanted.Count; slot++)
            {
                NpcProfile p = wanted[slot];
                NpcBody b = bodies.Find(x => x.Shown && x.Key == p.Key);
                if (b == null || b.Scene != scene)
                {
                    Show(b ?? Free(), p, scene, slot);
                    continue;
                }
                bool outing = w.OutingKey == p.Key;
                bool atDestination = w.OutingArrived && CurrentBuilding() == w.OutingBuilding && w.OutingBuilding != 0;
                if (outing && !atDestination)
                {
                    NpcTrail.Record(GameManager.Instance.PlayerObject.transform.position);
                    b.Follow();
                }
                else
                    b.Idle();
            }
        }

        static NpcBody Free()
        {
            NpcBody b = bodies.Find(x => !x.Shown);
            if (b == null && bodies.Count < Cap())
            {
                b = new NpcBody();
                bodies.Add(b);
            }
            return b;
        }

        static int Cap()
        {
            int door = CurrentBuilding();
            // Reason: street crowds stay small; a house or a hall has to hold the people who belong there.
            bool house = door != 0 && (NpcSiteDoors.SiteOf(door) != null || GameManager.Instance.PlayerEnterExit.IsPlayerInsideResidence);
            return house ? HouseBodies : MaxBodies;
        }

        /// <summary>Everyone who should stand here now, the one out with the player first.</summary>
        static void WhoShouldBeHere()
        {
            wanted.Clear();
            WorldState w = NpcWorldStore.World;
            if (!string.IsNullOrEmpty(w.OutingKey))
            {
                NpcProfile o = NpcProfileStore.FindByKey(w.OutingKey);
                if (o == null || o.Status == "dead")
                    w.OutingKey = "";
                else if (!InTown(o))
                    EndOuting(o, o.Name + " heads back home to " + o.Town + ".");
                else if (NpcProfileStore.CurrentMinute() > w.OutingUntilMinute)
                    EndOuting(o, o.Name + " has to go home now.");
                else
                {
                    CheckArrival(o, w);
                    if (NpcWorldStore.World.OutingKey == o.Key)
                        Want(o);
                }
            }
            int building = CurrentBuilding();
            if (building == 0)
            {
                notedBuilding = -1;
                return;
            }
            string town = GameManager.Instance.PlayerGPS.CurrentLocation.Name;
            Project site = NpcSiteDoors.SiteOf(building);
            Want(NpcDates.WaitingAt(building, town));
            foreach (NpcProfile planned in NpcPlanErrand.WaitingAt(building))
                Want(planned);
            foreach (NpcProfile toTalk in NpcPlanDeeds.TalkTargetsAt(building))
                Want(toTalk);
            Want(NpcPeopleFinder.SoughtAt(building));
            foreach (NpcProfile p in NpcProfileStore.AllBonded())
            {
                // Reason: a vanilla house shows its own static resident by schedule (WorldPresence); anyone whose stock
                // face belongs to another building (moved in with a spouse) needs a body here. A built site hid those faces, so
                // only people whose real schedule says home are Want()'d here — never invent a full house.
                if (NpcSiteDoors.LivesHere(p, building) && p.Town == town && NpcFamilyLife.OughtToBeHome(p) &&
                    (site != null || StaticHome(p) != building))
                    Want(p);
            }
            string region = GameManager.Instance.PlayerGPS.CurrentRegionName;
            foreach (NpcProfile p in NpcProfileStore.AllInTown(region, town))
            {
                if (NpcSiteDoors.LivesHere(p, building) && NpcFamilyLife.OughtToBeHome(p) &&
                    (site != null || StaticHome(p) != building || p.GrownDay >= 0) && !p.Key.Contains("|past"))
                    Want(p);
                if (NpcSiteDoors.WorksHere(p, building) && OnDuty(p, site))
                    Want(p);
            }
            Want(NpcRival.InTavern(building));
            Want(NpcRoutine.TavernRegular(building));
            NoteInside(building, site);
        }

        public static bool OnDuty(NpcProfile p, Project site)
        {
            if (p == null || !SocietySim.CanAct(p))
                return false;
            LifeState l = NpcSimStore.Life(p);
            string place = l.Place ?? "";
            if (place.StartsWith("on the way") || place.StartsWith("leaving "))
                return false;
            string act = l.Activity ?? "";
            if (act == NpcRoutine.Work || act == NpcRoutine.Tavern || act == NpcRoutine.Temple)
                return true;
            // Reason: the midday break is still at the hall, so the council is inside the building.
            return site != null && site.Kind == NpcWorksPick.Hall && act == "eating" &&
                   !string.IsNullOrEmpty(site.Name) && place.IndexOf(site.Name) >= 0;
        }

        static int notedBuilding = -1;

        static void NoteInside(int building, Project site)
        {
            if (building == notedBuilding)
                return;
            notedBuilding = building;
            var names = new StringBuilder();
            foreach (NpcProfile p in wanted)
            {
                if (names.Length > 0)
                    names.Append(", ");
                names.Append(p.Name);
            }
            string place = site != null && !string.IsNullOrEmpty(site.Name) ? site.Name : ("building " + building);
            Debug.Log("NPC Minds inside " + place + ": " + (names.Length == 0 ? "(nobody due)" : names.ToString()));
        }

        static void Want(NpcProfile p)
        {
            // Reason: Request M - a baby is in the cradle; Daggerfall has no picture of one, so no body is put up for it.
            if (p == null || !NpcLook.CanShow(p) || wanted.Count >= Cap() || wanted.Exists(x => x.Key == p.Key))
                return;
            int building = CurrentBuilding();
            // Reason: the figure the game drew for this person is already in the room. A walking body was a second
            // copy - two of the innkeeper, two of each tavern patron the day had at their post.
            if (building != 0 && NpcSiteDoors.SiteOf(building) == null && StaticHome(p) == building && p.GrownDay < 0)
                return;
            wanted.Add(p);
        }

        static void CheckArrival(NpcProfile o, WorldState w)
        {
            int building = CurrentBuilding();
            if (!w.OutingArrived && w.OutingBuilding != 0 && building == w.OutingBuilding && w.OutingDest == GoTemple)
            {
                EndOuting(o, null);
                NpcPartnerLife.Wed(o);
                return;
            }
            if (!w.OutingArrived && w.OutingBuilding != 0 && building == w.OutingBuilding)
            {
                w.OutingArrived = true;
                bool home = w.OutingDest == GoHome;
                NpcProfileStore.AddMemory(o, home ? "The stranger walked me home and came inside with me." : "The stranger and I spent time together at the tavern.");
                NpcHud.Say(home ? "You arrive at " + o.HomeName + " together." : "You walk into the tavern together with " + o.Name + ".");
                NpcProfileStore.MarkDirty();
            }
            // Reason: once home, they stay home when the player leaves.
            if (w.OutingArrived && w.OutingDest == GoHome && building != w.OutingBuilding)
                EndOuting(o, o.Name + " stays at home.");
        }

        static void Show(NpcBody b, NpcProfile p, int scene, int slot)
        {
            if (b == null || !b.Ensure())
                return;
            WorldState w = NpcWorldStore.World;
            Vector3? at = null;
            if (w.OutingKey == p.Key)
            {
                at = spawnAt;
                spawnAt = null;
                NpcTrail.Clear();
            }
            if (!at.HasValue && w.BodyKey == p.Key && w.BodyScene == scene)
            {
                at = new Vector3(w.BodyX, w.BodyY, w.BodyZ);
                w.BodyKey = "";
            }
            b.Show(p, scene, at, slot);
        }

        /// <summary>Called when the game is saved: remembers where the first person stood, so a reload puts them back there.</summary>
        public static void RememberSpot()
        {
            WorldState w = NpcWorldStore.World;
            NpcBody b = bodies.Find(x => x.Shown && x.Go != null && x.Key == w.OutingKey) ?? bodies.Find(x => x.Shown && x.Go != null && x.Key != null);
            if (b == null)
            {
                w.BodyKey = "";
                return;
            }
            Vector3 pos = b.Go.transform.position;
            w.BodyKey = b.Key;
            w.BodyScene = b.Scene;
            w.BodyX = pos.x;
            w.BodyY = pos.y;
            w.BodyZ = pos.z;
            NpcWorldStore.MarkDirty();
        }

        /// <summary>The player struck the body down (civilians die in one blow in Daggerfall).</summary>
        static void OnBodyKilled(NpcBody b)
        {
            NpcProfile p = b.Key != null ? NpcProfileStore.FindByKey(b.Key) : null;
            b.Shown = false;
            b.Key = null;
            if (p == null)
                return;
            EndOuting(p, null);
            p.Status = "dead";
            p.StatusUntilDay = -1;
            if (NpcWorldStore.World.PartnerKey == p.Key)
                NpcWorldStore.World.PartnerKey = "";
            p.Bond = "";
            TownState town = NpcWorldStore.Town(p.Region, p.Town);
            NpcWorldStore.AddEvent(town, p.Name + " was killed by the stranger.");
            NpcHud.Say("You struck down " + p.Name + ". " + p.Town + " will call it murder - the watch is coming.", 7f);
            Debug.Log("NPC Minds: the player killed " + p.Key + " (health 0 / crime Murder).");
            NpcWorldStore.AddNews(p.Region, p.Town, p.Name + " was murdered in " + p.Town + ".");
            NpcWorldStore.AddDeed("killed " + p.Name + ".");
            NpcFeelings.Mourn(p, NpcProfileStore.AllInTown(p.Region, p.Town));
            NpcNemesis.Avenger(p);
            NpcProfileStore.MarkDirty();
            NpcWorldStore.MarkDirty();
        }

        static bool InTown(NpcProfile p)
        {
            GameManager gm = GameManager.Instance;
            return gm.PlayerGPS.CurrentLocation.Loaded && gm.PlayerGPS.CurrentLocation.Name == p.Town && !gm.PlayerEnterExit.IsPlayerInsideDungeon;
        }

        public static int CurrentBuilding()
        {
            PlayerEnterExit pee = GameManager.Instance.PlayerEnterExit;
            return pee.IsPlayerInsideBuilding ? pee.BuildingDiscoveryData.buildingKey : 0;
        }

        /// <summary>Changes whenever the player goes in or out of a building, so the bodies are placed again.</summary>
        static int SceneId()
        {
            PlayerEnterExit pee = GameManager.Instance.PlayerEnterExit;
            return pee.IsPlayerInsideDungeon ? -1 : CurrentBuilding();
        }

        static int StaticHome(NpcProfile p)
        {
            string[] parts = p.Key.Split('|');
            int key;
            return parts.Length == 4 && int.TryParse(parts[2], out key) ? key : 0;
        }
    }
}
