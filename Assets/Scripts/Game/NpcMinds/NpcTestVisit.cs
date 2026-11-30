// NPC Minds - F-occupants live check (Ctrl+Alt+Insert): outside, walk into the next house whose household is due
// home now; inside, report who is really visible against who the schedule says should be there.
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcTestVisit
    {
        static int next;

        public static bool Tick(bool ctrl, bool alt)
        {
            if (ctrl && alt && Input.GetKeyDown(KeyCode.PageUp))
            {
                // Reason: loitering indoors is cut short; wait one hour the same way the rest window raises time.
                DaggerfallUnity.Instance.WorldTime.Now.RaiseTime(3600);
                NpcHud.Say("Waited an hour: " + NpcRoutine.Hour() + ":00", 3f);
                return true;
            }
            if (!Input.GetKeyDown(KeyCode.Insert) || !ctrl || !alt)
                return false;
            PlayerEnterExit pee = GameManager.Instance.PlayerEnterExit;
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            // Reason: F7 (exit) is taken by another mod; Shift leaves any building, Shift outside walks into the hall.
            if (pee.IsPlayerInsideBuilding && shift)
                pee.TransitionExterior(true);
            else if (pee.IsPlayerInsideBuilding)
                NpcHud.Say(Write(Report()), 10f);
            else
                NpcHud.Say(shift ? VisitHall() : Visit(), 6f);
            return true;
        }

        /// <summary>Enters the next ordinary house with at least one resident due home (two or more preferred).</summary>
        static string Visit()
        {
            GameManager gm = GameManager.Instance;
            if (!gm.PlayerGPS.CurrentLocation.Loaded || gm.StreamingWorld.CurrentPlayerLocationObject == null)
                return Write("visit ok=False needTown");
            List<NpcProfile> folk = NpcProfileStore.AllInTown(gm.PlayerGPS.CurrentRegionName, gm.PlayerGPS.CurrentLocation.Name);
            var picks = new List<KeyValuePair<DaggerfallStaticDoors, StaticDoor>>();
            var seen = new HashSet<int>();
            bool family = false;
            foreach (DaggerfallStaticDoors dsd in gm.StreamingWorld.CurrentPlayerLocationObject.GetComponentsInChildren<DaggerfallStaticDoors>())
            {
                if (dsd.Doors == null)
                    continue;
                foreach (StaticDoor d in dsd.Doors)
                {
                    if (!seen.Add(d.buildingKey) || !NpcSiteDoors.IsResidence(d.buildingKey) || NpcSiteDoors.SiteOf(d.buildingKey) != null)
                        continue;
                    int due = Due(folk, d.buildingKey).Count;
                    if (due == 0 || (family && due < 2))
                        continue;
                    if (due >= 2 && !family)
                    {
                        family = true;
                        picks.Clear();
                    }
                    picks.Add(new KeyValuePair<DaggerfallStaticDoors, StaticDoor>(dsd, d));
                }
            }
            if (picks.Count == 0)
                return Write("visit ok=False nobodyDueHome hour=" + NpcRoutine.Hour());
            var pick = picks[next++ % picks.Count];
            string names = Names(Due(folk, pick.Value.buildingKey));
            Debug.Log("NPC Minds visit " + pick.Value.buildingKey + ": due home " + names);
            return Enter(pick.Key.transform, pick.Value, true) ? "Visit house " + pick.Value.buildingKey + ": due " + names
                : Write("visit ok=False notDiscovered " + pick.Value.buildingKey);
        }

        /// <summary>Walks through the town hall site's own door, wherever its copied mesh stands.</summary>
        static string VisitHall()
        {
            GameManager gm = GameManager.Instance;
            TownSim ts = gm.PlayerGPS.CurrentLocation.Loaded
                ? NpcSimStore.Town(gm.PlayerGPS.CurrentRegionName, gm.PlayerGPS.CurrentLocation.Name) : null;
            Project hall = ts != null ? NpcHallPlace.Hall(ts) : null;
            int key = NpcSiteDoors.KeyOf(hall);
            if (key == 0)
                return Write("visit ok=False noHall");
            foreach (DaggerfallStaticDoors dsd in UnityEngine.Object.FindObjectsOfType<DaggerfallStaticDoors>())
            {
                if (dsd.Doors == null)
                    continue;
                foreach (StaticDoor d in dsd.Doors)
                    if (d.buildingKey == key)
                    {
                        List<NpcProfile> folk = NpcProfileStore.AllInTown(gm.PlayerGPS.CurrentRegionName, gm.PlayerGPS.CurrentLocation.Name);
                        string names = Names(Due(folk, key));
                        Debug.Log("NPC Minds visit hall " + key + ": due " + names);
                        return Enter(dsd.transform, d, false) ? "Visit " + hall.Name + ": due " + names
                            : Write("visit ok=False hallNotRegistered " + key);
                    }
            }
            GameObject go = NpcSites.Shown(hall);
            DaggerfallStaticDoors have = go != null ? go.GetComponent<DaggerfallStaticDoors>() : null;
            StaticBuilding tb;
            List<StaticDoor> td;
            bool tpl = NpcSiteBuild.FindTemplate(gm.StreamingWorld.CurrentPlayerLocationObject, hall.TemplateKey, out tb, out td);
            return Write("visit ok=False hallDoorNotStanding " + key + " id=" + hall.Id + " status=" + hall.Status +
                         " shown=" + (go != null) + " doors=" + (have != null && have.Doors != null ? have.Doors.Length : -1) +
                         " tplKey=" + hall.TemplateKey + " tplFound=" + tpl + " tplDoors=" + (td != null ? td.Count : -1) +
                         " model=" + hall.ModelId + " enterable=" + NpcSiteModel.Enterable(hall) +
                         " fits=" + NpcSiteModel.FitsKey(hall, hall.TemplateKey) + " plot=" + NpcSitePlots.NeedsPlot(hall));
        }

        static bool Enter(Transform owner, StaticDoor door, bool residence)
        {
            GameManager gm = GameManager.Instance;
            // Reason: PlayerActivate's door click sets the building data; entering directly kept the last building's key.
            PlayerGPS.DiscoveredBuilding db;
            gm.PlayerGPS.DiscoverBuilding(door.buildingKey);
            if (!gm.PlayerGPS.GetDiscoveredBuilding(door.buildingKey, out db))
                return false;
            gm.PlayerEnterExit.BuildingDiscoveryData = db;
            gm.PlayerEnterExit.IsPlayerInsideOpenShop = false;
            gm.PlayerEnterExit.IsPlayerInsideTavern = false;
            gm.PlayerEnterExit.IsPlayerInsideResidence = residence;
            gm.PlayerEnterExit.TransitionInterior(owner, door, true, false);
            return true;
        }

        /// <summary>Same rule as NpcPartnerBody: residents whose day says home, workers on duty here.</summary>
        static List<NpcProfile> Due(List<NpcProfile> folk, int building)
        {
            Project site = NpcSiteDoors.SiteOf(building);
            return folk.FindAll(p => p != null && !p.Key.Contains("|past") &&
                ((NpcSiteDoors.LivesHere(p, building) && NpcFamilyLife.OughtToBeHome(p)) ||
                 (NpcSiteDoors.WorksHere(p, building) && NpcPartnerBody.OnDuty(p, site))));
        }

        /// <summary>visible = stock faces shown + bodies; due = residents whose day says home; ok when they match.</summary>
        static string Report()
        {
            GameManager gm = GameManager.Instance;
            int building = gm.PlayerEnterExit.BuildingDiscoveryData.buildingKey;
            List<NpcProfile> folk = NpcProfileStore.AllInTown(gm.PlayerGPS.CurrentRegionName, gm.PlayerGPS.CurrentLocation.Name);
            List<NpcProfile> due = Due(folk, building);
            var shown = new List<string>();
            int strangers = 0, wrong = 0;
            foreach (StaticNPC n in ActiveGameObjectDatabase.GetActiveStaticNPCs())
            {
                if (n == null || !n.gameObject.activeInHierarchy || n.Data.buildingKey != building)
                    continue;
                NpcProfile p = NpcProfileStore.FindByKey(NpcTarget.KeyOf(n));
                if (p == null)
                {
                    if (NpcTarget.IsQuestNpc(n))
                        continue;
                    strangers++;
                    shown.Add("stranger(" + (n.IsChildNPC ? "child" : "adult") + " " + n.DisplayName + ")");
                    continue;
                }
                shown.Add(p.Name);
                if (!n.IsChildNPC && !NpcTarget.IsQuestNpc(n) && !due.Exists(x => x.Key == p.Key))
                    wrong++;
            }
            foreach (GameObject go in ActiveGameObjectDatabase.GetActiveCivilianMobileObjects())
            {
                MobilePersonNPC m = go != null && go.activeInHierarchy ? go.GetComponent<MobilePersonNPC>() : null;
                NpcProfile p = m != null && NpcPartnerBody.IsBody(m) ? NpcPartnerBody.ProfileOf(m) : null;
                if (p != null)
                    shown.Add(p.Name + "(body " + Mathf.RoundToInt(Vector3.Distance(m.transform.position,
                        gm.PlayerObject.transform.position)) + "m)");
            }
            int missing = 0;
            foreach (NpcProfile p in due)
                if (!shown.Exists(s => s == p.Name || s.StartsWith(p.Name + "(body")))
                    missing++;
            var talk = new StringBuilder();
            if (due.Count > 0)
                NpcHouseholdTalk.Describe(talk, due[0]);
            var sb = new StringBuilder();
            Project site = NpcSiteDoors.SiteOf(building);
            TownSim ts = NpcSimStore.Town(gm.PlayerGPS.CurrentRegionName, gm.PlayerGPS.CurrentLocation.Name);
            bool hall = site != null && site.Kind == NpcWorksPick.Hall && ts != null && ts.Council != null;
            foreach (NpcProfile p in folk)
                if (p != null && (NpcSiteDoors.LivesHere(p, building) || NpcSiteDoors.WorksHere(p, building) ||
                                  (hall && ts.Council.Contains(p.Key))))
                {
                    LifeState l = NpcSimStore.Life(p);
                    sb.Append(p.Name).Append('=').Append(p.Status).Append('/').Append(l.Activity).Append('@').Append(l.Place).Append("; ");
                }
            bool ok = wrong == 0 && missing == 0 && strangers == 0;
            return "visit building=" + building + " hour=" + NpcRoutine.Hour() + " due=" + Names(due) + " shown=" +
                   string.Join(",", shown.ToArray()) + " wrong=" + wrong + " missing=" + missing + " strangers=" + strangers +
                   " household=[" + sb + "] talk=[" + talk.ToString().Replace('\n', ' ') + "] ok=" + ok;
        }

        static string Names(List<NpcProfile> list)
        {
            var names = new List<string>();
            foreach (NpcProfile p in list)
                names.Add(p.Name);
            return names.Count == 0 ? "(none)" : string.Join(",", names.ToArray());
        }

        static string Write(string line)
        {
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "visit_test.txt"), line);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("NPC Minds visit test write: " + ex.Message);
            }
            Debug.Log("NPC Minds " + line);
            return line;
        }
    }
}
