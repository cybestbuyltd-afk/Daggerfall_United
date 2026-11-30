// NPC Minds - what the journal's buttons can really do for an entry: track it, show its place (the travel map, or a
// marker on a person in this town), read its source, start or give up a plan, walk away from a story, open a case.
// A button the game cannot honour stays disabled and says why - nothing is marked, found or done that is not real.
using System;
using System.Collections.Generic;
using System.Text;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace NpcMinds
{
    public class JAction
    {
        public string Label = "", Why = "";
        public bool Enabled = true;
        public Action Do;
    }

    public static class NpcJournalActions
    {
        /// <summary>The buttons for an entry. close = closes the journal; reopen = refreshes it after a change.</summary>
        public static List<JAction> For(JEntry e, NpcJournalWindow w)
        {
            var list = new List<JAction>();
            bool tracked = NpcJournalData.IsTracked(e);
            list.Add(new JAction { Label = tracked ? "\u2691 Stop tracking" : "\u2690 Track task", Enabled = e.Open || tracked,
                Why = "Only open entries can be tracked.", Do = () => { NpcJournalData.ToggleTrack(e); } });
            list.Add(Location(e, w));
            list.Add(new JAction { Label = "View source", Enabled = e.Source.Length > 0, Why = "No source is recorded for this entry.", Do = () => w.ShowSource(e) });
            ActivePlan plan = e.Plan;
            if (plan != null && NpcPlan.All.Contains(plan))
            {
                if (plan.Waiting)
                    list.Add(new JAction { Label = "Start now", Do = () => { NpcPlanQueue.StartNow(plan); w.Reload(); } });
                list.Add(new JAction { Label = "Give up", Do = () => Confirm(w, "Give up this plan?", e.Title, plan.OwnerName + " will remember it.", () => NpcPlan.Abandon(plan)) });
            }
            if (e.Saga != null && !e.Saga.Ended)
                list.Add(new JAction { Label = "Walk away", Do = () => Confirm(w, "Walk away from this story?", e.Title, e.Saga.GiverName + " will remember it.", NpcSaga.Abandon) });
            if (e.Case != null && !e.Case.Closed)
            {
                Mystery m = e.Case;
                list.Add(new JAction { Label = "Open case", Do = () => DaggerfallUI.UIManager.PushWindow(new NpcMysteryWindow(DaggerfallUI.UIManager, w, m)) });
            }
            return list;
        }

        static JAction Location(JEntry e, NpcJournalWindow w)
        {
            var a = new JAction { Label = "Show location" };
            NpcProfile p = string.IsNullOrEmpty(e.PersonKey) ? null : NpcProfileStore.FindByKey(e.PersonKey);
            // Reason: a place in the town the player stands in is shown in that town (a guide marker or the town
            // map), not on the travel map of the whole province - that one is for places elsewhere.
            if (IsHere(e))
            {
                LocalPlace(a, e, p, w);
                return a;
            }
            if (e.MapPlace.Length > 0)
            {
                DaggerfallTravelMapWindow map = DaggerfallUI.Instance.DfTravelMapWindow;
                a.Enabled = map != null && map.CanFindPlace(e.MapRegion, e.MapPlace);
                a.Why = "The travel map does not show " + e.MapPlace + " yet - it has not been discovered.";
                string region = e.MapRegion, place = e.MapPlace;
                a.Do = () => OpenMap(w, region, place);
                return a;
            }
            if (p == null)
            {
                a.Enabled = false;
                a.Why = "No known place to show for this entry.";
                return a;
            }
            a.Label = "Mark " + NpcJournalText.First(p.Name);
            a.Why = WhyNotMark(p);
            a.Enabled = a.Why.Length == 0;
            a.Do = () =>
            {
                NpcJobs.MarkPerson(p, GameManager.Instance.PlayerGPS);
                NpcHud.Say(p.Name + " is marked.", 2f);
                w.CloseWindow();
            };
            return a;
        }

        /// <summary>True when the entry's town is the town the player is in now.</summary>
        static bool IsHere(JEntry e)
        {
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            return e.MapPlace.Length > 0 && gps.CurrentLocation.Loaded &&
                   e.MapPlace == gps.CurrentLocation.Name && e.MapRegion == gps.CurrentRegionName;
        }

        /// <summary>
        /// A place in this town: the building gets a guide marker; else the person is marked in the streets; else the
        /// town map opens (outdoors - indoors the game only has the map of the building).
        /// </summary>
        static void LocalPlace(JAction a, JEntry e, NpcProfile p, NpcJournalWindow w)
        {
            string town = e.MapPlace;
            if (e.BuildingKey != 0)
            {
                int key = e.BuildingKey;
                string name = e.BuildingName.Length > 0 ? e.BuildingName : e.Title;
                a.Label = "Guide me there";
                a.Do = () =>
                {
                    NpcWaypoint.Set(key, name);
                    NpcHud.Say(name + " is marked - follow the marker.", 3f);
                    // #region agent log
                    NpcHandover.Dbg("M3", "show location here", "{\"how\":\"building\",\"key\":" + key + ",\"name\":" + NpcHandover.Q(name) + ",\"town\":" + NpcHandover.Q(town) + "}");
                    // #endregion
                    w.CloseWindow();
                };
                return;
            }
            if (e.SiteX != 0 || e.SiteY != 0)
            {
                int x = e.SiteX, y = e.SiteY;
                string name = e.BuildingName.Length > 0 ? e.BuildingName : e.Title;
                a.Label = "Guide me there";
                a.Enabled = !GameManager.Instance.PlayerEnterExit.IsPlayerInside;
                a.Why = "Go outside - the way to " + name + " is shown in the streets.";
                a.Do = () =>
                {
                    NpcWaypoint.SetSite(x, y, name);
                    NpcHud.Say(name + " is marked - follow the marker.", 3f);
                    // #region agent log
                    NpcHandover.Dbg("M3", "show location here", "{\"how\":\"site\",\"x\":" + x + ",\"y\":" + y + ",\"name\":" + NpcHandover.Q(name) + ",\"town\":" + NpcHandover.Q(town) + "}");
                    // #endregion
                    w.CloseWindow();
                };
                return;
            }
            if (p != null && p.Town == town && WhyNotMark(p).Length == 0)
            {
                a.Label = "Mark " + NpcJournalText.First(p.Name);
                a.Do = () =>
                {
                    NpcJobs.MarkPerson(p, GameManager.Instance.PlayerGPS);
                    NpcHud.Say(p.Name + " is marked.", 2f);
                    // #region agent log
                    NpcHandover.Dbg("M3", "show location here", "{\"how\":\"person\",\"name\":" + NpcHandover.Q(p.Name) + ",\"town\":" + NpcHandover.Q(town) + "}");
                    // #endregion
                    w.CloseWindow();
                };
                return;
            }
            a.Label = "Show on town map";
            a.Enabled = !GameManager.Instance.PlayerEnterExit.IsPlayerInside;
            a.Why = "You are in " + town + " - go outside to see the town map.";
            a.Do = () =>
            {
                // #region agent log
                NpcHandover.Dbg("M3", "show location here", "{\"how\":\"town map\",\"town\":" + NpcHandover.Q(town) + "}");
                // #endregion
                w.CloseWindow();
                DaggerfallUI.PostMessage(DaggerfallUIMessages.dfuiOpenAutomap);
            };
        }

        /// <summary>"" when the person can be marked in the streets now, else why not.</summary>
        public static string WhyNotMark(NpcProfile g)
        {
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            if (g.Status == "dead" || g.Status == "away" || g.Status == "jailed" || g.Status == "exiled")
                return g.Name + " cannot be found now (" + g.Status + ").";
            if (!gps.CurrentLocation.Loaded || g.Town != gps.CurrentLocation.Name || g.Region != gps.CurrentRegionName)
                return g.Name + " is in " + g.Town + ". Travel there first.";
            if (GameManager.Instance.PlayerEnterExit.IsPlayerInside)
                return "Go outside - " + g.Name + " is marked when you are in the streets.";
            return "";
        }

        /// <summary>Opens the travel map on a real place, the way the game's own journal does for quest places.</summary>
        static void OpenMap(NpcJournalWindow w, string region, string name)
        {
            DFLocation loc;
            if (!DaggerfallUnity.Instance.ContentReader.GetLocation(region, name, out loc))
            {
                NpcHud.Say("The map does not know " + name + ".", 3f);
                return;
            }
            var place = new Place(null);
            place.SiteDetails = new SiteDetails { regionName = region, regionIndex = loc.RegionIndex, mapId = (int)loc.MapTableData.MapId, locationName = name };
            w.CloseWindow();
            DaggerfallUI.Instance.DfTravelMapWindow.GotoPlace(place);
            pendingPlace = place;
            pendingFrames = 0;
            DaggerfallUI.PostMessage(DaggerfallUIMessages.dfuiOpenTravelMapWindow);
            // #region agent log
            DbgMapWanted = DaggerfallUI.Instance.DfTravelMapWindow;
            DbgMapFrames = 0;
            NpcHandover.Dbg("M1", "map goto set", "{\"type\":" + NpcHandover.Q(DbgMapWanted.GetType().Name) + ",\"hash\":" + DbgMapWanted.GetHashCode() + ",\"goto\":" + NpcHandover.Q(DbgGoto(DbgMapWanted)) + "}");
            // #endregion
        }

        static Place pendingPlace;
        static int pendingFrames;

        /// <summary>
        /// Hands the wanted place to the travel map that actually opened. Reason: a travel-map mod (Travel Options) pushes
        /// its own map window, not DaggerfallUI's DfTravelMapWindow, so the place set there was never seen.
        /// </summary>
        public static void Tick()
        {
            if (pendingPlace == null)
                return;
            DaggerfallTravelMapWindow top = DaggerfallUI.UIManager.TopWindow as DaggerfallTravelMapWindow;
            if (top != null)
            {
                top.GotoPlace(pendingPlace);
                // #region agent log
                NpcHandover.Dbg("M2", "map goto handed to open map", "{\"type\":" + NpcHandover.Q(top.GetType().Name) + ",\"hash\":" + top.GetHashCode() + ",\"frames\":" + pendingFrames + "}");
                // #endregion
                pendingPlace = null;
            }
            else if (++pendingFrames > 60)
                pendingPlace = null;        // the map never opened (indoors, enemies near): drop the request
        }

        // #region agent log
        public static DaggerfallTravelMapWindow DbgMapWanted;
        public static int DbgMapFrames;
        public static string DbgGoto(object map)
        {
            var f = typeof(DaggerfallTravelMapWindow).GetField("gotoPlace", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            object v = f == null || map == null ? null : f.GetValue(map);
            return f == null ? "no field" : v == null ? "null" : "set";
        }
        public static void DbgMapTick()
        {
            if (DbgMapWanted == null || ++DbgMapFrames > 3)
                return;
            object top = DaggerfallUI.UIManager.TopWindow;
            NpcHandover.Dbg("M1", "map frame", "{\"frame\":" + DbgMapFrames + ",\"top\":" + NpcHandover.Q(top == null ? "null" : top.GetType().Name) + ",\"same\":" + (ReferenceEquals(top, DbgMapWanted) ? "true" : "false") +
                ",\"topHash\":" + (top == null ? 0 : top.GetHashCode()) + ",\"gotoOnWanted\":" + NpcHandover.Q(DbgGoto(DbgMapWanted)) + ",\"gotoOnTop\":" + NpcHandover.Q(top is DaggerfallTravelMapWindow ? DbgGoto(top) : "n/a") + "}");
        }
        // #endregion

        static void Confirm(NpcJournalWindow w, string question, string title, string note, Action yes)
        {
            var box = new DaggerfallMessageBox(DaggerfallUI.UIManager, w, true);
            box.SetText(new[] { question, title, "", note });
            box.AddButton(DaggerfallMessageBox.MessageBoxButtons.Yes);
            box.AddButton(DaggerfallMessageBox.MessageBoxButtons.No, true);
            box.OnButtonClick += (sender, button) =>
            {
                sender.CloseWindow();
                if (button != DaggerfallMessageBox.MessageBoxButtons.Yes)
                    return;
                yes();
                w.Reload();
            };
            box.Show();
        }

        /// <summary>The record behind an entry, as stored: who it came from, how sure, when, and every line.</summary>
        public static string Source(JEntry e)
        {
            var sb = new StringBuilder();
            sb.Append("Comes from: ").Append(e.Source).Append("\n");
            if (e.Confirm.Length > 0)
                sb.Append("How sure: ").Append(e.Confirm).Append("\n");
            if (e.Received >= 0)
                sb.Append("Received: ").Append(NpcJournalText.When(e.Received)).Append("\n");
            if (e.EventDay >= 0 && e.EventDay != e.Received)
                sb.Append("Happened: ").Append(NpcJournalText.When(e.EventDay)).Append("\n");
            if (e.Description.Length > 0)
                sb.Append("\n").Append(e.Description).Append("\n");
            if (e.Updates.Count > 0)
            {
                sb.Append("\nAs recorded:\n");
                foreach (JUpdate u in e.Updates)
                    sb.Append(u.Day >= 0 ? NpcTownJournal.Date(u.Day, false) + ": " : "- ").Append(u.Text).Append("\n");
            }
            return sb.ToString().TrimEnd();
        }
    }
}
