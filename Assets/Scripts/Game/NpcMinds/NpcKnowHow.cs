// NPC Minds - know-how: what a person has found works and what does not, kept as counts per kind of thing and place
// ("trade|Ashford": sold well 3 times, robbed once). Unlike lessons (words for the AI) these numbers steer real
// choices: which town a trader takes the wares to, and whether they pay a guard for the road. What they lived counts
// fully; what a friend told them counts half and stays marked as heard, so it is never told as seen.
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcKnowHow
    {
        const int MaxKnow = 16, GuardFee = 12, GuardSkill = 35, MaxCaravan = 2;

        // Reason: one string per entry keeps the saved shape plain: "kind|place|good|bad|heardGood|heardBad|day".
        class Entry
        {
            public string Kind, Place;
            public int Good, Bad, HeardGood, HeardBad, Day;
        }

        static Entry Parse(string s)
        {
            string[] f = s.Split('|');
            if (f.Length < 7)
                return null;
            var e = new Entry { Kind = f[0], Place = f[1] };
            int.TryParse(f[2], out e.Good); int.TryParse(f[3], out e.Bad);
            int.TryParse(f[4], out e.HeardGood); int.TryParse(f[5], out e.HeardBad); int.TryParse(f[6], out e.Day);
            return e;
        }

        static string Join(Entry e)
        {
            return e.Kind + "|" + e.Place + "|" + e.Good + "|" + e.Bad + "|" + e.HeardGood + "|" + e.HeardBad + "|" + e.Day;
        }

        static Entry Find(LifeState l, string kind, string place, out int at)
        {
            for (at = 0; at < l.Know.Count; at++)
            {
                Entry e = Parse(l.Know[at]);
                if (e != null && e.Kind == kind && e.Place == place)
                    return e;
            }
            at = -1;
            return null;
        }

        static void Put(LifeState l, string kind, string place, bool good, bool heard)
        {
            if (string.IsNullOrEmpty(kind) || string.IsNullOrEmpty(place))
                return;
            int at;
            Entry e = Find(l, kind, place, out at) ?? new Entry { Kind = kind, Place = place };
            if (heard) { if (good) e.HeardGood++; else e.HeardBad++; }
            else { if (good) e.Good++; else e.Bad++; }
            e.Day = NpcProfileStore.CurrentDay();
            if (at >= 0)
                l.Know.RemoveAt(at);
            l.Know.Add(Join(e));
            // Reason: the newest stays at the end; the oldest, least-used know-how is what fades first.
            while (l.Know.Count > MaxKnow)
                l.Know.RemoveAt(0);
            NpcSimStore.MarkDirty();
        }

        /// <summary>They did it themselves and saw how it went.</summary>
        public static void Lived(LifeState l, string kind, string place, bool good)
        {
            Put(l, kind, place, good, false);
        }

        /// <summary>
        /// How far they trust doing this there: 0.5 when they know nothing, towards 1 when it went well, towards 0 when it
        /// went badly. Heard outcomes weigh half.
        /// </summary>
        public static float Trust(LifeState l, string kind, string place)
        {
            int at;
            Entry e = Find(l, kind, place, out at);
            if (e == null)
                return 0.5f;
            float good = e.Good + e.HeardGood * 0.5f, bad = e.Bad + e.HeardBad * 0.5f;
            return (good + 1f) / (good + bad + 2f);
        }

        static readonly System.Text.RegularExpressions.Regex SoldIn = new System.Text.RegularExpressions.Regex(@"^I sold my wares in (.+) for \d+ gold\.");
        static readonly System.Text.RegularExpressions.Regex RobbedTo = new System.Text.RegularExpressions.Regex(@"^Bandits robbed me on the way to (.+?)\. ");

        /// <summary>
        /// Once, for traders who travelled before know-how existed: their own trip memories become counts.
        /// Reason: otherwise a trader robbed twice would choose roads as if they had never left town.
        /// </summary>
        public static void SeedTrade(NpcProfile p, LifeState l)
        {
            if (l.Know.Count > 0)
                return;
            foreach (string m in p.Memories)
            {
                System.Text.RegularExpressions.Match s = SoldIn.Match(m), r = RobbedTo.Match(m);
                if (s.Success)
                    Put(l, "trade", s.Groups[1].Value, true, false);
                else if (r.Success)
                    Put(l, "trade", r.Groups[1].Value, false, false);
            }
            if (l.Know.Count == 0 && !string.IsNullOrEmpty(l.AvoidTown))
                Put(l, "trade", l.AvoidTown, false, false);
            // #region agent log
            if (l.Know.Count > 0)
                NpcHandover.Dbg("H134", "know-how seeded", "{\"who\":" + NpcHandover.Q(p.Name) + ",\"know\":" + NpcHandover.Q(string.Join(";", l.Know.ToArray())) + "}");
            // #endregion
        }

        /// <summary>Times this went badly for them, anywhere (firsthand only).</summary>
        public static int BadTimes(LifeState l, string kind)
        {
            int n = 0;
            foreach (string s in l.Know)
            {
                Entry e = Parse(s);
                if (e != null && e.Kind == kind)
                    n += e.Bad;
            }
            return n;
        }

        /// <summary>
        /// A town for the trip, weighed by what they know: places that paid draw them back, places where it went wrong
        /// are left alone (the warier they are, the less risk they take), and the curious try somewhere new.
        /// </summary>
        public static NpcWorldMap.Town PickTown(LifeState l, string kind, List<NpcWorldMap.Town> towns, System.Random rng)
        {
            float floor = l.Caution >= 60 ? 0.4f : 0.25f, total = 0f;
            var weights = new List<float>();
            foreach (NpcWorldMap.Town x in towns)
            {
                int at;
                bool known = Find(l, kind, x.Name, out at) != null;
                float trust = Trust(l, kind, x.Name);
                // Reason: with trust² + curiosity/200 a town that paid (0.44) scored below an unknown one (0.47), so
                // nobody went back to good buyers. Now an unknown town weighs 1-2 by curiosity and one good trip 1.8.
                float w = trust < floor ? 0f : trust * trust * 4f + (known ? 0f : l.Curiosity / 100f);
                weights.Add(w);
                total += w;
            }
            // #region agent log
            var dbg = new StringBuilder();
            for (int i = 0; i < towns.Count; i++)
                dbg.Append(towns[i].Name).Append('=').Append(weights[i].ToString("0.00")).Append(';');
            NpcHandover.Dbg("H134", "trip choice", "{\"kind\":" + NpcHandover.Q(kind) + ",\"weights\":" + NpcHandover.Q(dbg.ToString()) + ",\"know\":" + l.Know.Count + "}");
            // #endregion
            if (total <= 0f)
                return null;
            float roll = (float)rng.NextDouble() * total;
            for (int i = 0; i < towns.Count; i++)
            {
                roll -= weights[i];
                if (roll <= 0f && weights[i] > 0f)
                    return towns[i];
            }
            return towns[towns.Count - 1];
        }

        /// <summary>
        /// A trader who was robbed before (or is very wary) pays a guard or adventurer of the town to walk with the
        /// wares. Real coin changes hands; null when nobody is free or they cannot pay.
        /// </summary>
        public static NpcProfile HireGuard(NpcProfile p, LifeState l, List<NpcProfile> folk)
        {
            // Reason: T3.09 - a robbed/prepare lesson hires a guard even when caution alone would not.
            if (p.Gold < GuardFee || (BadTimes(l, "trade") == 0 && l.Caution < 70 && !NpcLessonChoice.WantsGuard(l)))
                return null;
            // Reason: F-trade-guard — Skill-only pick ignored BallotLean trust to the trader.
            NpcProfile best = NpcTradeGuardPick.Among(p, folk);
            if (best == null)
                return null;
            p.Gold -= GuardFee;
            best.Gold += GuardFee;
            // Reason: only someone who really was robbed may remember it as the reason; the wary just play safe.
            NpcProfileStore.AddMemory(p, "I paid " + best.Name + " " + GuardFee + " gold to guard my wares on the road - " +
                (BadTimes(l, "trade") > 0 ? "I will not be robbed again." : "better safe than robbed."));
            NpcProfileStore.AddMemory(best, p.Name + " paid me " + GuardFee + " gold to guard their wares on the road.");
            // #region agent log
            NpcHandover.Dbg("H134", "guard hired", "{\"trader\":" + NpcHandover.Q(p.Name) + ",\"guard\":" + NpcHandover.Q(best.Name) + ",\"fee\":" + GuardFee + ",\"badTrips\":" + BadTimes(l, "trade") + ",\"caution\":" + l.Caution + "}");
            // #endregion
            return best;
        }

        /// <summary>In a tale, one of the teller's own outcomes passes to the listener as something heard.</summary>
        public static string Pass(LifeState from, LifeState to, System.Random rng)
        {
            var lived = new List<Entry>();
            foreach (string s in from.Know)
            {
                Entry e = Parse(s);
                if (e != null && e.Good + e.Bad > 0)
                    lived.Add(e);
            }
            if (lived.Count == 0)
                return null;
            Entry pick = lived[rng.Next(lived.Count)];
            bool good = pick.Good >= pick.Bad;
            Put(to, pick.Kind, pick.Place, good, true);
            return Phrase(pick.Kind, pick.Place, good);
        }

        static string Phrase(string kind, string place, bool good)
        {
            if (kind == "trade")
                return good ? "selling in " + place + " pays" : "the road to " + place + " is dangerous for traders";
            if (kind == "escort")
                return good ? "guarding wagons to " + place + " is safe work" : "guarding wagons to " + place + " is risky";
            return (good ? "it went well " : "it went badly ") + "with " + kind + " in " + place;
        }

        /// <summary>Prompt line: the know-how they hold, firsthand and heard kept apart.</summary>
        public static void Describe(StringBuilder sb, LifeState l)
        {
            var own = new List<string>();
            var heard = new List<string>();
            for (int i = l.Know.Count - 1; i >= 0 && own.Count + heard.Count < 4; i--)
            {
                Entry e = Parse(l.Know[i]);
                if (e == null)
                    continue;
                if (e.Good + e.Bad > 0)
                    own.Add(Phrase(e.Kind, e.Place, e.Good >= e.Bad) + " (" + e.Good + " good, " + e.Bad + " bad)");
                else
                    heard.Add(Phrase(e.Kind, e.Place, e.HeardGood >= e.HeardBad));
            }
            if (own.Count > 0)
                sb.Append("From your own experience: ").Append(string.Join("; ", own.ToArray())).Append(".\n");
            if (heard.Count > 0)
                sb.Append("You only heard from others (say so): ").Append(string.Join("; ", heard.ToArray())).Append(".\n");
        }

        public static bool Guarded(LifeState l)
        {
            return !string.IsNullOrEmpty(l.Escort);
        }

        public static int RobPercent(int basePercent, LifeState l)
        {
            // Reason: bandits pick on the lone wagon - every fellow trader on the road splits the risk.
            int p = basePercent / (1 + Mathf.Max(0, l.Caravan));
            return Guarded(l) ? Mathf.Max(1, p / 3) : Mathf.Max(1, p);
        }

        /// <summary>
        /// A trader sets off for a town: others with wares who have a reason to want company (robbed before, wary, or
        /// they know - or heard - that town pays) come along. Returns who joined (they still have to Leave).
        /// </summary>
        public static List<NpcProfile> Caravan(NpcProfile lead, string town, List<NpcProfile> folk, System.Func<NpcProfile, bool> trader)
        {
            var joined = new List<NpcProfile>();
            // Reason: F-caravan-mate — foreach took first MaxCaravan; Rank prefers Ambition+goods.
            List<NpcProfile> ranked = NpcCaravanMatePick.Rank(lead, town, folk, trader);
            for (int i = 0; i < ranked.Count && joined.Count < MaxCaravan; i++)
                joined.Add(ranked[i]);
            return joined;
        }
    }
}
