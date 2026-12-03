// NPC Minds - makes the simulation visible: residents who are away, jailed, exiled or dead are
// really missing from their homes, and reappear when they come back. Never touches quest,
// story, service (shop/guild/temple/tavern) or child NPCs.
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class WorldPresence
    {
        const float ScanInterval = 2f;

        static readonly List<StaticNPC> hidden = new List<StaticNPC>();
        static float nextScan;
        static string stayKey = "";
        static int stayBuilding;
        static float stayUntil;
        static int claimKey = int.MinValue;
        static bool claimYes;

        public static void Tick()
        {
            if (Time.realtimeSinceStartup < nextScan)
                return;
            nextScan = Time.realtimeSinceStartup + ScanInterval;
            if (GameManager.Instance.PlayerGPS == null || !GameManager.Instance.PlayerGPS.CurrentLocation.Loaded)
                return;
            // Reason: the hold from a talk ends once the player is back outside, so the next visit follows the day.
            PlayerEnterExit pee = GameManager.Instance.PlayerEnterExit;
            if (pee != null && !pee.IsPlayerInsideBuilding)
            {
                stayKey = "";
                stayBuilding = 0;
                stayUntil = 0f;
            }
            claimKey = int.MinValue;

            RestoreReturned();
            HideAbsent();
            if (!GameManager.Instance.PlayerEnterExit.IsPlayerInside)
                SwapAbsentWalkers();
        }

        /// <summary>
        /// A street walker who wears the name of someone away, jailed or dead becomes a stranger.
        /// Reason: the town news said Chrystyrrya Masterston was away while a walker with her name and face
        /// still strolled the square. Swapped only out of sight, so nobody changes face in front of the player.
        /// </summary>
        static void SwapAbsentWalkers()
        {
            if (GameManager.Instance.MainCamera == null)
                return;
            foreach (GameObject go in DaggerfallWorkshop.ActiveGameObjectDatabase.GetActiveCivilianMobileObjects())
            {
                MobilePersonNPC w = go != null && go.activeInHierarchy ? go.GetComponent<MobilePersonNPC>() : null;
                if (w == null || w.IsGuard || w.Motor == null || string.IsNullOrEmpty(w.NameNPC) || NpcPartnerBody.IsBody(w))
                    continue;
                NpcProfile p = NpcProfileStore.FindByKey(NpcTarget.FromMobile(w).Key);
                if (p == null || !Gone(p) || p.Status == "with_player" || NpcPlan.IsMember(p.Key) ||
                    NpcWorldStore.World.CompanionKey == p.Key || !string.IsNullOrEmpty(p.Bond))
                    continue;
                if (InView(w.Motor.transform.position))
                    continue;
                string old = w.NameNPC;
                MakeStranger(w);
                // #region agent log
                NpcHandover.Dbg("H183", "absent walker swapped", "{\"was\":" + NpcHandover.Q(old) + ",\"status\":" + NpcHandover.Q(p.Status) + ",\"now\":" + NpcHandover.Q(w.NameNPC) + "}");
                // #endregion
            }
        }

        static void HideAbsent()
        {
            StaticNPC[] npcs = System.Linq.Enumerable.ToArray(DaggerfallWorkshop.ActiveGameObjectDatabase.GetActiveStaticNPCs());
            bool changed = false;
            foreach (StaticNPC npc in npcs)
            {
                // Reason: a picture NPC Minds put up is placed and taken away by NpcPartnerBody, never by this scan.
                if (NpcBody.IsFlatBody(npc))
                    continue;
                NpcProfile p = NpcProfileStore.FindByKey(NpcTarget.KeyOf(npc));
                if (p == null)
                    continue;
                // Reason: Request M - the picture the game drew for this person is theirs wherever they are shown.
                changed |= NpcLook.Note(p, npc);
                // Reason: once an NPC is seen as part of a quest it is protected forever, so the
                // main quest and other quests can always find their people.
                bool story = NpcTarget.IsStory(npc);
                if (story && !p.StoryPerson)
                {
                    p.StoryPerson = true;
                    changed = true;
                }
                // Reason: Request M - a child's picture stands for a child. Once that person has come of age they
                // wear their grown body (NpcPartnerBody shows it), so the small picture leaves the house for good.
                if (npc.IsChildNPC && !story && NpcLifeStage.GrownKey(p.Key))
                {
                    npc.gameObject.SetActive(false);
                    continue;
                }
                if (!p.Protected && (story || npc.IsChildNPC))
                {
                    p.Protected = true;
                    if (p.Status != "home")
                        SocietySim.SetHome(p, null, null, null);
                    changed = true;
                    continue;
                }
                // Reason: staff who stepped away for a plan with the player are out fighting beside them.
                // A person the player is talking to stays in the room; closing the talk does not remove them.
                if (!Away(npc, p) || Staying(p))
                    continue;
                npc.gameObject.SetActive(false);
                hidden.Add(npc);
            }
            if (changed)
                NpcProfileStore.MarkDirty();
        }

        /// <summary>True when the point is on screen within 60 m (a face swap there would be seen).</summary>
        public static bool InView(Vector3 at)
        {
            Camera cam = GameManager.Instance.MainCamera;
            if (cam == null)
                return true;
            Vector3 v = cam.WorldToViewportPoint(at);
            return v.z > 0f && v.z < 60f && v.x > -0.1f && v.x < 1.1f && v.y > -0.1f && v.y < 1.1f;
        }

        /// <summary>The walker becomes a new stranger: fresh look and name, same race as the town's crowd.</summary>
        public static void MakeStranger(MobilePersonNPC w)
        {
            w.raceToBeSet = w.Race;
            w.genderToBeSet = UnityEngine.Random.value < 0.5f ? DaggerfallWorkshop.Game.Entity.Genders.Female : DaggerfallWorkshop.Game.Entity.Genders.Male;
            w.outfitVariantToBeSet = -1;
            w.ApplyPersonSettingsViaInspector();
            if (w.Asset == null)
                return;
            // Reason: the engine lifted the billboard for the old sprite's height; the new sprite needs its own.
            w.Asset.transform.localPosition = Vector3.zero;
            Vector2 size = w.Asset.GetSize();
            if (Mathf.Abs(size.y - 2f) > 0.1f)
                w.Asset.transform.Translate(0, (size.y - 2f) * 0.52f, 0);
        }

        static void RestoreReturned()
        {
            for (int i = hidden.Count - 1; i >= 0; i--)
            {
                StaticNPC npc = hidden[i];
                if (npc == null)
                {
                    hidden.RemoveAt(i);
                    continue;
                }
                NpcProfile p = NpcProfileStore.FindByKey(NpcTarget.KeyOf(npc));
                if (p == null || !Away(npc, p))
                {
                    npc.gameObject.SetActive(true);
                    hidden.RemoveAt(i);
                }
            }
        }

        /// <summary>The person a talk was opened with stays through the conversation.</summary>
        public static void Stay(NpcProfile p)
        {
            PlayerEnterExit pee = GameManager.HasInstance ? GameManager.Instance.PlayerEnterExit : null;
            if (p == null || string.IsNullOrEmpty(p.Key) || pee == null || !pee.IsPlayerInsideBuilding)
            {
                stayKey = "";
                stayBuilding = 0;
                stayUntil = 0f;
                return;
            }
            stayKey = p.Key;
            stayBuilding = pee.BuildingDiscoveryData.buildingKey;
            stayUntil = float.MaxValue;
        }

        /// <summary>The talk has closed. They stay in the room until the player leaves the building.</summary>
        public static void TalkEnded()
        {
            // Reason: shortening the hold here made the next scan deactivate the person as the window closed.
            // A static figure cannot walk out; removing them is the disappearance the player reported.
        }

        /// <summary>The grace after a talk is over, so the schedule applies. A check uses this; play uses the clock.</summary>
        public static void LetSchedule()
        {
            stayUntil = 0f;
        }

        static bool Staying(NpcProfile p)
        {
            if (p == null || stayKey.Length == 0 || p.Key != stayKey)
                return false;
            PlayerEnterExit pee = GameManager.Instance.PlayerEnterExit;
            if (pee == null || !pee.IsPlayerInsideBuilding || pee.BuildingDiscoveryData.buildingKey != stayBuilding)
            {
                stayKey = "";
                return false;
            }
            if (Time.realtimeSinceStartup >= stayUntil)
            {
                stayKey = "";
                return false;
            }
            return true;
        }

        /// <summary>True when this person is in this house as a visitor, not because they live here.</summary>
        public static bool Visiting(NpcProfile p, int building)
        {
            if (p == null || building == 0)
                return false;
            LifeState l = NpcSimStore.Life(p);
            return l != null && l.Place == "visit:" + building;
        }

        /// <summary>Mark that this person is visiting this building, or clear that mark when <paramref name="building"/> is 0.</summary>
        public static void MarkVisit(NpcProfile p, int building)
        {
            if (p == null)
                return;
            LifeState l = NpcSimStore.Life(p);
            if (l == null)
                return;
            if (building == 0)
            {
                if (l.Place != null && l.Place.StartsWith("visit:"))
                    l.Place = "";
                return;
            }
            l.Place = "visit:" + building;
        }

        /// <summary>Drop a figure from the away list. A check puts back the face it borrowed.</summary>
        public static void Release(StaticNPC npc)
        {
            if (npc != null)
                hidden.Remove(npc);
        }

        /// <summary>Hide residents who are not home, on the interior that just opened, before the player can speak to them.</summary>
        public static void HideHere(Transform root)
        {
            claimKey = int.MinValue;
            if (root == null)
                return;
            PlayerEnterExit inside = GameManager.Instance != null ? GameManager.Instance.PlayerEnterExit : null;
            int here = inside != null && inside.IsPlayerInsideBuilding ? inside.BuildingDiscoveryData.buildingKey : 0;
            // Reason: a claimed-empty house still showed stock faces that were not under "People Flats".
            bool strip = NpcEmptyHomeDoor.ClaimedOut(here);
            int figures = 0, away = 0;
            foreach (StaticNPC npc in root.GetComponentsInChildren<StaticNPC>(true))
            {
                if (npc == null || NpcBody.IsFlatBody(npc))
                    continue;
                figures++;
                NpcProfile p = NpcProfileStore.FindByKey(NpcTarget.KeyOf(npc));
                if (p == null)
                {
                    if (strip && !NpcTarget.IsQuestNpc(npc) && npc.gameObject.activeSelf)
                    {
                        npc.gameObject.SetActive(false);
                        if (!hidden.Contains(npc))
                            hidden.Add(npc);
                    }
                    continue;
                }
                if (Staying(p) || !Away(npc, p))
                    continue;
                away++;
                if (!npc.gameObject.activeSelf)
                    continue;
                npc.gameObject.SetActive(false);
                if (!hidden.Contains(npc))
                    hidden.Add(npc);
            }
            // Reason: one line per building entered, so an empty house can be traced to who was sent away and at what hour.
            if (here != 0 && figures > 0)
                Debug.Log("NPC Minds presence " + here + ": " + (figures - away) + " of the game's " + figures +
                          " figures stand here at " + NpcRoutine.Hour() + ":00; " + away + " are away by their day.");
        }

        /// <summary>True when this stock figure must not be standing here now.</summary>
        static bool Away(StaticNPC npc, NpcProfile p)
        {
            // Reason: childhood keeps a child from harm (Protected) but not from going out to play; story children stay.
            if (npc.IsChildNPC && NpcLifeStage.IsChild(p))
                return !p.StoryPerson && OutOfHome(npc, p);
            if (p.Protected && !NpcPlan.IsMember(p.Key))
                return false;
            return Gone(p) || OutOfHome(npc, p);
        }

        /// <summary>
        /// A house's own stock resident stands there only while their day says home, and not at all once they moved out.
        /// Reason: every home showed its stock faces while those people were at work, at the tavern or living elsewhere.
        /// </summary>
        static bool OutOfHome(StaticNPC npc, NpcProfile p)
        {
            if (!NpcMindsConfig.Settings.SocietySim || p.Key.Contains("|past"))
                return false;
            PlayerEnterExit pee = GameManager.Instance.PlayerEnterExit;
            int building = pee.IsPlayerInsideBuilding ? pee.BuildingDiscoveryData.buildingKey : 0;
            if (building == 0 || npc.Data.buildingKey != building)
                return false;
            // Reason: Request M - a child is out in the street at the hours their day says play (NpcChildPlay shows
            // them by the door); at every other hour the child is where the game drew them. This holds for a child
            // the game drew in a tavern or temple too - left standing inside as well, they were in two places.
            if (npc.IsChildNPC)
                return NpcChildPlay.AtPlay(p);
            if (!NpcSiteDoors.IsResidence(building))
                return false;
            // Reason: a visitor is in the room on purpose while the people who live here are out.
            if (Visiting(p, building))
                return false;
            // Reason: talking creates a profile for a stock face. In a house no household claims, that face
            // is who lives there; hiding them because the new profile has no home is the vanish on close.
            if (!NpcSiteDoors.LivesHere(p, building))
                return HouseHasHousehold(building);
            return !NpcFamilyLife.OughtToBeHome(p);
        }

        /// <summary>True when some living person of this town is recorded in this house.</summary>
        static bool HouseHasHousehold(int building)
        {
            if (building == claimKey)
                return claimYes;
            claimKey = building;
            claimYes = false;
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            if (gps == null || !gps.CurrentLocation.Loaded)
                return false;
            List<NpcProfile> folk = NpcProfileStore.AllInTown(gps.CurrentRegionName, gps.CurrentLocation.Name);
            if (folk == null)
                return false;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile q = folk[i];
                if (q != null && q.Status != "dead" && q.Status != "exiled" && NpcSiteDoors.LivesHere(q, building))
                {
                    claimYes = true;
                    break;
                }
            }
            return claimYes;
        }

        /// <summary>
        /// Absent residents are hidden. Reason: with the town simulation off, only absences the player caused
        /// (out together, kidnapped, hiding in fear, killed) still apply.
        /// </summary>
        static bool Gone(NpcProfile p)
        {
            if (!SocietySim.IsAbsent(p))
                return false;
            return NpcMindsConfig.Settings.SocietySim || p.Status == "with_player" || p.Status == "kidnapped" ||
                   p.Status == "hiding" || p.Status == "dead";
        }
    }
}
