// NPC Minds - guide markers for the places you were pointed to or have to go for a plan: a floating marker over each
// door when it is in view, an arrow line at the top of the screen when it is not, with the distance. Several can be
// active at once (one per plan or direction); each goes away when you get there.
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using FullSerializer;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static class NpcWaypoint
    {
        const float ArriveMetres = 6f, RefreshSeconds = 1f;
        const int MaxMarks = 4;

        const float FoundMetres = 3f;

        class Mark
        {
            public Transform Person;     // a walker followed as they move (Key is 0 then)
            public int Key;
            public string Name = "";
            public string Town = "";
            public bool HasDoor;
            public Vector3 Door;
            public bool Sticky;          // stays after arriving (a job giver, until the job ends)
            public bool Site;            // a plot of town works (SiteX / SiteY in world units), not a door or a walker
            public int SiteX, SiteY;
            public bool Announced;
        }

        /// <summary>The oldest ordinary mark gives way first, so a job giver's mark is never pushed out.</summary>
        static void Trim()
        {
            while (marks.Count > MaxMarks)
            {
                int i = marks.FindIndex(x => !x.Sticky);
                marks.RemoveAt(i >= 0 ? i : 0);
            }
        }

        public static bool Has(string person)
        {
            return !string.IsNullOrEmpty(person) && marks.Exists(x => x.Name == person || x.Name.StartsWith(person + " ("));
        }

        static readonly List<Mark> marks = new List<Mark>();
        static float nextRefresh;
        static GUIStyle style;

        public static bool Active { get { return marks.Count > 0; } }

        /// <summary>First active building mark key, or 0. Test warp F8 falls back to this.</summary>
        public static int FirstBuildingKey()
        {
            for (int i = 0; i < marks.Count; i++)
                if (marks[i].Key != 0)
                    return marks[i].Key;
            return 0;
        }

        /// <summary>Marks a building of the current town on the map and guides the player to it (alongside other marks).</summary>
        public static void Set(int key, string name, bool sticky = false)
        {
            if (key == 0)
                return;
            // #region agent log
            if (marks.Find(x => x.Key == key) == null)
                NpcHandover.Dbg("H23", "mark set (building)", "{\"name\":" + NpcHandover.Q(name) + ",\"key\":" + key + ",\"sticky\":" + NpcHandover.B(sticky) + ",\"trace\":" + NpcHandover.Q(new System.Diagnostics.StackTrace(1, false).GetFrame(0).GetMethod().DeclaringType.Name + "." + new System.Diagnostics.StackTrace(1, false).GetFrame(0).GetMethod().Name) + "}");
            // #endregion
            GameManager.Instance.PlayerGPS.DiscoverBuilding(key);
            Mark m = marks.Find(x => x.Key == key);
            if (m == null)
            {
                m = new Mark { Key = key };
                marks.Add(m);
                // Reason: the oldest mark gives way, so the newest directions always show.
                Trim();
            }
            if (sticky)
                m.Sticky = true;
            if (m.Sticky && !sticky)
                return;
            m.Name = string.IsNullOrEmpty(name) ? "the place" : name;
            m.Town = GameManager.Instance.PlayerGPS.CurrentLocation.Name;
            m.HasDoor = false;
            nextRefresh = 0f;
            // Reason: a person marked at a building is no longer also marked walking the street.
            marks.RemoveAll(x => x.Person != null && m.Name.StartsWith(x.Name + " ("));
        }

        /// <summary>The building this person was marked at, or 0 when they are not marked at a building.</summary>
        public static int KeyFor(string person)
        {
            if (string.IsNullOrEmpty(person))
                return 0;
            Mark m = marks.Find(x => x.Name == person || (x.Name != null && x.Name.StartsWith(person + " (")));
            return m != null ? m.Key : 0;
        }

        /// <summary>Drops every mark for this person (labels "Name" or "Name (Place)").</summary>
        public static void Forget(string person)
        {
            if (string.IsNullOrEmpty(person))
                return;
            marks.RemoveAll(x => x.Name == person || x.Name.StartsWith(person + " ("));
        }

        /// <summary>Marks a person on the street; the marker follows them as they walk.</summary>
        public static void SetPerson(Transform person, string name, bool sticky = false)
        {
            if (person == null)
                return;
            // #region agent log
            if (!marks.Exists(x => x.Person == person))
                NpcHandover.Dbg("H23", "mark set (person)", "{\"name\":" + NpcHandover.Q(name) + ",\"trace\":" + NpcHandover.Q(new System.Diagnostics.StackTrace(1, false).GetFrame(0).GetMethod().DeclaringType.Name + "." + new System.Diagnostics.StackTrace(1, false).GetFrame(0).GetMethod().Name) + "}");
            // #endregion
            sticky |= marks.Exists(x => x.Person == person && x.Sticky);
            marks.RemoveAll(x => x.Person == person);
            marks.Add(new Mark { Person = person, Name = name, Town = GameManager.Instance.PlayerGPS.CurrentLocation.Name, HasDoor = true, Door = person.position, Sticky = sticky });
            Trim();
        }

        /// <summary>Marks a plot of the town's works (a house, shop or monument being built) by its world position.</summary>
        public static void SetSite(int x, int y, string name)
        {
            if (x == 0 && y == 0)
                return;
            marks.RemoveAll(m => m.Site && m.SiteX == x && m.SiteY == y);
            marks.Add(new Mark { Site = true, SiteX = x, SiteY = y, Name = string.IsNullOrEmpty(name) ? "the works" : name, Town = GameManager.Instance.PlayerGPS.CurrentLocation.Name });
            Trim();
        }

        /// <summary>Where a plot is in the scene now (the world shifts as the player walks, so it is asked again each time).</summary>
        static bool SitePosition(Mark m, out Vector3 pos)
        {
            pos = Vector3.zero;
            DaggerfallLocation loc = GameManager.Instance.StreamingWorld.CurrentPlayerLocationObject;
            CityNavigation nav = loc != null ? loc.GetComponent<CityNavigation>() : null;
            if (nav == null)
                return false;
            pos = nav.WorldToScenePosition(new DaggerfallConnect.Utility.DFPosition(m.SiteX, m.SiteY), true);
            return true;
        }

        public static void Clear()
        {
            marks.Clear();
        }

        /// <summary>Ends a guide once the player is at its door, inside the place, or has left the town.</summary>
        public static void Tick()
        {
            if (marks.Count == 0)
                return;
            GameManager gm = GameManager.Instance;
            string here = gm.PlayerGPS.CurrentLocation.Loaded ? gm.PlayerGPS.CurrentLocation.Name : "";
            marks.RemoveAll(m => m.Town != here);
            PlayerEnterExit pee = gm.PlayerEnterExit;
            if (pee.IsPlayerInsideBuilding)
            {
                Reached(pee.BuildingDiscoveryData.buildingKey);
                return;
            }
            if (pee.IsPlayerInside || marks.Count == 0)
                return;
            Vector3 player = gm.PlayerObject.transform.position;
            foreach (Mark m in marks.ToArray())
            {
                if (m.Site)
                {
                    m.HasDoor = SitePosition(m, out m.Door);
                    if (m.HasDoor && Flat(m.Door - player).magnitude <= ArriveMetres * 2f)
                    {
                        NpcHud.Say("You have reached " + m.Name + ".");
                        marks.Remove(m);
                    }
                    continue;
                }
                if (m.Key != 0)
                    continue;
                // Reason: a walker can be hidden or removed by the game (end of day, town reload); the mark goes with them.
                if (m.Person == null || !m.Person.gameObject.activeInHierarchy)
                {
                    // Reason: a job giver's mark is put back at their house by NpcJobs, so no "lost" message.
                    if (!m.Sticky)
                        NpcHud.Say("You lost sight of " + m.Name + ".");
                    marks.Remove(m);
                    continue;
                }
                m.Door = m.Person.position;
                if (Flat(m.Door - player).magnitude <= FoundMetres)
                {
                    if (!m.Announced)
                        NpcHud.Say("You found " + m.Name + ".");
                    if (m.Sticky)
                        m.Announced = true;
                    else
                        marks.Remove(m);
                }
            }
            // Reason: the world shifts under the player as they walk (floating origin), so the doors are looked up again.
            if (Time.realtimeSinceStartup >= nextRefresh)
            {
                nextRefresh = Time.realtimeSinceStartup + RefreshSeconds;
                foreach (Mark m in marks)
                    if (m.Key != 0)
                        m.HasDoor = FindDoor(m.Key, player, out m.Door);
            }
            foreach (Mark m in marks.ToArray())
                if (m.Key != 0 && m.HasDoor && Flat(m.Door - player).magnitude <= ArriveMetres)
                    Reached(m.Key);
        }

        static void Reached(int key)
        {
            Mark m = key != 0 ? marks.Find(x => x.Key == key) : null;
            if (m == null)
                return;
            // #region agent log
            if (!m.Announced)
                NpcHandover.Dbg("H20", "waypoint reached", "{\"name\":" + NpcHandover.Q(m.Name) + ",\"key\":" + key + ",\"sticky\":" + NpcHandover.B(m.Sticky) + ",\"announced\":" + NpcHandover.B(m.Announced) + "}");
            // #endregion
            if (!m.Announced)
                NpcHud.Say("You have reached " + m.Name + ".");
            if (m.Sticky)
                m.Announced = true;
            else
                marks.Remove(m);
        }

        public static bool FindDoor(int key, Vector3 from, out Vector3 best)
        {
            best = Vector3.zero;
            DaggerfallLocation loc = GameManager.Instance.StreamingWorld.CurrentPlayerLocationObject;
            if (loc == null)
                return false;
            bool found = false;
            float bestDist = float.MaxValue;
            foreach (DaggerfallStaticDoors collection in loc.StaticDoorCollections)
            {
                if (collection == null || collection.Doors == null)
                    continue;
                Transform t = collection.transform;
                foreach (StaticDoor d in collection.Doors)
                {
                    if (d.buildingKey != key || d.doorType != DoorTypes.Building)
                        continue;
                    // Reason: doors read straight from a collection have no owner position (GetDoorPosition would place
                    // them around the world origin, far outside town); the collection's own transform places them.
                    Vector3 pos = t.rotation * d.buildingMatrix.MultiplyPoint3x4(d.centre) + t.position;
                    float dist = (pos - from).sqrMagnitude;
                    if (dist < bestDist)
                    {
                        bestDist = dist;
                        best = pos;
                        found = true;
                    }
                }
            }
            return found;
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }

        /// <summary>Draws the markers. Called from OnGUI, only while the HUD is the top window.</summary>
        public static void Draw()
        {
            if (marks.Count == 0 || Event.current.type != EventType.Repaint)
                return;
            GameManager gm = GameManager.Instance;
            if (gm.PlayerEnterExit.IsPlayerInside || gm.StateManager.CurrentState != StateManager.StateTypes.Game)
                return;
            var top = DaggerfallUI.UIManager.TopWindow;
            if (top != null && !(top is DaggerfallWorkshop.Game.UserInterfaceWindows.DaggerfallHUD))
                return;
            Camera cam = gm.MainCamera;
            if (cam == null)
                return;
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label);
                style.alignment = TextAnchor.MiddleCenter;
                style.fontStyle = FontStyle.Bold;
                style.normal.textColor = new Color(1f, 0.85f, 0.35f);
            }
            style.fontSize = Mathf.Max(14, Screen.height / 40);

            Vector3 player = gm.PlayerObject.transform.position;
            float w = Screen.width * 0.4f, h = style.fontSize * 2.6f;
            int edgeRow = 0;
            foreach (Mark m in marks)
            {
                if (!m.HasDoor)
                    continue;
                int metres = Mathf.RoundToInt(Flat(m.Door - player).magnitude);
                Vector3 screen = cam.WorldToScreenPoint(m.Door + Vector3.up * 2.5f);
                string label = m.Name + "  " + metres + " m";
                if (screen.z > 0f && screen.x > 0f && screen.x < Screen.width && screen.y > 0f && screen.y < Screen.height)
                {
                    float y = Screen.height - screen.y;
                    Shadowed(new Rect(screen.x - w / 2f, y - h, w, h), "v\n" + label);
                    continue;
                }
                float angle = Vector3.SignedAngle(Flat(cam.transform.forward), Flat(m.Door - player), Vector3.up);
                string text;
                if (angle < -135f || angle > 135f)
                    text = label + "  (behind you)";
                else if (angle < 0f)
                    text = "<<<  " + label;
                else
                    text = label + "  >>>";
                // Reason: each place off screen gets its own line, so one never hides another.
                Shadowed(new Rect((Screen.width - w) / 2f, Screen.height * 0.12f + edgeRow * style.fontSize * 1.4f, w, h), text);
                edgeRow++;
            }
        }

        static void Shadowed(Rect r, string text)
        {
            Color c = style.normal.textColor;
            style.normal.textColor = Color.black;
            GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), text, style);
            style.normal.textColor = c;
            GUI.Label(r, text, style);
        }
    }
}
