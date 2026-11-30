// NPC Minds - test-key act helpers (kept out of NpcTestWarp for the 500-line cap).
using System.Collections.Generic;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.Utility;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcTestWarpActs
    {
        static int needStep;
        static int rewardStep;
        static string rewardGiver;
        static int roadStep;

        /// <summary>Ctrl+Alt+Shift+F8: drops every hostile foe within 80 m (not watch/allies).</summary>
        public static void KillNear()
        {
            Vector3 me = GameManager.Instance.PlayerObject.transform.position;
            int n = 0;
            // Reason: bare Object is ambiguous with System.Object under the mod merge usings.
            foreach (DaggerfallEntityBehaviour b in UnityEngine.Object.FindObjectsOfType<DaggerfallEntityBehaviour>())
                if (b.Entity != null && b.EntityType != EntityTypes.Player && b.Entity.CurrentHealth > 0 &&
                    Vector3.Distance(b.transform.position, me) < 80f && b.GetComponent<EnemyMotor>() != null &&
                    b.GetComponent<EnemyMotor>().IsHostile && b.Entity.Team != MobileTeams.PlayerAlly)
                {
                    b.Entity.SetHealth(0);
                    n++;
                }
            NpcHud.Say("Test: " + n + " foes dropped", 3f);
            NpcHandover.Dbg("H171", "test kill near", "{\"n\":" + n + ",\"modAlive\":" + NpcFoeBalance.Alive() + "}");
        }

        public static void GoDungeon()
        {
            // Reason: F-loot-first-open — Ctrl+Alt+F8 from a building interior was a no-op (Respawn ignored indoors).
            PlayerEnterExit pee = GameManager.Instance.PlayerEnterExit;
            if (pee != null && pee.IsPlayerInsideBuilding)
                pee.TransitionExterior(false);
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            DaggerfallConnect.DFRegion r = DaggerfallUnity.Instance.ContentReader.MapFileReader.GetRegion(gps.CurrentRegionIndex);
            DaggerfallConnect.Utility.DFPosition me = gps.CurrentMapPixel;
            int best = -1, bestDist = int.MaxValue;
            for (int i = 0; i < r.LocationCount; i++)
            {
                DaggerfallConnect.DFRegion.LocationTypes t = r.MapTable[i].LocationType;
                if (t != DaggerfallConnect.DFRegion.LocationTypes.DungeonRuin && t != DaggerfallConnect.DFRegion.LocationTypes.DungeonKeep &&
                    t != DaggerfallConnect.DFRegion.LocationTypes.Graveyard)
                    continue;
                DaggerfallConnect.Utility.DFPosition px = DaggerfallConnect.Arena2.MapsFile.LongitudeLatitudeToMapPixel(r.MapTable[i].Longitude, r.MapTable[i].Latitude);
                int d = Mathf.Abs(px.X - me.X) + Mathf.Abs(px.Y - me.Y);
                if (d < bestDist) { bestDist = d; best = i; }
            }
            DaggerfallConnect.DFLocation loc = new DaggerfallConnect.DFLocation();
            bool ok = best >= 0 && DaggerfallUnity.Instance.ContentReader.GetLocation(gps.CurrentRegionIndex, best, out loc);
            NpcHandover.Dbg("H171", "test go dungeon", "{\"ok\":" + NpcHandover.B(ok) + ",\"dist\":" + bestDist + "}");
            if (!ok)
                return;
            DaggerfallConnect.Utility.DFPosition mp = DaggerfallConnect.Arena2.MapsFile.LongitudeLatitudeToMapPixel((int)loc.MapTableData.Longitude, loc.MapTableData.Latitude);
            DaggerfallConnect.Utility.DFPosition wp = DaggerfallConnect.Arena2.MapsFile.MapPixelToWorldCoord(mp.X, mp.Y);
            GameManager.Instance.PlayerEnterExit.RespawnPlayer(wp.X, wp.Y, true, true);
        }

        public static void CaptiveTest(bool fill)
        {
            GameManager gm = GameManager.Instance;
            string place = gm.PlayerGPS.CurrentLocation.Name;
            NpcProfile p = null;
            if (gm.PlayerEnterExit.IsPlayerInsideDungeon)
                p = NpcProfileStore.All().Find(x => x.Status == "home" && x.Occupation != "child" && !x.Protected && x.TimesMet > 0);
            if (p != null)
            {
                p.Status = "kidnapped";
                p.AwayPlace = place;
                p.BondSinceDay = NpcProfileStore.CurrentDay();
                if (fill)
                {
                    Transform pl = gm.PlayerObject.transform;
                    GameObject[] rats = DaggerfallWorkshop.Utility.GameObjectHelper.CreateFoeGameObjects(pl.position + pl.forward * 6f, MobileTypes.Rat, 5, MobileReactions.Hostile, null, false);
                    foreach (GameObject r in rats)
                        r.SetActive(true);
                    NpcFoeBalance.Track(rats);
                }
                NpcCaptives.Entered(place);
            }
            NpcHud.Say("Test captive: " + (p != null ? p.Name + " held in " + place + (fill ? " (cap full)" : "") : "not in a dungeon / nobody"), 4f);
            NpcHandover.Dbg("H171", "test captive", "{\"npc\":" + NpcHandover.Q(p != null ? p.Name : "") + ",\"place\":" + NpcHandover.Q(place) + ",\"fill\":" + NpcHandover.B(fill) + "}");
        }

        /// <summary>After F8 enters a building, face the nearest static resident (prefer named over partner body).</summary>
        public static void FaceNearestInside()
        {
            Transform player = GameManager.Instance.PlayerObject.transform;
            Transform best = null;
            float dist = 40f;
            foreach (StaticNPC n in ActiveGameObjectDatabase.GetActiveStaticNPCs())
                if (n != null && n.isActiveAndEnabled && !string.IsNullOrEmpty(n.DisplayName) &&
                    Vector3.Distance(player.position, n.transform.position) < dist)
                {
                    best = n.transform;
                    dist = Vector3.Distance(player.position, n.transform.position);
                }
            if (best == null)
            {
                foreach (GameObject go in ActiveGameObjectDatabase.GetActiveCivilianMobileObjects())
                {
                    if (go == null || !go.activeInHierarchy || Vector3.Distance(player.position, go.transform.position) >= dist)
                        continue;
                    best = go.transform;
                    dist = Vector3.Distance(player.position, go.transform.position);
                }
            }
            if (best == null)
                return;
            Vector3 front = best.forward;
            front.y = 0;
            if (front.sqrMagnitude < 0.01f)
                front = Vector3.forward;
            player.position = best.position + front.normalized * 1.8f + Vector3.up * 0.2f;
            GameManager.Instance.PlayerMouseLook.SetFacing(-front.normalized);
            NpcHandover.Dbg("H58", "test face inside", "{\"at\":" + NpcHandover.Q(best.name) + "}");
        }

        public static NpcProfile Nearest()
        {
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            Transform player = GameManager.Instance.PlayerObject.transform;
            NpcProfile p = null;
            float best = 40f;
            foreach (GameObject go in ActiveGameObjectDatabase.GetActiveCivilianMobileObjects())
            {
                MobilePersonNPC npc = go != null ? go.GetComponent<MobilePersonNPC>() : null;
                if (npc == null || npc.IsGuard || !go.activeInHierarchy || Vector3.Distance(player.position, go.transform.position) >= best)
                    continue;
                NpcProfile q = NpcProfileStore.FindByName(gps.CurrentRegionName, gps.CurrentLocation.Name, npc.NameNPC);
                if (q == null)
                    continue;
                p = q;
                best = Vector3.Distance(player.position, go.transform.position);
            }
            return p;
        }

        /// <summary>Ctrl+F12 (T1.11): street fight plan; Ctrl+Shift+F12 rat; Ctrl+Alt+F12 partial tell step.</summary>
        public static void FightTest(bool beast, bool partial)
        {
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            string town = gps.CurrentLocation.Loaded ? gps.CurrentLocation.Name : "";
            NpcProfile p = Nearest() ?? NpcProfileStore.All().Find(x => x.Town == town && x.Status == "home" && x.Occupation != "child" && x.TimesMet > 0);
            string line = "";
            if (p != null)
            {
                p.Disposition = Mathf.Max(p.Disposition, 40);
                string who = beast ? "the rats" : "the bandits";
                var plan = new ActivePlan { Goal = "drive off " + who + " in the street", Outcome = "the street is safe" };
                plan.Steps.Add(new PlanStep { Do = "fight", Who = who, Foe = beast ? "rat" : "rogue", Count = 1 });
                if (partial)
                    plan.Steps.Add(new PlanStep { Do = "tell", Name = "Nobody Atall", Text = "the street is safe" });
                NpcPlanChoice.TestLoot = true;
                line = NpcPlan.Start(p, null, plan, "");
            }
            NpcHud.Say("Test fight: " + (p != null ? p.Name + " - " + line : "nobody met in this town"), 5f);
            NpcHandover.Dbg("H172", "test fight", "{\"npc\":" + NpcHandover.Q(p != null ? p.Name : "") + ",\"start\":" + NpcHandover.Q(line) + "}");
        }

        /// <summary>T1.15, Shift+F12: own-deed need success/fail steps.</summary>
        public static void NeedTest()
        {
            int n = needStep++ % 3;
            NpcProfile p = NpcProfileStore.AllInTown(GameManager.Instance.PlayerGPS.CurrentRegionName, GameManager.Instance.PlayerGPS.CurrentLocation.Name)
                                          .Find(x => x.Status == "home" && x.Occupation != "child" && !x.Protected && NpcAgentTick.CanBegin(x));
            if (p == null)
            {
                NpcHud.Say("Test need: nobody free", 4f);
                return;
            }
            if (n < 2 || p.NeedKind != "bounty")
            {
                NpcNeeds.Clear(p);
                NpcNeeds.Set(p, n == 0 ? "clear_house" : "bounty", n == 0 ? "Giant_rat" : "Orc",
                             n == 0 ? "Rats have got into my house. I can't sleep for the scratching." : "A orc nearly killed me out in the wilds. It is still out there in its lair and I want it dead.");
            }
            var plan = new ActivePlan { OwnerKey = p.Key, OwnerName = p.Name, Region = p.Region, Town = p.Town, Own = true, Source = "need",
                                        Situation = "need: " + p.NeedText, Goal = n == 0 ? "get rid of the rats in my house" : "see the orc in its lair slain" };
            var step = new PlanStep { Do = NpcPlanAct.Verb, Kind = "help", Text = n == 0 ? "set traps for the rats in the cellar" : "ask at the fighters guild about the orc" };
            plan.Steps.Add(step);
            NpcHabits.State.OwnDeeds.Add(plan);
            NpcAgentTick.Ended(plan, step, n != 2, p.Name + (n == 2 ? " found no one to help" : " did it"));
            NpcHud.Say("Test need " + n + ": " + p.Name + " need now: " + (NpcNeeds.Has(p) ? p.NeedText : "(none)"), 6f);
            NpcHandover.Dbg("H175", "test need", "{\"step\":" + n + ",\"npc\":" + NpcHandover.Q(p.Name) + ",\"need\":" + NpcHandover.Q(p.NeedText) +
                            ",\"memory\":" + NpcHandover.Q(p.Memories.Count > 0 ? p.Memories[p.Memories.Count - 1] : "") + "}");
            if (n == 2)
                NpcNeeds.Clear(p);
        }

        /// <summary>T1.14, Ctrl+Alt+F7: job give / hand-in reward steps.</summary>
        public static void RewardTest()
        {
            int n = rewardStep++ % 5;
            NpcProfile p = rewardGiver != null ? NpcProfileStore.FindByKey(rewardGiver) : null;
            string line;
            if (n == 0 || n == 2)
            {
                p = Nearest();
                if (p == null)
                    p = NpcProfileStore.AllInTown(GameManager.Instance.PlayerGPS.CurrentRegionName, GameManager.Instance.PlayerGPS.CurrentLocation.Name)
                                       .Find(x => !string.IsNullOrEmpty(x.Name));
                rewardGiver = p != null ? p.Key : null;
                string title = p != null ? QuestForge.TryStart(p, new QuestRequest { Kind = "clear_house", Title = "Rats in the cellar" }) : null;
                line = p == null ? "nobody near" : title == null ? "job failed to start" : p.Name + " gave '" + title + "'";
            }
            else if (p == null)
                line = "no giver";
            else
            {
                foreach (ulong uid in QuestMachine.Instance.GetAllActiveQuests())
                {
                    Quest q = QuestMachine.Instance.GetQuest(uid);
                    if (q != null && q.QuestName == QuestForge.LastQuestName)
                        q.StartTask(new Symbol(QuestForge.DoneTask));
                }
                TownSim ts = NpcSimStore.Town(p.Region, p.Town);
                int purse = ts.Purse;
                p.Gold = n == 1 ? 10 : n == 3 ? 0 : 500;
                if (n == 3)
                    ts.Purse = 0;
                line = NpcJobs.HandIn(p);
                if (n == 3)
                    ts.Purse = purse;
            }
            NpcHud.Say("Test reward " + n + ": " + line, 6f);
            NpcHandover.Dbg("H174", "test reward", "{\"step\":" + n + ",\"npc\":" + NpcHandover.Q(p != null ? p.Name : "") + ",\"gold\":" + (p != null ? p.Gold : -1) +
                            ",\"line\":" + NpcHandover.Q(line) + ",\"player\":" + GameManager.Instance.PlayerEntity.GoldPieces + "}");
        }

        /// <summary>T1.13 road-block steps (call from a free test key when needed).</summary>
        public static void RoadTest()
        {
            int n = roadStep++ % 5;
            bool shift = n == 1 || n == 4, alt = n == 2 || n == 4;
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            if (!gps.CurrentLocation.Loaded)
                return;
            string region = gps.CurrentRegionName, town = gps.CurrentLocation.Name;
            TownState t = NpcWorldStore.Town(region, town);
            TownSim ts = NpcSimStore.Town(region, town);
            NpcProfile holder = NpcProfileStore.FindByKey(ts.BlockedBy);
            string step;
            if (!shift && !alt)
            {
                ts.ShortDays = 3;
                for (int i = 0; i < 20 && !NpcProperty.RoadBlocked(ts); i++)
                    NpcProperty.MaybeBlockRoad(t, ts, NpcProfileStore.AllInTown(region, town), new System.Random(i));
                step = "block";
            }
            else if (shift && alt) { if (holder != null) NpcProperty.OnNeedEnded(holder, true); step = "won"; }
            else if (shift) { if (holder != null) NpcNeeds.Clear(holder); step = "give up"; }
            else { ts.BlockedDay -= 30; step = "aged"; }
            NpcProperty.RoadCleared(t, ts, NpcWorldStore.Today());
            string who = holder != null ? holder.Name : "-";
            string line = step + ": road " + (NpcProperty.RoadBlocked(ts) ? "blocked (" + who + ")" : "open");
            NpcHud.Say("Test road: " + line, 5f);
            NpcHandover.Dbg("H173", "test road", "{\"step\":" + NpcHandover.Q(step) + ",\"blocked\":" + NpcHandover.B(NpcProperty.RoadBlocked(ts)) +
                            ",\"won\":" + NpcHandover.B(ts.BlockedWon) + ",\"day\":" + ts.BlockedDay + "}");
        }

        public static void BringTest()
        {
            NpcProfile p = Nearest();
            ActivePlan plan = p != null ? NpcPlan.Of(p.Key) : null;
            bool second = plan != null && plan.Steps.Exists(s => s.Do == NpcPlanBring.Verb);
            string line = "";
            if (p != null)
            {
                NpcHeld.Take(p, DaggerfallWorkshop.Game.Items.ItemBuilder.CreateWeapon(DaggerfallWorkshop.Game.Items.Weapons.Dagger, DaggerfallWorkshop.Game.Items.WeaponMaterialTypes.Iron));
                if (!second)
                    line = NpcPlan.Start(p, null, NpcPlanBring.For(p, NpcPlanBring.KindOf("knife")), "");
            }
            NpcHud.Say("Test bring: " + (p != null ? p.Name + (second ? " got a second dagger" : " holds a dagger; task to bring a knife") : "nobody near"), 4f);
            NpcHandover.Dbg("H169", "test bring", "{\"npc\":" + NpcHandover.Q(p != null ? p.Name : "") + ",\"second\":" + NpcHandover.B(second) + ",\"start\":" + NpcHandover.Q(line) + "}");
        }
    }
}
