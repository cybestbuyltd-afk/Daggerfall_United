// NPC Minds - local customs (T5.15): each town's history shapes priorities (safety, food, building, law, feast)
// and a named local observance. Customs differ between towns; they bias council proposals and public works.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcCustoms
    {
        public const string Safety = "safety", Food = "food", Build = "build", Law = "law", Feast = "feast";
        static readonly string[] Order = { Safety, Food, Build, Law, Feast };

        /// <summary>Each day: refresh priorities from history; maybe schedule the local observance.</summary>
        public static void Day(TownState t, TownSim ts, List<NpcProfile> folk, int day, System.Random rng)
        {
            if (t == null || ts == null)
                return;
            Refresh(ts, day);
            MaybeObserve(t, ts, folk, day, rng);
            // Reason: F-game-gather — CONNECT games need a real schedule, not only wedding/funeral.
            NpcGathering.MaybeGame(t, ts, folk, day, rng);
            NpcSimStore.MarkDirty();
        }

        /// <summary>Rebuild Custom rows from remembered history (weighted counts).</summary>
        public static void Refresh(TownSim ts, int day)
        {
            if (ts == null)
                return;
            if (ts.Customs == null)
                ts.Customs = new List<string>();
            int safety = 0, food = 0, build = 0, law = 0, feast = 0;
            if (ts.History != null)
                foreach (string h in ts.History)
                {
                    if (h == null) continue;
                    if (h.Contains("|defence|") || h.Contains("bandit") || h.Contains("raid")) safety += 3;
                    if (h.Contains("famine") || h.Contains("hungry") || h.Contains("ran out of food")) food += 3;
                    if (h.Contains("|built|") || h.Contains("houses") || h.Contains("granary")) build += 2;
                    if (h.Contains("|crime|") || h.Contains("stole") || h.Contains("killed in the streets")) law += 3;
                    if (h.Contains("|elected|") || h.Contains("feast") || h.Contains("festival")) feast += 1;
                    if (h.Contains("fire") || h.Contains("well") || h.Contains("bridge")) build += 1;
                }
            if (ts.Festivals != null)
                feast += ts.Festivals.Count * 2;
            if (NpcPublicWorks.Has(ts, NpcPublicWorks.Watchhouse)) safety += 2;
            if (NpcPublicWorks.Has(ts, NpcPublicWorks.Granary)) food += 2;
            // Reason: every town needs a baseline so empty history is not all-zero silence.
            safety = Mathf.Max(1, safety); food = Mathf.Max(1, food); build = Mathf.Max(1, build);
            law = Mathf.Max(1, law); feast = Mathf.Max(1, feast);
            ts.Customs.Clear();
            ts.Customs.Add(Safety + "|" + safety);
            ts.Customs.Add(Food + "|" + food);
            ts.Customs.Add(Build + "|" + build);
            ts.Customs.Add(Law + "|" + law);
            ts.Customs.Add(Feast + "|" + feast);
            if (string.IsNullOrEmpty(ts.CustomName))
                ts.CustomName = NameFor(ts, Top(ts));
            NpcHandover.Dbg("H223", "customs", "{\"town\":" + NpcHandover.Q(ts.Town) +
                ",\"top\":" + NpcHandover.Q(Top(ts)) + ",\"name\":" + NpcHandover.Q(ts.CustomName) +
                ",\"safety\":" + safety + ",\"food\":" + food + ",\"build\":" + build +
                ",\"law\":" + law + ",\"feast\":" + feast + "}");
        }

        /// <summary>Highest-weighted custom kind for this town.</summary>
        public static string Top(TownSim ts)
        {
            string best = Safety;
            int hi = -1;
            foreach (string kind in Order)
            {
                int w = Weight(ts, kind);
                if (w > hi) { hi = w; best = kind; }
            }
            return best;
        }

        public static int Weight(TownSim ts, string kind)
        {
            if (ts == null || ts.Customs == null || string.IsNullOrEmpty(kind))
                return 1;
            foreach (string r in ts.Customs)
            {
                if (r == null || !r.StartsWith(kind + "|")) continue;
                int w;
                if (int.TryParse(r.Substring(kind.Length + 1), out w))
                    return w;
            }
            return 1;
        }

        /// <summary>Bias for council/public-works proposals: higher = this kind fits the town's customs.</summary>
        public static int Lean(TownSim ts, string kind)
        {
            return Weight(ts, kind) * 3;
        }

        /// <summary>F-observance-host: among able folk, prefer Generosity + OfficeRep (not first Find).</summary>
        public static NpcProfile AmongHosts(List<NpcProfile> folk)
        {
            if (folk == null)
                return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || !SocietySim.CanAct(p))
                    continue;
                LifeState l = NpcSimStore.Life(p);
                int score = l.Generosity * 2 + NpcOfficial.OfficeRep(p);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = p;
                }
            }
            return best;
        }

        static void MaybeObserve(TownState t, TownSim ts, List<NpcProfile> folk, int day, System.Random rng)
        {
            if (folk == null || rng == null || string.IsNullOrEmpty(ts.CustomName))
                return;
            // Reason: once a year on a day derived from the custom name - not every week.
            int mark = Mathf.Abs((ts.CustomName ?? ts.Town).GetHashCode()) % 360;
            if (day % 360 != mark || rng.Next(3) != 0)
                return;
            if (ts.Gatherings != null && ts.Gatherings.Exists(g => g != null && g.StartsWith("observance|")))
                return;
            // Reason: F-observance-host — first CanAct ignored Generosity and civic standing.
            NpcProfile host = AmongHosts(folk);
            if (host == null)
                return;
            if (ts.Gatherings == null)
                ts.Gatherings = new List<string>();
            // Format matches NpcGathering: kind|day|place|guestNames;...|hostKey
            // Reason: F-observance-guest — first CanAct guests ignored lean to the host.
            string guests = "";
            int n = 0;
            var done = new List<string>();
            while (n < 5)
            {
                NpcProfile p = AmongGuests(folk, host, done);
                if (p == null)
                    break;
                done.Add(p.Key);
                guests += p.Name + ";";
                n++;
            }
            ts.Gatherings.Add("observance|" + day + "|" + ts.CustomName + "|" + guests + "|" + host.Key);
            NpcWorldStore.AddEvent(t, t.Town + " keeps " + ts.CustomName + " - folk gather for the local observance.");
            NpcHandover.Dbg("H223", "observance", "{\"town\":" + NpcHandover.Q(t.Town) +
                ",\"name\":" + NpcHandover.Q(ts.CustomName) + ",\"guests\":" + n + "}");
        }

        /// <summary>F-observance-guest: among able folk, prefer warm BallotLean to the host.</summary>
        public static NpcProfile AmongGuests(List<NpcProfile> folk, NpcProfile host, List<string> done)
        {
            if (folk == null || host == null)
                return null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            for (int i = 0; i < folk.Count; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || p == host || !SocietySim.CanAct(p))
                    continue;
                if (done != null && done.Contains(p.Key))
                    continue;
                int score = NpcTiesRich.BallotLean(p, host) + NpcTiesRich.BallotLean(host, p);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = p;
                }
            }
            return best;
        }

        static string NameFor(TownSim ts, string top)
        {
            switch (top)
            {
                case Safety: return "the Watch-night of " + ts.Town;
                case Food: return "the Harvest Blessing of " + ts.Town;
                case Build: return "the Founders' Workday of " + ts.Town;
                case Law: return "the Assize Day of " + ts.Town;
                default: return "the Remembrance of " + ts.Town;
            }
        }

        /// <summary>Seed two history shapes and show different tops for verification (T5.15).</summary>
        public static string TestCustoms(TownState t, TownSim ts, int day)
        {
            if (t == null || ts == null)
                return "need town";
            if (ts.History == null)
                ts.History = new List<string>();
            // Reason: acceptance uses a clean slate - real Gothway history would drown the seed.
            var saved = new List<string>(ts.History);
            string savedName = ts.CustomName ?? "";
            ts.History.Clear();
            ts.CustomName = "";
            ts.History.Add(day + "|defence|bandits driven from the road|Hero");
            ts.History.Add(day + "|crime|someone was killed in the streets|");
            ts.History.Add(day + "|defence|raiders turned away|Hero");
            Refresh(ts, day);
            string a = Top(ts);
            string nameA = ts.CustomName;
            ts.History.Clear();
            ts.CustomName = "";
            ts.History.Add(day + "|note|famine gripped the market|");
            ts.History.Add(day + "|note|people went hungry when food ran out|");
            ts.History.Add(day + "|note|the harvest failed and famine returned|");
            Refresh(ts, day);
            string b = Top(ts);
            string nameB = ts.CustomName;
            bool differ = a != b && a == Safety && b == Food;
            ts.History.Clear();
            ts.History.AddRange(saved);
            ts.CustomName = savedName;
            Refresh(ts, day);
            NpcSimStore.MarkDirty();
            NpcHandover.Dbg("H223", "customs test", "{\"a\":" + NpcHandover.Q(a) + ",\"b\":" + NpcHandover.Q(b) +
                ",\"differ\":" + NpcHandover.B(differ) + ",\"nameA\":" + NpcHandover.Q(nameA) +
                ",\"nameB\":" + NpcHandover.Q(nameB) + "}");
            return "a=" + a + " b=" + b + " differ=" + differ + " nameA=" + nameA + " nameB=" + nameB;
        }
    }
}
