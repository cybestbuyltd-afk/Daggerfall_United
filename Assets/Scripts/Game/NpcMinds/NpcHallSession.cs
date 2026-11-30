// NPC Minds - keep-improve-68: when the town hall stands, the council sits there every day from 07:00 to 18:00.
// Citizens (and the player) may file real proposals; during the sitting the council votes and the ruling is written
// into town law history - never claimed without a motion and a Decide.
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcHallSession
    {
        public const string Citizen = "citizen";
        public const int OpenHour = 7, CloseHour = 18;
        const int MaxOpenCitizen = 2;

        public static bool HasHall(TownSim ts)
        {
            return ts != null && ts.Projects != null &&
                   ts.Projects.Exists(x => x != null && x.Kind == NpcWorksPick.Hall && x.Status == "done");
        }

        public static bool InSession(int hour)
        {
            return hour >= OpenHour && hour < CloseHour;
        }

        public static bool OpenNow(TownSim ts)
        {
            return HasHall(ts) && InSession(NpcRoutine.Hour());
        }

        public static string HallName(TownSim ts)
        {
            if (ts == null || ts.Projects == null)
                return "the town hall";
            Project h = ts.Projects.Find(x => x != null && x.Kind == NpcWorksPick.Hall && x.Status == "done");
            return h != null && !string.IsNullOrEmpty(h.Name) ? h.Name : "the town hall";
        }

        /// <summary>Once per town hour: travel / sit / break / leave; hear citizens; rule while open.</summary>
        public static void TickTown(TownState t, TownSim ts, List<NpcProfile> folk, int hour)
        {
            if (t == null || ts == null || folk == null || !HasHall(ts))
                return;
            if (!InSession(hour))
            {
                // Reason: OT-C2 - after 18:00 councillors leave the hall (not frozen overnight).
                DismissCouncil(ts, folk);
                return;
            }
            // Reason: OT-C1 - keep doors/map/reception live while the hall sits.
            NpcHallPlace.EnsureEnterable(ts);
            SeatCouncil(ts, folk, hour);
            // Reason: F-hall-remote - reception must follow the simulated hour, not the player's clock.
            NpcHallPlace.SeatReception(ts, folk, hour);
            var rng = new System.Random(unchecked(NpcWorldStore.Today() * 37 + hour * 17 + t.Town.GetHashCode()));
            MaybeCitizen(t, ts, folk, rng);
            RuleCitizens(t, ts, hour, rng);
        }

        /// <summary>Seat the council for the current hour when the player walks into the hall.</summary>
        public static void Present(TownSim ts, List<NpcProfile> folk)
        {
            if (!OpenNow(ts) || folk == null)
                return;
            NpcHallPlace.EnsureEnterable(ts);
            SeatCouncil(ts, folk, NpcRoutine.Hour());
            NpcHallPlace.SeatReception(ts, folk);
        }

        /// <summary>OT-C2: hour phases — travel, sit/receive, midday break, wrap-up; absent councillors skipped.</summary>
        static void SeatCouncil(TownSim ts, List<NpcProfile> folk, int hour)
        {
            string hall = HallName(ts);
            Project h = NpcHallPlace.Hall(ts);
            foreach (string key in ts.Council)
            {
                // Reason: OT-E3 - seated player only appears in the chamber after Attend today.
                if (NpcPlayerCouncil.IsPlayerKey(key) && !NpcPlayerSeat.IsAttending(ts))
                {
                    NpcPlayerSeat.NoteAbsence(NpcWorldStore.Town(ts.Region, ts.Town), ts);
                    continue;
                }
                NpcProfile c = NpcPlayerSeat.ResolveCouncillor(NpcWorldStore.Town(ts.Region, ts.Town), ts, key);
                // Reason: OT-C2 - do not silently treat absent councillors as present in the chamber.
                if (c == null || !SocietySim.CanAct(c))
                    continue;
                LifeState l = NpcSimStore.Life(c);
                if (hour == OpenHour)
                {
                    l.Activity = NpcRoutine.Work;
                    l.Place = "on the way to " + hall;
                    NpcEconomy.Doing(l, "walking to " + hall, "council opens at " + OpenHour);
                    continue;
                }
                // Reason: noon is still inside the hall; only the walk-in and the walk-out clear the seat.
                if (h != null && h.TemplateKey != 0 && hour > OpenHour && hour < CloseHour - 1)
                {
                    c.WorkKey = h.TemplateKey;
                    c.WorkName = h.Name;
                }
                if (hour == 12)
                {
                    l.Activity = "eating";
                    l.Place = hall + " courtyard";
                    NpcEconomy.Doing(l, "taking a midday break from council", "councillors rest at noon");
                    continue;
                }
                if (hour >= CloseHour - 1)
                {
                    l.Activity = NpcRoutine.Work;
                    l.Place = "leaving " + hall;
                    NpcEconomy.Doing(l, "closing the day's council session", "council ends at " + CloseHour);
                    if (h != null && c.WorkKey == h.TemplateKey)
                    { c.WorkKey = 0; if (c.WorkName == h.Name) c.WorkName = ""; }
                    continue;
                }
                l.Activity = NpcRoutine.Work;
                l.Place = hall;
                string doing = hour < 12 ? "receiving citizens at " + hall :
                               hour < 15 ? "reviewing proposals at " + hall : "voting in council at " + hall;
                NpcEconomy.Doing(l, doing, "the council meets from " + OpenHour + " to " + CloseHour);
            }
        }

        static void DismissCouncil(TownSim ts, List<NpcProfile> folk)
        {
            Project h = NpcHallPlace.Hall(ts);
            string hall = HallName(ts);
            foreach (string key in ts.Council)
            {
                NpcProfile c = NpcProfileStore.FindByKey(key);
                if (c == null)
                    continue;
                if (h != null && c.WorkKey == h.TemplateKey)
                {
                    c.WorkKey = 0;
                    if (c.WorkName == h.Name)
                        c.WorkName = "";
                }
                LifeState l = NpcSimStore.Life(c);
                if (l.Place != null && (l.Place == hall || l.Place.IndexOf(hall) >= 0))
                {
                    l.Place = string.IsNullOrEmpty(c.HomeName) ? "home" : c.HomeName;
                    l.Activity = "home";
                    NpcEconomy.Doing(l, "at home after council", "the hall closed at " + CloseHour);
                }
            }
        }

        static int OpenCitizenCount(TownSim ts)
        {
            int n = 0;
            foreach (CouncilMotion m in ts.Motions)
                if (m != null && m.Kind == Citizen && NpcPetition.Pending(m))
                    n++;
            return n;
        }

        static void MaybeCitizen(TownState t, TownSim ts, List<NpcProfile> folk, System.Random rng)
        {
            if (OpenCitizenCount(ts) >= MaxOpenCitizen || rng.Next(4) != 0)
                return;
            NpcProfile who = null;
            foreach (NpcProfile p in folk)
            {
                if (p == null || !SocietySim.CanAct(p) || ts.Council.Contains(p.Key))
                    continue;
                if (rng.Next(3) == 0)
                {
                    who = p;
                    break;
                }
            }
            if (who == null)
                return;
            string text, why;
            int cost;
            if (!PickNeed(t, ts, who, out text, out why, out cost))
                return;
            File(ts, who, text, why, cost, NpcWorldStore.Today());
            NpcWorldStore.AddEvent(t, who.Name + " went to " + HallName(ts) + " and proposed: " + text + ".");
            NpcProfileStore.AddMemory(who, "I proposed to the council at " + HallName(ts) + ": " + text + ".");
        }

        static bool PickNeed(TownState t, TownSim ts, NpcProfile who, out string text, out string why, out int cost)
        {
            text = why = "";
            cost = 0;
            if (NpcTownRoads.NeedsRoad(t.Region, t.Town, ts))
            {
                text = "Pave a road to the dirt plots where new buildings stand";
                why = "buildings stand on dirt without a paved way";
                cost = 220;
                return true;
            }
            if (NpcMaintain.Condition(ts, NpcMaintain.Well) < 40)
            {
                text = "Repair the town well before it fails";
                why = "the well is failing";
                cost = 50;
                return true;
            }
            if (NpcSimStore.Life(who).Hunger >= 60)
            {
                text = "Open the granary or buy food for the hungry";
                why = who.Name + " is going hungry";
                cost = 30;
                return true;
            }
            if (NpcProperty.RoadBlocked(ts))
            {
                text = "Clear the road so the wagons can reach " + t.Town;
                why = NpcProperty.BlockText(ts);
                cost = 0;
                return true;
            }
            // Reason: still a real ask - more watch when streets have blood.
            if (NpcStreetViolence.KillingsLately(t.Region, t.Town) > 0)
            {
                text = "Pay for more of the watch for a month";
                why = "there was killing in the streets";
                cost = 60;
                return true;
            }
            return false;
        }

        /// <summary>Citizen or player files a hall proposal - OT-C3 persistent petition with status history.</summary>
        public static void File(TownSim ts, NpcProfile who, string text, string why, int cost, int day)
        {
            if (ts == null || who == null || string.IsNullOrEmpty(text))
                return;
            NpcPetition.File(ts, who, text, why, cost, day);
        }

        static void RuleCitizens(TownState t, TownSim ts, int hour, System.Random rng)
        {
            // Reason: F-hall-remote - offscreen SocietyDay passes the sitting hour; live Hour() froze remotes at night.
            NpcPetition.TickHall(t, ts, hour, rng);
        }

        /// <summary>Chord: hall present, file + rule one citizen proposal, law line written.</summary>
        public static string TestHall(TownState t, TownSim ts, List<NpcProfile> folk)
        {
            if (t == null || ts == null)
                return "hall ok=False";
            bool hall = HasHall(ts);
            string name = HallName(ts);
            NpcProfile who = null;
            if (folk != null)
                foreach (NpcProfile p in folk)
                    if (p != null && SocietySim.CanAct(p) && !ts.Council.Contains(p.Key))
                    { who = p; break; }
            bool filed = false, ruled = false;
            if (hall && who != null)
            {
                CouncilMotion m = NpcPetition.File(ts, who, "Test: mend the dirt path by the new houses",
                                                   "dirt plots need a paved way", 0, NpcWorldStore.Today());
                filed = m != null;
                if (m != null)
                {
                    m.Status = NpcPetition.Heard;
                    NpcPetition.Note(m, NpcWorldStore.Today(), "Heard before the council");
                    NpcPetition.Rule(t, ts, m, new System.Random(7));
                    // Reason: Execute marks passed citizen motions "done" after the vote.
                    ruled = m.Status == "passed" || m.Status == "failed" || m.Status == "saving" || m.Status == "done";
                }
            }
            bool law = ts.History != null && ts.History.Exists(h => h != null && h.Contains("|law|") && h.Contains("dirt path"));
            // Reason: OT-C2 - verify phase seating on a CanAct councillor (away seats stay empty, no false vote).
            string act = "";
            if (hall && folk != null)
            {
                NpcProfile seat = null;
                foreach (string key in ts.Council)
                {
                    NpcProfile c0 = NpcProfileStore.FindByKey(key);
                    if (c0 != null && SocietySim.CanAct(c0))
                    { seat = c0; break; }
                }
                if (seat == null)
                    foreach (NpcProfile p in folk)
                        if (p != null && SocietySim.CanAct(p) && p.Occupation != "child")
                        { seat = p; break; }
                if (seat != null)
                {
                    // Temporarily treat as council for the seat phase check only.
                    bool borrowed = !ts.Council.Contains(seat.Key);
                    if (borrowed)
                        ts.Council.Add(seat.Key);
                    SeatCouncil(ts, folk, 10);
                    LifeState l0 = NpcSimStore.Life(seat);
                    act = l0 != null ? ((l0.Doing ?? "") + " " + (l0.Place ?? "")) : "";
                    if (borrowed)
                        ts.Council.Remove(seat.Key);
                }
            }
            bool live = act.IndexOf("council") >= 0 || act.IndexOf("receiving") >= 0 || act.IndexOf("walking to") >= 0 ||
                        act.IndexOf("break") >= 0 || act.IndexOf("closing") >= 0 || act.IndexOf("after council") >= 0 ||
                        act.IndexOf("town hall") >= 0;
            bool ok = hall && filed && ruled && law && live;
            string result = "hall have=" + hall + " name=" + name + " open=" + OpenNow(ts) +
                            " filed=" + filed + " ruled=" + ruled + " law=" + law + " live=" + live + " ok=" + ok;
            try
            {
                string dir = Application.persistentDataPath + "/NpcMinds";
                if (!System.IO.Directory.Exists(dir))
                    System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(dir + "/hall_day_test.txt", result);
            }
            catch { }
            return result;
        }
    }
}
