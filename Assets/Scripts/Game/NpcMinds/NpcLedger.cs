// NPC Minds - the event ledger: one record of what really happened in the simulation (plans and deeds started,
// done, failed, called off), with a stable id, a parent (what it came from), who, where, when and whether the player
// was there. Journals, memories and reports read from it; it is kept inside SimState so a loaded save rewinds it.
using System;
using System.Collections.Generic;
using DaggerfallWorkshop.Game;
using UnityEngine;

namespace NpcMinds
{
    [Serializable]
    public class LedgerEvent
    {
        public int Id;
        public int Parent;                      // the event this one came from (0 = none), e.g. a plan's start
        public int Day, Minute;                 // NpcWorldStore.Today() and the classic minute it happened
        public string Kind = "";                // plan | deed | errand
        public string Stage = "";               // started | completed | failed | cancelled
        public string ActorKey = "", ActorName = "";
        public string TargetKey = "", TargetName = "";  // the person the deed was done to ("" = none)
        public string Region = "", Town = "";
        public string Attempt = "";             // what was tried ("drive the bandits off the road")
        public string Result = "";              // what came of it, as the simulation decided it
        public bool Offscreen;                  // the player was not in that town when it happened
    }

    public static class NpcLedger
    {
        // Reason: the ledger lives in every save; a cap keeps save files and lookups small over years of play.
        // MaxRoutine: transfer/boundary flood Sim JSON (~1MB at 2700 rows) and dominate TrySerialize cost.
        const int MaxEvents = 3000, MaxRoutine = 400;

        /// <summary>True for closed-book coin rows that AuditTown only needs for the current day.</summary>
        public static bool IsRoutine(LedgerEvent e)
        {
            return e != null && (e.Kind == "transfer" || e.Kind == "boundary");
        }

        /// <summary>
        /// T1.01 / serialize hitch: drop oldest routine (transfer/boundary) first, then oldest anything.
        /// Keeps plans/deeds/needs while cutting Sim TrySerialize weight.
        /// </summary>
        public static int Compact(SimState s)
        {
            if (s == null || s.Ledger == null || s.Ledger.Count == 0)
                return 0;
            int cap = NpcLimits.LedgerEvents > 0 ? NpcLimits.LedgerEvents : MaxEvents;
            int before = s.Ledger.Count;
            int routine = 0;
            for (int i = 0; i < s.Ledger.Count; i++)
                if (IsRoutine(s.Ledger[i]))
                    routine++;
            while (routine > MaxRoutine || s.Ledger.Count > cap)
            {
                int idx = -1;
                for (int i = 0; i < s.Ledger.Count; i++)
                    if (IsRoutine(s.Ledger[i]))
                    {
                        idx = i;
                        break;
                    }
                if (idx < 0)
                    break;
                s.Ledger.RemoveAt(idx);
                routine--;
            }
            while (s.Ledger.Count > cap)
                s.Ledger.RemoveAt(0);
            return before - s.Ledger.Count;
        }

        /// <summary>
        /// Writes one event and returns its id ("E" + id in text). Never throws: a ledger error must not stop the deed.
        /// <paramref name="place"/> is where it happened when that is not the actor's town (a dungeon rescue).
        /// </summary>
        public static int Record(string kind, string stage, string actorKey, string actorName, string region, string town,
                                 string attempt, string result, int parent, string place = null)
        {
            try
            {
                SimState s = NpcSimStore.State;
                var e = new LedgerEvent
                {
                    Id = s.NextEventId++,
                    Parent = parent,
                    Day = NpcWorldStore.Today(),
                    Minute = NpcProfileStore.CurrentMinute(),
                    Kind = kind ?? "",
                    Stage = stage ?? "",
                    ActorKey = actorKey ?? "",
                    ActorName = actorName ?? "",
                    Region = region ?? "",
                    Town = town ?? "",
                    Attempt = NpcProfileStore.Clip(attempt ?? "", 160),
                    Result = NpcProfileStore.Clip(result ?? "", 240),
                    // Reason: a rescue is done by the player in a dungeon; judging by the captive's home town marked it "[away]".
                    Offscreen = !PlayerIn(string.IsNullOrEmpty(place) ? town : place)
                };
                s.Ledger.Add(e);
                Compact(s);
                NpcSimStore.MarkDirty();
                // #region agent log
                NpcHandover.Dbg("H160", "ledger event", "{\"id\":\"E" + e.Id + "\",\"parent\":" + e.Parent + ",\"kind\":" + NpcHandover.Q(e.Kind) +
                    ",\"stage\":" + NpcHandover.Q(e.Stage) + ",\"actor\":" + NpcHandover.Q(e.ActorName) + ",\"town\":" + NpcHandover.Q(e.Town) +
                    ",\"offscreen\":" + NpcHandover.B(e.Offscreen) + ",\"attempt\":" + NpcHandover.Q(e.Attempt) + ",\"result\":" + NpcHandover.Q(e.Result) +
                    ",\"size\":" + s.Ledger.Count + "}");
                // #endregion
                return e.Id;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("NPC Minds ledger: " + ex.Message);
                return 0;
            }
        }

        /// <summary>A plan or deed began: its start event becomes the parent of everything that follows from it.</summary>
        public static void Started(ActivePlan plan)
        {
            if (plan == null || plan.LedgerId > 0)
                return;
            plan.LedgerId = Record(plan.Own ? "deed" : "plan", "started", plan.OwnerKey, plan.OwnerName, plan.Region, plan.Town,
                                   plan.Goal, plan.Own ? "" : "agreed with the stranger", 0);
        }

        /// <summary>A plan or deed ended: completed, failed or cancelled, with what really came of it.</summary>
        public static int Ended(ActivePlan plan, string stage, string result)
        {
            if (plan == null)
                return 0;
            return Record(plan.Own ? "deed" : "plan", stage, plan.OwnerKey, plan.OwnerName, plan.Region, plan.Town,
                          plan.Goal, result, plan.LedgerId);
        }

        /// <summary>The newest events this person took part in (newest first).</summary>
        public static List<LedgerEvent> Of(string key, int max)
        {
            var found = new List<LedgerEvent>();
            List<LedgerEvent> all = NpcSimStore.State.Ledger;
            for (int i = all.Count - 1; i >= 0 && found.Count < max; i--)
                if (all[i].ActorKey == key || all[i].TargetKey == key)
                    found.Add(all[i]);
            return found;
        }

        /// <summary>T2.10 - this person's ledger events for one day, oldest first (Bio "Today" timeline).</summary>
        public static List<LedgerEvent> TodayOf(string key, int day, int max)
        {
            var found = new List<LedgerEvent>();
            if (string.IsNullOrEmpty(key) || NpcSimStore.State == null || NpcSimStore.State.Ledger == null)
                return found;
            List<LedgerEvent> all = NpcSimStore.State.Ledger;
            for (int i = 0; i < all.Count && found.Count < max; i++)
            {
                LedgerEvent e = all[i];
                if (e == null || e.Day != day)
                    continue;
                if (e.ActorKey == key || e.TargetKey == key)
                    found.Add(e);
            }
            return found;
        }

        /// <summary>Short hour-stamped line for the Bio Today timeline.</summary>
        public static string TodayLine(LedgerEvent e)
        {
            if (e == null)
                return "";
            int hour = ((e.Minute / 60) % 24 + 24) % 24;
            return hour.ToString("00") + "h E" + e.Id + " " + e.Kind + " " + e.Stage +
                   (e.Attempt.Length > 0 ? " - " + NpcProfileStore.Clip(e.Attempt, 60) : "");
        }

        /// <summary>Names the person the event was done to, so it shows in their record too.</summary>
        public static void SetTarget(int id, NpcProfile target)
        {
            LedgerEvent e = Find(id);
            if (e != null && target != null)
            {
                e.TargetKey = target.Key;
                e.TargetName = target.Name;
            }
        }

        /// <summary>Moves gold from one person to another and records a transfer (T2.05 market meals, wages later).</summary>
        public static int Transfer(NpcProfile from, NpcProfile to, int gold, string why)
        {
            if (from == null || to == null || gold <= 0 || from.Key == to.Key)
                return 0;
            if (from.Gold < gold)
                gold = from.Gold;
            if (gold <= 0)
                return 0;
            from.Gold -= gold;
            to.Gold += gold;
            int id = Record("transfer", "completed", from.Key, from.Name, from.Region, from.Town,
                            why ?? "paid", "paid " + gold + " gold to " + to.Name, 0);
            SetTarget(id, to);
            return id;
        }

        // Reason: D10 - coin from outside the town (loot, guild pay, buried purse, the stranger) must be labeled boundary.
        /// <summary>Gold appears on a person from outside the closed town books.</summary>
        public static int BoundaryGain(NpcProfile p, int gold, string source, string why)
        {
            if (p == null || gold <= 0)
                return 0;
            p.Gold += gold;
            return Record("boundary", "completed", p.Key, p.Name, p.Region, p.Town,
                          why ?? "gain", "+" + gold + " from " + (source ?? "outside"), 0);
        }

        /// <summary>Gold leaves a person to a named sink outside the closed town books.</summary>
        public static int BoundarySpend(NpcProfile p, int gold, string sink, string why)
        {
            if (p == null || gold <= 0)
                return 0;
            if (p.Gold < gold)
                gold = p.Gold;
            if (gold <= 0)
                return 0;
            p.Gold -= gold;
            return Record("boundary", "completed", p.Key, p.Name, p.Region, p.Town,
                          why ?? "spend", "-" + gold + " to " + (sink ?? "outside"), 0);
        }

        /// <summary>Town purse pays a resident; closed books (not a boundary).</summary>
        public static int FromPurseTo(NpcProfile to, TownSim ts, int gold, string why)
        {
            if (to == null || ts == null || gold <= 0)
                return 0;
            int paid = Mathf.Clamp(gold, 0, Mathf.Max(0, ts.Purse));
            if (paid <= 0)
                return 0;
            ts.Purse -= paid;
            to.Gold += paid;
            int id = Record("transfer", "completed", "", "town purse", to.Region, to.Town,
                            why ?? "purse pay", "paid " + paid + " gold to " + to.Name, 0);
            SetTarget(id, to);
            return id;
        }

        /// <summary>A resident pays the town purse; closed books.</summary>
        public static int ToPurse(NpcProfile from, TownSim ts, int gold, string why)
        {
            if (from == null || ts == null || gold <= 0)
                return 0;
            if (from.Gold < gold)
                gold = from.Gold;
            if (gold <= 0)
                return 0;
            from.Gold -= gold;
            ts.Purse += gold;
            return Record("transfer", "completed", from.Key, from.Name, from.Region, from.Town,
                          why ?? "to purse", "paid " + gold + " gold to town purse", 0);
        }

        /// <summary>Town purse spends to a named sink outside people (festival, imports); boundary.</summary>
        public static int PurseBoundary(string region, string town, TownSim ts, int gold, string sink, string why)
        {
            if (ts == null || gold <= 0)
                return 0;
            if (ts.Purse < gold)
                gold = ts.Purse;
            if (gold <= 0)
                return 0;
            ts.Purse -= gold;
            return Record("boundary", "completed", "", "town purse", region, town,
                          why ?? "purse spend", "-" + gold + " to " + (sink ?? "outside"), 0);
        }

        /// <summary>Today's closed-book transfer volume (net is always 0 per line) and signed boundary sum (D10 / T4.01).</summary>
        public static void AuditTown(string region, string town, out int closed, out int boundary)
        {
            closed = 0;
            boundary = 0;
            int day = NpcWorldStore.Today(), transfers = 0, bounds = 0;
            foreach (LedgerEvent e in NpcSimStore.State.Ledger)
            {
                if (e.Day != day || e.Town != town || e.Region != region)
                    continue;
                if (e.Kind == "boundary")
                {
                    boundary += SignedAmount(e.Result);
                    bounds++;
                    continue;
                }
                if (e.Kind != "transfer")
                    continue;
                // Reason: each logged transfer is balanced internally; closed = total gold moved (volume), net stays 0.
                closed += PaidAmount(e.Result);
                transfers++;
            }
            NpcHandover.Dbg("H195", "gold audit", "{\"town\":" + NpcHandover.Q(town) + ",\"day\":" + day +
                ",\"closedVolume\":" + closed + ",\"closedNet\":0,\"boundary\":" + boundary +
                ",\"transfers\":" + transfers + ",\"bounds\":" + bounds + "}");
        }

        static int PaidAmount(string result)
        {
            if (string.IsNullOrEmpty(result))
                return 0;
            int i = result.IndexOf("paid ", StringComparison.OrdinalIgnoreCase);
            if (i < 0)
                return 0;
            i += 5;
            int j = i;
            while (j < result.Length && char.IsDigit(result[j]))
                j++;
            int n;
            return int.TryParse(result.Substring(i, j - i), out n) ? n : 0;
        }

        static int SignedAmount(string result)
        {
            if (string.IsNullOrEmpty(result) || (result[0] != '+' && result[0] != '-'))
                return 0;
            int j = 1;
            while (j < result.Length && char.IsDigit(result[j]))
                j++;
            int n;
            return int.TryParse(result.Substring(1, j - 1), out n) ? (result[0] == '-' ? -n : n) : 0;
        }

        public static LedgerEvent Find(int id)
        {
            return id <= 0 ? null : NpcSimStore.State.Ledger.Find(e => e.Id == id);
        }

        /// <summary>One line for Bio and journal views ("E12 day 40: completed - drive the bandits off").</summary>
        public static string Line(LedgerEvent e)
        {
            return "E" + e.Id + " " + NpcDays.Label(e.Day) + ": " + e.Kind + " " + e.Stage + " - " + e.Attempt +
                   (e.Result.Length > 0 ? " (" + NpcProfileStore.Clip(e.Result, 80) + ")" : "") + (e.Offscreen ? " [away]" : "");
        }

        /// <summary>Serialize hitch: Compact keeps significant kinds and caps routine rows.</summary>
        public static string TestCompact()
        {
            SimState s = NpcSimStore.State;
            if (s == null || s.Ledger == null)
                return "compact ok=False need ledger";
            int before = s.Ledger.Count, beforeR = 0, keptSig = 0;
            for (int i = 0; i < s.Ledger.Count; i++)
                if (IsRoutine(s.Ledger[i])) beforeR++;
                else keptSig++;
            // Reason: bypass Record (which Compacts) so we can flood past MaxRoutine in one shot.
            int planId = s.NextEventId++;
            s.Ledger.Add(new LedgerEvent
            {
                Id = planId, Kind = "plan", Stage = "started", ActorKey = "compact-test",
                ActorName = "Compact Test", Region = "Test", Town = "Test",
                Attempt = "serialize compact probe", Day = NpcWorldStore.Today()
            });
            for (int i = 0; i < MaxRoutine + 80; i++)
            {
                s.Ledger.Add(new LedgerEvent
                {
                    Id = s.NextEventId++, Kind = "transfer", Stage = "completed",
                    ActorKey = "compact-test", ActorName = "Compact Test",
                    Region = "Test", Town = "Test", Attempt = "compact flood",
                    Result = "paid 1 gold to town purse", Day = NpcWorldStore.Today()
                });
            }
            int dropped = Compact(s);
            int afterR = 0;
            bool planKept = false;
            for (int i = 0; i < s.Ledger.Count; i++)
            {
                LedgerEvent e = s.Ledger[i];
                if (IsRoutine(e)) afterR++;
                if (e != null && e.Id == planId)
                    planKept = true;
            }
            int cap = NpcLimits.LedgerEvents > 0 ? NpcLimits.LedgerEvents : MaxEvents;
            int tiesPacked = NpcTies.CompactAll(s);
            int capOk = planKept && afterR <= MaxRoutine && dropped > 0 && s.Ledger.Count <= cap ? 1 : 0;
            bool ok = capOk == 1;
            NpcSimStore.MarkDirty();
            string result = "compact before=" + before + " beforeR=" + beforeR + " dropped=" + dropped +
                            " afterR=" + afterR + " planKept=" + planKept + " sig=" + keptSig +
                            " tiesPacked=" + tiesPacked + " ok=" + ok;
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "serialize_test.txt"), result);
            }
            catch { }
            return result;
        }

        /// <summary>T2.10 acceptance: seed a transfer, Bio Today lists it in order, other days excluded.</summary>
        public static string TestToday(TownState t, List<NpcProfile> folk)
        {
            if (t == null || folk == null)
                return "today ok=False need folk";
            NpcProfile a = folk.Find(x => x != null && SocietySim.CanAct(x));
            NpcProfile b = folk.Find(x => x != null && SocietySim.CanAct(x) && x != a);
            if (a == null || b == null)
                return "today ok=False need pair";
            a.Gold = Mathf.Max(a.Gold, 10);
            int day = NpcWorldStore.Today();
            int id = Transfer(a, b, 3, "today-trace test pay");
            var rows = new List<string>();
            NpcSimStore.BioRows(a, rows);
            bool headed = rows.Exists(r => r != null && r.IndexOf("- Today:") == 0);
            bool listed = rows.Exists(r => r != null && r.IndexOf("E" + id) >= 0 && r.IndexOf("today-trace") >= 0);
            var today = TodayOf(a.Key, day, 20);
            bool ordered = today.Count >= 1 && today[today.Count - 1].Id == id;
            var other = TodayOf(a.Key, day - 1, 5);
            bool dayFilter = !other.Exists(e => e != null && e.Id == id);
            bool ok = id > 0 && headed && listed && ordered && dayFilter;
            string result = "today headed=" + headed + " listed=" + listed + " ordered=" + ordered +
                            " dayFilter=" + dayFilter + " ok=" + ok;
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "today_test.txt"), result);
            }
            catch { }
            return result;
        }

        static bool PlayerIn(string town)
        {
            GameManager gm = GameManager.Instance;
            return gm != null && gm.PlayerGPS != null && gm.PlayerGPS.CurrentLocation.Loaded && gm.PlayerGPS.CurrentLocation.Name == town;
        }
    }
}
