// NPC Minds - gatherings (T5.10): weddings, funerals, games and observances with real attendance and
// bounded mood/standing effects. Rows: "kind|day|place|guestKeys;...|hostKey" (host key last; may contain '|').
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcGathering
    {
        const int MaxGuests = 8, MoodBoost = 8, StandingNudge = 1;

        /// <summary>Hold pending gatherings scheduled for today; apply mood to guests.</summary>
        public static void Day(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null || folk == null)
                return;
            if (ts.Gatherings == null)
                ts.Gatherings = new List<string>();
            var keep = new List<string>();
            foreach (string row in ts.Gatherings)
            {
                string kind; int when; string hostKey, place; List<string> guests;
                if (!Parse(row, out kind, out when, out hostKey, out place, out guests))
                    continue;
                if (when > day)
                {
                    keep.Add(row);
                    continue;
                }
                Hold(t, folk, kind, hostKey, place, guests, day);
            }
            ts.Gatherings = keep;
            NpcSimStore.MarkDirty();
        }

        /// <summary>F-game-gather: among able folk, prefer Courage+Ambition as game host.</summary>
        public static NpcProfile AmongGameHosts(List<NpcProfile> folk)
        {
            if (folk == null)
                return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || !SocietySim.CanAct(p) || p.Occupation == "child")
                    continue;
                LifeState l = NpcSimStore.Life(p);
                // Reason: F-game-gather — first CanAct ignored who was bold enough to organise play.
                int score = l.Courage + l.Ambition + p.Skill / 2;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = p;
                }
            }
            return best;
        }

        /// <summary>F-game-gather: schedule a town game with a bold host and warm guests.</summary>
        public static void MaybeGame(TownState t, TownSim ts, List<NpcProfile> folk, int day, System.Random rng)
        {
            if (t == null || ts == null || folk == null || rng == null)
                return;
            // Reason: roughly every fortnight when the roll lands.
            if (rng.Next(14) != 0)
                return;
            if (ts.Gatherings == null)
                ts.Gatherings = new List<string>();
            if (ts.Gatherings.Exists(g => g != null && g.StartsWith("game|")))
                return;
            NpcProfile host = AmongGameHosts(folk);
            if (host == null)
                return;
            var guests = new List<NpcProfile>();
            var done = new List<string>();
            while (guests.Count < MaxGuests)
            {
                // Reason: F-game-gather — reuse warm lean to host for who shows up to play.
                NpcProfile g = NpcCustoms.AmongGuests(folk, host, done);
                if (g == null)
                    break;
                done.Add(g.Key);
                guests.Add(g);
            }
            Schedule(ts, "game", host, day, "the square", guests);
            NpcWorldStore.AddEvent(t, host.Name + " called folk to games in the square.");
        }

        /// <summary>Schedule a gathering a few days out (wedding/funeral/game/observance).</summary>
        public static void Schedule(TownSim ts, string kind, NpcProfile host, int day, string place, List<NpcProfile> guests)
        {
            if (ts == null || host == null || string.IsNullOrEmpty(kind))
                return;
            if (ts.Gatherings == null)
                ts.Gatherings = new List<string>();
            // Reason: guest names (not keys) - keys contain '|' and would break the row; names are unique enough in town.
            var names = new List<string>();
            if (guests != null)
                foreach (NpcProfile g in guests)
                    if (g != null && g != host && names.Count < MaxGuests && !string.IsNullOrEmpty(g.Name))
                        names.Add(g.Name);
            string row = kind + "|" + (day + 2) + "|" + (place ?? "the square") + "|" + string.Join(";", names.ToArray()) + "|" + (host.Key ?? "");
            ts.Gatherings.Add(row);
            while (ts.Gatherings.Count > 20)
                ts.Gatherings.RemoveAt(0);
            NpcHandover.Dbg("H218", "gathering schedule", "{\"kind\":" + NpcHandover.Q(kind) +
                ",\"host\":" + NpcHandover.Q(host.Name) + ",\"when\":" + (day + 2) + ",\"guests\":" + names.Count + "}");
        }

        static void Hold(TownState t, List<NpcProfile> folk, string kind, string hostKey, string place, List<string> guests, int day)
        {
            NpcProfile host = folk.Find(x => x != null && x.Key == hostKey) ?? NpcProfileStore.FindByKey(hostKey);
            int present = 0;
            foreach (string gn in guests)
            {
                NpcProfile g = folk.Find(x => x != null && x.Name == gn);
                if (g == null || !SocietySim.CanAct(g))
                    continue;
                present++;
                NpcFeelings.Feel(g, kind == "funeral" ? -5 : MoodBoost, 0, kind == "funeral" ? 10 : 0, 0, 0, "at a " + kind);
                NpcProfileStore.AddMemory(g, "I attended a " + kind + " at " + place +
                    (host != null ? " for " + host.Name : "") + ".");
                LifeState l = NpcSimStore.Life(g);
                l.Activity = "festival";
                l.Place = place;
            }
            if (host != null && SocietySim.CanAct(host))
            {
                NpcFeelings.Feel(host, kind == "funeral" ? -10 : MoodBoost + 4, 0, kind == "funeral" ? 20 : 0, 0, 0, "hosted a " + kind);
                NpcProfileStore.AddMemory(host, present + " people came to my " + kind + " at " + place + ".");
            }
            if (present > 0)
            {
                t.Standing = Mathf.Clamp(t.Standing + (kind == "funeral" ? 0 : StandingNudge), -100, 100);
                NpcWorldStore.Record(t, "A " + kind + " was held at " + place +
                    (host != null ? " for " + host.Name : "") + " (" + present + " attended).");
            }
            NpcHandover.Dbg("H218", "gathering hold", "{\"kind\":" + NpcHandover.Q(kind) +
                ",\"host\":" + NpcHandover.Q(host != null ? host.Name : "") + ",\"present\":" + present + "}");
        }

        /// <summary>F-wedding-guest: among invitees, prefer warm BallotLean to both spouses.</summary>
        public static NpcProfile AmongWeddingGuests(NpcProfile a, NpcProfile b, List<NpcProfile> pool, List<string> done)
        {
            if (a == null || b == null || pool == null)
                return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < pool.Count; i++)
            {
                NpcProfile g = pool[i];
                if (g == null || g == a || g == b || !SocietySim.CanAct(g))
                    continue;
                if (done != null && done.Contains(g.Key))
                    continue;
                // Reason: F-wedding-guest — RemoveAt(last) ignored who was closest to the couple.
                int score = NpcTiesRich.BallotLean(a, g) + NpcTiesRich.BallotLean(g, a) +
                            NpcTiesRich.BallotLean(b, g) + NpcTiesRich.BallotLean(g, b);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = g;
                }
            }
            return best;
        }

        /// <summary>Call when two people marry: schedule a wedding with kin guests.</summary>
        public static void OnWedding(TownState t, TownSim ts, NpcProfile a, NpcProfile b, List<NpcProfile> folk, int day)
        {
            if (a == null || b == null)
                return;
            var pool = folk.FindAll(x => x != null && x != a && x != b && SocietySim.CanAct(x) &&
                (NpcFamily.IsKin(a, x) || NpcFamily.IsKin(b, x) || (x.Disposition > 20)));
            // Reason: F-wedding-guest — fill by lean to the couple, not RemoveAt(last) list trim.
            var guests = new List<NpcProfile>();
            var done = new List<string>();
            while (guests.Count < MaxGuests)
            {
                NpcProfile g = AmongWeddingGuests(a, b, pool, done);
                if (g == null)
                    break;
                done.Add(g.Key);
                guests.Add(g);
            }
            Schedule(ts, "wedding", a, day, "the temple", guests);
        }

        /// <summary>F-funeral-host: among mourners, prefer warm BallotLean to the dead as host.</summary>
        public static NpcProfile AmongFuneralHosts(NpcProfile dead, List<NpcProfile> guests)
        {
            if (dead == null || guests == null || guests.Count == 0)
                return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < guests.Count; i++)
            {
                NpcProfile h = guests[i];
                if (h == null || h == dead || !SocietySim.CanAct(h))
                    continue;
                // Reason: F-funeral-host — guests[0] list order ignored who was closest to the dead.
                int score = NpcTiesRich.BallotLean(dead, h) + NpcTiesRich.BallotLean(h, dead);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = h;
                }
            }
            return best;
        }

        /// <summary>F-funeral-guest: among mourners, prefer warm BallotLean to the dead.</summary>
        public static NpcProfile AmongFuneralGuests(NpcProfile dead, List<NpcProfile> pool, List<string> done)
        {
            if (dead == null || pool == null)
                return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < pool.Count; i++)
            {
                NpcProfile g = pool[i];
                if (g == null || g == dead || !SocietySim.CanAct(g))
                    continue;
                if (done != null && done.Contains(g.Key))
                    continue;
                // Reason: F-funeral-guest — RemoveAt(last) ignored who was closest to the dead.
                int score = NpcTiesRich.BallotLean(dead, g) + NpcTiesRich.BallotLean(g, dead);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = g;
                }
            }
            return best;
        }

        /// <summary>Call when someone dies: schedule a funeral with kin.</summary>
        public static void OnFuneral(TownState t, TownSim ts, NpcProfile dead, List<NpcProfile> folk, int day)
        {
            if (dead == null)
                return;
            var pool = folk.FindAll(x => x != null && x != dead && SocietySim.CanAct(x) && NpcFamily.IsKin(dead, x));
            if (pool.Count == 0)
                pool = folk.FindAll(x => x != null && x != dead && SocietySim.CanAct(x) && x.Disposition > 30);
            // Reason: F-funeral-guest — fill by lean to the dead, not RemoveAt(last) list trim.
            var guests = new List<NpcProfile>();
            var done = new List<string>();
            while (guests.Count < MaxGuests)
            {
                NpcProfile g = AmongFuneralGuests(dead, pool, done);
                if (g == null)
                    break;
                done.Add(g.Key);
                guests.Add(g);
            }
            // Reason: F-funeral-host — warm kin hosts, not guests[0] list order.
            NpcProfile host = AmongFuneralHosts(dead, guests);
            if (host == null)
                return;
            Schedule(ts, "funeral", host, day, "the temple", guests);
        }

        static bool Parse(string row, out string kind, out int when, out string hostKey, out string place, out List<string> guests)
        {
            kind = ""; when = -1; hostKey = ""; place = ""; guests = new List<string>();
            if (string.IsNullOrEmpty(row))
                return false;
            string[] p = row.Split('|');
            // Reason: host key may contain '|'; it is everything after kind|day|place|guests.
            if (p.Length < 5)
                return false;
            kind = p[0];
            if (!int.TryParse(p[1], out when))
                return false;
            place = p[2];
            if (!string.IsNullOrEmpty(p[3]))
                foreach (string g in p[3].Split(';'))
                    if (!string.IsNullOrEmpty(g))
                        guests.Add(g);
            hostKey = string.Join("|", p, 4, p.Length - 4);
            return true;
        }

        /// <summary>Schedule and immediately hold a wedding for verification (T5.10).</summary>
        public static string TestWedding(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null || folk == null || folk.Count < 4)
                return "need folk";
            NpcProfile a = folk.Find(p => p != null && SocietySim.CanAct(p));
            NpcProfile b = folk.Find(p => p != null && p != a && SocietySim.CanAct(p));
            if (a == null || b == null)
                return "need couple";
            var guests = folk.FindAll(x => x != null && x != a && x != b && SocietySim.CanAct(x));
            while (guests.Count > 5)
                guests.RemoveAt(guests.Count - 1);
            Schedule(ts, "wedding", a, day - 2, "the temple", guests);
            Day(t, ts, folk, day);
            return "wedding " + a.Name + "+" + b.Name + " guests=" + guests.Count + " rows=" + ts.Gatherings.Count;
        }
    }
}
