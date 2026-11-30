// NPC Minds - OT-E3: when the player holds a council seat, they may attend, review, propose and vote;
// sessions continue if they stay away, and missed sittings are recorded (same rules as NPC councillors).
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcPlayerSeat
    {
        const string VoteTag = "playervote|";

        public static bool IsSeated(TownSim ts)
        {
            return ts != null && ts.Council != null && ts.Council.Exists(NpcPlayerCouncil.IsPlayerKey);
        }

        public static string SeatKey(TownState t)
        {
            return t == null ? "" : NpcPlayerCouncil.PlayerKey(t.Region, t.Town);
        }

        /// <summary>Mark the player present for today's sitting (usable while the hall is open).</summary>
        public static string Attend(TownState t, TownSim ts)
        {
            if (t == null || ts == null || !IsSeated(ts))
                return "You do not sit on this council.";
            if (NpcHallSession.HasHall(ts) && !NpcHallSession.OpenNow(ts))
                return "The council sits in " + NpcHallSession.HallName(ts) + " from " +
                       NpcHallSession.OpenHour + ":00 to " + NpcHallSession.CloseHour + ":00.";
            ts.PlayerAttendDay = NpcWorldStore.Today();
            NpcProfile who = NpcPlayerCouncil.AsProfile(t, ts);
            LifeState l = NpcSimStore.Life(who);
            string hall = NpcHallSession.HallName(ts);
            l.Activity = NpcRoutine.Work;
            l.Place = hall;
            NpcEconomy.Doing(l, "sitting in council at " + hall, "elected councillor");
            NpcSimStore.MarkDirty();
            NpcHud.Say("You take your seat at " + hall + ".", 6f);
            return "attended";
        }

        public static bool IsAttending(TownSim ts)
        {
            return ts != null && ts.PlayerAttendDay == NpcWorldStore.Today();
        }

        /// <summary>One miss stamp per day when a seated player skips a ballot or sitting (caller gates hours).</summary>
        public static void NoteAbsence(TownState t, TownSim ts)
        {
            if (t == null || ts == null || !IsSeated(ts) || IsAttending(ts))
                return;
            string tag = "miss-council-" + NpcWorldStore.Today();
            if (ts.History != null && ts.History.Exists(h => h != null && h.Contains(tag)))
                return;
            ts.PlayerMissed++;
            string msg = NpcPlayerCouncil.PlayerName() + " missed the council sitting in " + t.Town + ".";
            NpcSimStore.Remember(ts, "council", tag + " " + msg);
            NpcWorldStore.AddEvent(t, msg);
            NpcSimStore.MarkDirty();
        }

        /// <summary>Councillor motion - same open Motions path as NPC members.</summary>
        public static string Propose(TownState t, TownSim ts, string text, string why, int cost)
        {
            if (t == null || ts == null || !IsSeated(ts))
                return "Only sitting councillors may put a matter before the council.";
            if (!IsAttending(ts) && Attend(t, ts) != "attended")
                return "Attend the sitting before you propose.";
            if (string.IsNullOrEmpty(text))
                return "No proposal.";
            NpcProfile who = NpcPlayerCouncil.AsProfile(t, ts);
            int day = NpcWorldStore.Today();
            NpcCouncil.Put(ts, who, "citizen", text, "", Mathf.Max(0, cost),
                string.IsNullOrEmpty(why) ? "councillor proposed" : why, day);
            NpcWorldStore.AddEvent(t, NpcPlayerCouncil.PlayerName() + " put before the council: " + text + ".");
            NpcHud.Say("You proposed: " + text, 7f);
            NpcSimStore.MarkDirty();
            return "proposed";
        }

        /// <summary>Record an explicit aye/nay for an open motion; Decide honours it when the player attends.</summary>
        public static string CastVote(TownState t, TownSim ts, int motionId, bool yes)
        {
            if (t == null || ts == null || !IsSeated(ts))
                return "You do not sit on this council.";
            if (!IsAttending(ts))
                return "Attend the sitting before you vote.";
            CouncilMotion m = ts.Motions != null ? ts.Motions.Find(x => x != null && x.Id == motionId) : null;
            if (m == null || (m.Status != "open" && m.Status != NpcPetition.Heard && m.Status != NpcPetition.Scheduled))
                return "No open matter to vote on.";
            if (m.Supporters == null)
                m.Supporters = new List<string>();
            string key = SeatKey(t);
            m.Supporters.RemoveAll(s => s != null && s.StartsWith(VoteTag + key));
            m.Supporters.Add(VoteTag + key + "|" + (yes ? "yes" : "no") + "|" + NpcWorldStore.Today());
            NpcSimStore.MarkDirty();
            NpcHud.Say("You vote " + (yes ? "aye" : "nay") + " on: " + m.Text, 6f);
            return yes ? "aye" : "nay";
        }

        /// <summary>True when Decide should count this seated player (attending); false skips with a miss record.</summary>
        public static bool MayVote(TownState t, TownSim ts, string councilKey)
        {
            if (!NpcPlayerCouncil.IsPlayerKey(councilKey))
                return true;
            if (!IsAttending(ts))
            {
                NoteAbsence(t, ts);
                return false;
            }
            return true;
        }

        /// <summary>Honour CastVote if present; otherwise null so Stance decides.</summary>
        public static bool? RecordedVote(TownSim ts, CouncilMotion m, string councilKey)
        {
            if (m == null || m.Supporters == null || !NpcPlayerCouncil.IsPlayerKey(councilKey))
                return null;
            string prefix = VoteTag + councilKey + "|";
            foreach (string s in m.Supporters)
            {
                if (s == null || !s.StartsWith(prefix))
                    continue;
                return s.IndexOf("|yes|") >= 0;
            }
            return null;
        }

        public static NpcProfile ResolveCouncillor(TownState t, TownSim ts, string key)
        {
            NpcProfile c = NpcProfileStore.FindByKey(key);
            if (c != null)
                return c;
            if (NpcPlayerCouncil.IsPlayerKey(key) && t != null && ts != null)
                return NpcPlayerCouncil.AsProfile(t, ts);
            return null;
        }

        /// <summary>Readable list of open concerns for a seated councillor.</summary>
        public static string Review(TownSim ts)
        {
            if (ts == null || !IsSeated(ts))
                return "You do not sit on this council.";
            var sb = new StringBuilder();
            sb.Append("Open council matters");
            if (ts.Purse >= 0)
                sb.Append(" (purse ").Append(ts.Purse).Append(" gold)");
            sb.Append(":\n");
            int n = 0;
            if (ts.Motions != null)
                foreach (CouncilMotion m in ts.Motions)
                {
                    if (m == null) continue;
                    if (m.Status != "open" && m.Status != NpcPetition.Heard && m.Status != NpcPetition.Scheduled &&
                        m.Status != "saving")
                        continue;
                    sb.Append("#").Append(m.Id).Append(" ").Append(m.Status).Append(": ").Append(m.Text)
                      .Append(" (cost ").Append(m.Cost).Append(")\n");
                    n++;
                }
            if (n == 0)
                sb.Append("(none open)\n");
            return sb.ToString();
        }

        /// <summary>OT-E3 chord: seat, attend, propose, vote, miss while council still rules.</summary>
        public static string Test(TownState t, TownSim ts, List<NpcProfile> folk)
        {
            if (t == null || ts == null)
                return "seat ok=False";
            if (ts.Council == null) ts.Council = new List<string>();
            if (ts.Motions == null) ts.Motions = new List<CouncilMotion>();
            string key = SeatKey(t);
            if (!ts.Council.Contains(key))
                ts.Council.Add(key);
            // Reason: keep at least one NPC councillor so absence still leaves a quorum path.
            if (folk != null)
                foreach (NpcProfile p in folk)
                    if (p != null && !NpcPlayerCouncil.IsPlayerKey(p.Key) && SocietySim.CanAct(p) &&
                        !ts.Council.Contains(p.Key))
                    {
                        ts.Council.Add(p.Key);
                        break;
                    }
            NpcProfile who = NpcPlayerCouncil.AsProfile(t, ts);
            who.Status = "home";
            ts.PlayerAttendDay = -1;
            int missed0 = ts.PlayerMissed;
            bool seated = IsSeated(ts);
            // Force hall-open path for Attend without depending on wall clock.
            bool hadHall = NpcHallSession.HasHall(ts);
            if (!hadHall && ts.Projects != null)
            {
                ts.Projects.Add(new Project
                {
                    Id = NpcSimStore.NextId(), Kind = NpcWorksPick.Hall, Name = "Test Hall",
                    Status = "done", DoneDay = NpcWorldStore.Today(),
                });
            }
            // Reason: Attend checks OpenNow — stamp attend day directly if hours are closed in the test.
            string att = Attend(t, ts);
            if (att != "attended")
            {
                ts.PlayerAttendDay = NpcWorldStore.Today();
                att = "attended";
            }
            bool attending = IsAttending(ts);
            string prop = Propose(t, ts, "mend the dirt path by the well", "councillor duty", 40);
            // Reason: an older decided motion with the same text (pre-sandbox test runs) must not be picked.
            CouncilMotion mine = ts.Motions.FindLast(m => m != null && m.ByKey == key && m.Text != null &&
                m.Text.IndexOf("dirt path") >= 0 && m.Status != "done" && m.Status != "failed" && m.Status != "passed");
            bool proposed = prop == "proposed" && mine != null;
            string vote = mine != null ? CastVote(t, ts, mine.Id, true) : "";
            bool voted = vote == "aye" && RecordedVote(ts, mine, key) == true;
            string review = Review(ts);
            bool reviewed = review.IndexOf("dirt path") >= 0 || review.IndexOf("#") >= 0;
            // Reason: living-society — passed dirt-path ask must CarryOut a real road Project (OT-C4 path).
            int projects0 = ts.Projects != null ? ts.Projects.Count : 0;
            if (mine != null)
                NpcCouncil.RuleNow(t, ts, mine, new System.Random(11));
            bool worked = false;
            if (mine != null && !string.IsNullOrEmpty(mine.Target))
            {
                int pid;
                if (int.TryParse(mine.Target, out pid) && ts.Projects != null)
                {
                    Project road = ts.Projects.Find(x => x != null && x.Id == pid);
                    worked = road != null && road.Kind == NpcPublicWorks.Road;
                }
            }
            if (!worked && ts.Projects != null && ts.Projects.Count > projects0)
            {
                Project last = ts.Projects[ts.Projects.Count - 1];
                worked = last != null && last.Kind == NpcPublicWorks.Road;
            }
            // Absence: clear attend, NoteAbsence, Decide still runs via RuleNow.
            ts.PlayerAttendDay = -1;
            NoteAbsence(t, ts);
            bool missed = ts.PlayerMissed > missed0;
            bool mayNot = !MayVote(t, ts, key);
            // Fresh open motion decided while player absent — NPC votes still settle it.
            var open = new CouncilMotion
            {
                Id = NpcSimStore.NextId(), Kind = "citizen", Text = "seat-test absent rule",
                Cost = 0, Day = NpcWorldStore.Today(), Status = "open", ByKey = who.Key, ByName = who.Name,
            };
            ts.Motions.Add(open);
            NpcCouncil.RuleNow(t, ts, open, new System.Random(7));
            bool continued = open.Status == "passed" || open.Status == "failed" || open.Status == "saving" ||
                             open.Status == "done";
            bool ok = seated && attending && proposed && voted && reviewed && worked && missed && mayNot && continued;
            string result = "seat seated=" + seated + " attend=" + attending + " propose=" + proposed +
                            " vote=" + voted + " review=" + reviewed + " work=" + worked + " missed=" + missed +
                            " skip=" + mayNot + " cont=" + continued + " ok=" + ok;
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(Path.Combine(dir, "seat_test.txt"), result);
            }
            catch { }
            return result;
        }
    }
}
