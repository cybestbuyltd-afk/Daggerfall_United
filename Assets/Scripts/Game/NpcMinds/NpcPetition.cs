// NPC Minds - OT-C3: persistent citizen petitions with status history (Submitted→Reviewed→Scheduled→Heard→ruling).
// Duplicates add support instead of flooding the agenda; rejection keeps a record.
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using DaggerfallWorkshop.Game;

namespace NpcMinds
{
    public static class NpcPetition
    {
        public const string Submitted = "submitted", Reviewed = "reviewed", Scheduled = "scheduled", Heard = "heard";
        public const string Deferred = "deferred";

        /// <summary>True for stages that still need hall time before a vote.</summary>
        public static bool Pending(CouncilMotion m)
        {
            if (m == null) return false;
            string s = m.Status ?? "";
            return s == Submitted || s == Reviewed || s == Scheduled || s == "open" || s == Heard;
        }

        /// <summary>File a citizen petition, or add support when the same ask is already open.</summary>
        public static CouncilMotion File(TownSim ts, NpcProfile who, string text, string why, int cost, int day)
        {
            if (ts == null || who == null || string.IsNullOrEmpty(text))
                return null;
            if (ts.Motions == null)
                ts.Motions = new List<CouncilMotion>();
            // Reason: OT-C3 - same need → support the existing petition instead of flooding.
            foreach (CouncilMotion old in ts.Motions)
            {
                if (old == null || old.Kind != NpcHallSession.Citizen || !Pending(old))
                    continue;
                if (!SameAsk(old.Text, text) && !SameAsk(old.Why, why))
                    continue;
                if (old.Supporters == null)
                    old.Supporters = new List<string>();
                if (!old.Supporters.Contains(who.Key) && who.Key != old.ByKey)
                {
                    old.Supporters.Add(who.Key);
                    Note(old, day, who.Name + " supported this petition");
                    NpcProfileStore.AddMemory(who, "I supported the hall petition: " + old.Text + ".");
                    NpcSimStore.MarkDirty();
                }
                return old;
            }
            var m = new CouncilMotion
            {
                Id = NpcSimStore.NextId(),
                Kind = NpcHallSession.Citizen,
                Text = text,
                ByKey = who.Key,
                ByName = who.Name,
                Cost = cost,
                Day = day,
                Why = why ?? "",
                Status = Submitted,
                History = new List<string>(),
                Supporters = new List<string>()
            };
            Note(m, day, "Submitted by " + who.Name);
            ts.Motions.Add(m);
            NpcSimStore.MarkDirty();
            return m;
        }

        static bool SameAsk(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b))
                return false;
            string x = a.ToLowerInvariant(), y = b.ToLowerInvariant();
            return x == y || x.IndexOf(y) >= 0 || y.IndexOf(x) >= 0;
        }

        public static void Note(CouncilMotion m, int day, string line)
        {
            if (m == null || string.IsNullOrEmpty(line))
                return;
            if (m.History == null)
                m.History = new List<string>();
            m.History.Add(day + "|" + line);
            while (m.History.Count > 24)
                m.History.RemoveAt(0);
        }

        /// <summary>Hall hour: advance each citizen petition one stage, then hear (vote) when ready.</summary>
        public static void TickHall(TownState t, TownSim ts, int hour, System.Random rng)
        {
            // Reason: F-hall-remote - OpenNow used the player's hour, so remotes never advanced petitions at night.
            if (t == null || ts == null || ts.Motions == null ||
                !NpcHallSession.HasHall(ts) || !NpcHallSession.InSession(hour))
                return;
            foreach (CouncilMotion m in ts.Motions)
            {
                if (m == null || m.Kind != NpcHallSession.Citizen)
                    continue;
                string s = m.Status ?? "";
                // Reason: older saves used "open" for citizen asks - treat as submitted.
                if (s == "open")
                {
                    m.Status = Submitted;
                    Note(m, NpcWorldStore.Today(), "Carried as submitted (legacy open)");
                    s = Submitted;
                }
                int day = NpcWorldStore.Today();
                if (s == Submitted && hour >= NpcHallSession.OpenHour + 1)
                {
                    m.Status = Reviewed;
                    Note(m, day, "Reviewed by reception");
                }
                else if (s == Reviewed && hour >= 10)
                {
                    m.Status = Scheduled;
                    Note(m, day, "Scheduled for hearing");
                }
                else if (s == Scheduled && hour >= 12)
                {
                    m.Status = Heard;
                    Note(m, day, "Heard before the council");
                    Rule(t, ts, m, rng);
                }
            }
        }

        /// <summary>Vote a heard petition and keep the ruling on its history (rejection is never erased).</summary>
        public static void Rule(TownState t, TownSim ts, CouncilMotion m, System.Random rng)
        {
            if (m == null)
                return;
            m.Status = Heard;
            NpcCouncil.RuleNow(t, ts, m, rng);
            Note(m, NpcWorldStore.Today(), "Ruling: " + m.Status + " (" + m.Yes + " for, " + m.No + " against)");
        }

        /// <summary>OT-C4: approved citizen ask starts real funded work and stores the project id on Target.</summary>
        public static void CarryOut(TownState t, TownSim ts, CouncilMotion m)
        {
            if (t == null || ts == null || m == null)
                return;
            NpcProfile asker = NpcProfileStore.FindByKey(m.ByKey);
            if (asker != null)
                NpcProfileStore.AddMemory(asker, "The council agreed to my proposal at the hall: " + m.Text + ".");
            string text = m.Text ?? "";
            int before = ts.Projects != null ? ts.Projects.Count : 0;
            if (text.IndexOf("Pave", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf("road", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf("dirt path", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                NpcPublicWorks.Start(t, ts, new CouncilMotion
                {
                    Kind = "works", Target = NpcPublicWorks.Road, Cost = m.Cost, Text = m.Text, Why = m.Why
                });
            }
            else if (text.IndexOf("watch", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                ts.GuardFund += 30;
                Note(m, NpcWorldStore.Today(), "Linked: more watch funded");
            }
            else if (text.IndexOf("well", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                NpcMaintain.Start(t, ts, new CouncilMotion
                {
                    Kind = "repair", Target = NpcMaintain.Well, Cost = m.Cost, Text = m.Text, Why = m.Why
                });
            }
            // Reason: OT-C4 - petition Target becomes the new project id when works were created.
            if (ts.Projects != null && ts.Projects.Count > before)
            {
                Project pr = ts.Projects[ts.Projects.Count - 1];
                if (pr != null)
                {
                    m.Target = pr.Id.ToString();
                    Note(m, NpcWorldStore.Today(), "Linked project #" + pr.Id + " " + pr.Name + " (" + pr.Status + ")");
                }
            }
            // Reason: approved + carried out is done; Test used to leave Status=passed forever (motion #1085).
            if (m.Status == "passed")
                m.Status = "done";
            NpcSimStore.MarkDirty();
        }

        /// <summary>Close citizen asks stuck at "passed" after a linked project already exists (chord Test pollution).</summary>
        public static int HealPassed(TownSim ts)
        {
            if (ts == null || ts.Motions == null)
                return 0;
            int n = 0;
            int day = NpcWorldStore.Today();
            foreach (CouncilMotion m in ts.Motions)
            {
                if (m == null || m.Status != "passed" || m.Kind != NpcHallSession.Citizen)
                    continue;
                int pid;
                bool linked = !string.IsNullOrEmpty(m.Target) && int.TryParse(m.Target, out pid) && pid > 0;
                if (!linked && m.History != null)
                    linked = m.History.Exists(h => h != null && h.IndexOf("Linked project") >= 0);
                if (!linked)
                    continue;
                m.Status = "done";
                Note(m, day, "Closed: work already linked");
                n++;
            }
            if (n > 0)
                NpcSimStore.MarkDirty();
            return n;
        }

        /// <summary>Chord: file → advance stages → ruling with history; ok when history holds Submitted+Heard+ruling.</summary>
        public static string Test(TownState t, TownSim ts, List<NpcProfile> folk)
        {
            if (t == null || ts == null)
                return "petition ok=False";
            NpcProfile who = null;
            if (folk != null)
                foreach (NpcProfile p in folk)
                    if (p != null && SocietySim.CanAct(p) && (ts.Council == null || !ts.Council.Contains(p.Key)))
                    { who = p; break; }
            bool filed = false, hist = false, ruled = false, support = false;
            CouncilMotion m = null;
            if (who != null)
            {
                m = File(ts, who, "Test: mend the dirt path by the new houses", "dirt plots need a paved way", 0, NpcWorldStore.Today());
                filed = m != null && m.Status == Submitted;
                // Second citizen supports instead of duplicating.
                NpcProfile other = null;
                if (folk != null)
                    foreach (NpcProfile p in folk)
                        if (p != null && p != who && SocietySim.CanAct(p) && (ts.Council == null || !ts.Council.Contains(p.Key)))
                        { other = p; break; }
                if (other != null && m != null)
                {
                    CouncilMotion again = File(ts, other, "Test: mend the dirt path by the new houses", "dirt plots need a paved way", 0, NpcWorldStore.Today());
                    support = again == m && m.Supporters != null && m.Supporters.Contains(other.Key);
                }
                if (m != null)
                {
                    m.Status = Scheduled;
                    Note(m, NpcWorldStore.Today(), "Scheduled for hearing");
                    m.Status = Heard;
                    Note(m, NpcWorldStore.Today(), "Heard before the council");
                    Rule(t, ts, m, new System.Random(11));
                    ruled = m.Status == "passed" || m.Status == "failed" || m.Status == "saving" || m.Status == "done" || m.Status == Deferred;
                    hist = m.History != null && m.History.Count >= 3 &&
                           m.History.Exists(h => h != null && h.IndexOf("Submitted") >= 0) &&
                           m.History.Exists(h => h != null && h.IndexOf("Heard") >= 0);
                }
            }
            // Reason: OT-C4 - rejection keeps History; approval must leave a linked project id on Target.
            bool linked = false, kept = false, funded = false;
            if (m != null)
            {
                kept = m.History != null && m.History.Exists(h => h != null && h.IndexOf("Ruling:") >= 0);
                if (m.Status == "failed")
                    linked = kept;
            }
            CouncilMotion fund = File(ts, who, "Pave a road to the dirt plots where new buildings stand",
                                      "buildings stand on dirt without a paved way", 0, NpcWorldStore.Today());
            if (fund != null)
            {
                fund.Status = "passed";
                CarryOut(t, ts, fund);
                int pid;
                funded = !string.IsNullOrEmpty(fund.Target) && int.TryParse(fund.Target, out pid) && pid > 0
                         && fund.Status == "done";
                linked = linked || funded;
            }
            // Reason: F-petition-close - plant a stuck passed+linked ask; HealPassed must set it done.
            var stuck = new CouncilMotion
            {
                Id = NpcSimStore.NextId(), Kind = NpcHallSession.Citizen,
                Text = "stuck pave test", Status = "passed", Target = "999001",
                Day = NpcWorldStore.Today(), History = new List<string> { "Linked project #999001" }
            };
            ts.Motions.Add(stuck);
            int healed = HealPassed(ts);
            bool closed = healed >= 1 && stuck.Status == "done" && (fund == null || fund.Status == "done");
            bool ok = filed && hist && ruled && kept && linked && closed;
            string result = "petition filed=" + filed + " support=" + support + " hist=" + hist + " ruled=" + ruled +
                            " kept=" + kept + " linked=" + linked + " funded=" + funded +
                            " closed=" + closed + " heal=" + healed +
                            " status=" + (m != null ? m.Status : "") + " target=" + (fund != null ? fund.Target : "") +
                            " ok=" + ok;
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(Path.Combine(dir, "petition_test.txt"), result);
            }
            catch { }
            return result;
        }
    }
}
