// NPC Minds - raising the alarm for the town. "I will shout for the guards" said by someone who has nothing against
// the player is not a hostile reaction: they run for the watch when a foe is in the street, or go and tell the watch
// of the bandits, killers or trouble they were told about - and the watch really walks extra rounds.
// Reason: call_guards was only ever the NPC turning the watch on the player; at any friendlier opinion it was dropped
// in silence, so a man who twice promised to call the watch about bandits did nothing at all.
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using System;

namespace NpcMinds
{
    public static class NpcAlarm
    {
        const float ThreatRange = 40f;
        const int ExtraWatchDays = 2, RecordDays = 3;
        static readonly Regex Bandits = new Regex(@"\bbandit|\brobber|\bhighwaym", RegexOptions.IgnoreCase);
        static readonly Regex Thieves = new Regex(@"\bthie(f|ves)|\bburglar|\bpickpocket", RegexOptions.IgnoreCase);
        static readonly Regex Killers = new Regex(@"\bkill|\bmurder|\bslaughter|\bdead\b|\bbodies\b|\bblood", RegexOptions.IgnoreCase);
        static readonly Regex Beasts = new Regex(@"\bmonster|\bbeast|\bwolf|\bwolves|\brats?\b|\bbats?\b|\bdaedr|\bundead|\bskeleton|\bzombie|\bvampire", RegexOptions.IgnoreCase);
        static readonly Dictionary<string, int> reported = new Dictionary<string, int>();

        public static void Reset()
        {
            reported.Clear();
        }

        /// <summary>F-market-road heal: allow a second ForNews the same day after RoadNeed already told.</summary>
        public static void ClearToldToday()
        {
            reported.Clear();
        }

        /// <summary>The nearest hostile foe in the street (not the watch), whoever it is fighting, or null.</summary>
        public static NpcSurroundings.Foe Threat()
        {
            int allies;
            foreach (NpcSurroundings.Foe f in NpcSurroundings.Scan(out allies))
                if (!f.Watch && f.Distance <= ThreatRange)
                    return f;
            return null;
        }

        /// <summary>A call for the watch meant for the town: they hold nothing against the player and are not threatened by them.</summary>
        public static bool ForTown(NpcProfile p, NpcReply r)
        {
            return p.Disposition > NpcReactions.GuardsOpinion && r.Hostility < 2 && !NpcReactions.Pending && !NpcRescue.Pending;
        }

        static readonly Regex WatchWords = new Regex(@"\b(watch|guards?|guardsmen|captain)\b", RegexOptions.IgnoreCase);
        static readonly Regex WarnWords = new Regex(@"\b(warn|alert|tell)\b", RegexOptions.IgnoreCase);

        /// <summary>
        /// The NPC promised to warn a townsperson, not the watch. Reason: "I will go alone to warn Barborya" came back
        /// as call_guards, the watch was told about "the beasts prowling the town" and the errand to Barborya never began.
        /// </summary>
        public static bool ToPerson(NpcProfile p, NpcReply r, string playerLine)
        {
            string say = r.Say ?? "", asked = playerLine ?? "";
            // Reason: "I'll tell her quick" names nobody, and a reply the game corrected has no warning in it at all -
            // the player's own "warn Barborya" says who the warning is for.
            bool saysWarn = !WatchWords.IsMatch(say) && WarnWords.IsMatch(say);
            bool askedWarn = !WatchWords.IsMatch(asked) && WarnWords.IsMatch(asked);
            NpcProfile t = saysWarn ? NpcPlanDeeds.Named(p.Region, p.Town, say, p.Key) : null;
            // Reason: "I'll go to warn Vannolda... be ready to tell the guards if they ask" - the promised deed itself
            // decides who is warned; the watch named in a side remark is not who she goes to.
            string vow = NpcPlanner.Vow(say);
            if (t == null && WarnWords.IsMatch(vow) && !WatchWords.IsMatch(vow))
            {
                t = NpcPlanDeeds.Named(p.Region, p.Town, vow, p.Key);
                if (t == null && askedWarn)
                    t = NpcPlanDeeds.Named(p.Region, p.Town, asked, p.Key);
            }
            if (t == null && askedWarn && !WatchWords.IsMatch(say))
                t = NpcPlanDeeds.Named(p.Region, p.Town, asked, p.Key);
            bool to = t != null && t.Occupation != "guard";
            // #region agent log
            NpcHandover.Dbg("H162", "warn a person, not the watch", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"target\":" + NpcHandover.Q(t != null ? t.Name : "") +
                ",\"toPerson\":" + NpcHandover.B(to) + "}");
            // #endregion
            return to;
        }

        /// <summary>
        /// The NPC agreed to call the watch for the town, not against the player. A foe in sight: they run and fetch
        /// the watch, who fight it. None: they go and tell the watch. Returns the line for the talk window.
        /// </summary>
        public static string Raise(NpcProfile p, NpcTarget here, string words)
        {
            NpcSurroundings.Foe foe = Threat();
            string line = foe != null ? NpcRescue.Alarm(p, here, foe.Name) : "";
            // #region agent log
            NpcHandover.Dbg("H129", "alarm raised", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"foe\":" + NpcHandover.Q(foe != null ? foe.Name : "") +
                ",\"fetched\":" + NpcHandover.B(line.Length > 0) + ",\"disp\":" + p.Disposition + "}");
            // #endregion
            return line.Length > 0 ? line : Report(p, words, "promise");
        }

        /// <summary>A plan's owner reaches the watch: the same real report (extra rounds, memory, town event), as a HUD line.</summary>
        public static string ForPlan(NpcProfile owner, string words)
        {
            return Report(owner, words, "promise").Trim('(', ')').Replace(" hurries off to tell ", " told ").Replace(" will walk ", " walks ");
        }

        /// <summary>F-claim-watch: believer tells the watch from town talk (not a stranger promise).</summary>
        public static string ForBelief(NpcProfile p, string words)
        {
            return Report(p, words, "belief");
        }

        /// <summary>F-news-truth: watch told because regional news arrived (not a local claim).</summary>
        public static string ForNews(NpcProfile p, string words)
        {
            return Report(p, words, "news");
        }

        static string Report(NpcProfile p, string words, string whyKind)
        {
            TownState t = NpcWorldStore.Town(p.Region, p.Town);
            TownSim ts = NpcSimStore.Town(p.Region, p.Town);
            int day = NpcProfileStore.CurrentDay();
            string about = About(words, t, ts);
            int last;
            // Reason: the watch is told once a day; a second promise the same day is the same report, not more rounds.
            if (reported.TryGetValue(t.Key, out last) && last == day)
                return "(" + p.Name + " has already told the watch about " + about + " today.)";
            reported[t.Key] = day;
            ts.GuardFund = Mathf.Max(ts.GuardFund, ExtraWatchDays);
            LifeState l = NpcSimStore.Life(p);
            l.Doing = "telling the watch about " + about;
            // Reason: F-claim-watch / F-news-truth - provenance must match how the word arrived.
            if (whyKind == "news")
            {
                l.Why = "word reached them from another town";
                NpcProfileStore.AddMemory(p, "I went to the city watch about " + about +
                    ", because word reached us from another town.");
                // Reason: F-watch-caution - telling the watch from road word must raise caution like prepare.
                NpcPlanReach.HeedWarning(p, "word from another town");
            }
            else if (whyKind == "belief")
            {
                l.Why = "they believed a claim going around town";
                NpcProfileStore.AddMemory(p, "I went to the city watch about " + about +
                    ", because I believed a claim going around town.");
                // Reason: F-watch-caution - belief tellers learn wariness, not only fund the watch.
                NpcPlanReach.HeedWarning(p, "a claim going around town");
            }
            else
            {
                l.Why = "they promised the stranger";
                NpcProfileStore.AddMemory(p, "I went to the city watch about " + about +
                    ", as I promised the stranger.");
            }
            // Reason: F-news-watchneed - bandit watch-tell plants the same watch lesson street blood does.
            if ((whyKind == "news" || whyKind == "belief") && Bandits.IsMatch(about) &&
                !NpcLessonChoice.WantsWatch(l))
            {
                string plant = whyKind == "news"
                    ? "Word of bandits reached us - the town needs more of the watch, and people willing to stand with it."
                    : "Talk of bandits went around town - the town needs more of the watch, and people willing to stand with it.";
                NpcSimStore.Lesson(l, plant);
            }
            // Reason: F-road-news - bandit word must tip RoadScore like a real road cut-off.
            if ((whyKind == "news" || whyKind == "belief") && Bandits.IsMatch(about))
                NpcSimStore.Remember(ts, "crisis",
                    "Bandits cut off the road and the market went empty.", p.Name);
            NpcWorldStore.AddEvent(t, p.Name + " went to the city watch about " + about + " - the watch walks extra rounds in " + p.Town + ".");
            NpcSimStore.Remember(ts, "watch", p.Name + " told the watch about " + about + ".", p.Name);
            NpcSimStore.MarkDirty();
            // #region agent log
            NpcHandover.Dbg("H129", "watch told", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"about\":" + NpcHandover.Q(about) + ",\"guardFund\":" + ts.GuardFund + "}");
            // #endregion
            return "(" + p.Name + " hurries off to tell the city watch about " + about + ". The watch will walk extra rounds for " + ExtraWatchDays + " days.)";
        }

        /// <summary>
        /// What the watch is told about, from the talk, the street or the road. Reason: "went to the watch about the bandits"
        /// read as town history that bandits had come, when the only source was the stranger's word - a threat the town has
        /// no record of stays the stranger's claim.
        /// </summary>
        static string About(string words, TownState t, TownSim ts)
        {
            words = words ?? "";
            if (Bandits.IsMatch(words)) return Claim("the bandits", Bandits, t);
            if (Thieves.IsMatch(words)) return Claim("the thieves", Thieves, t);
            if (NpcStreetViolence.Recent(ts.Town)) return "the killing in the streets";
            if (Killers.IsMatch(words)) return Claim("the killing in the streets", Killers, t);
            if (Beasts.IsMatch(words)) return Claim(BeastsAt(words), Beasts, t);
            if (!string.IsNullOrEmpty(ts.Blocked)) return ts.Blocked;
            return "the trouble the stranger spoke of";
        }

        static readonly Regex BeastNoun = new Regex(@"\b(monsters?|beasts?|wolf|wolves|rats?|bats?|daedra|undead|skeletons?|zombies?|vampires?)\b", RegexOptions.IgnoreCase);
        static readonly Regex AtPlace = new Regex(@"\b(?:at|in|near|by) (the [A-Z][\w']*(?: [A-Z][\w']*)*)");

        /// <summary>
        /// The creature and place that were named. Reason: "skeletons at the Woodwing Graveyard" was told to the watch as
        /// "the beasts prowling the town" - a different threat in a different place than the one agreed.
        /// </summary>
        static string BeastsAt(string words)
        {
            Match m = BeastNoun.Match(words);
            if (!m.Success)
                return "the beasts prowling the town";
            string near = words.Substring(m.Index, Mathf.Min(60, words.Length - m.Index));
            Match at = AtPlace.Match(near);
            // Reason: "...then we go to the Woodwing Graveyard and fight the skeletons" names the place before the beasts;
            // "the skeletons about the town" was told instead, read as "about the skeletons about the town".
            string place = at.Success ? at.Groups[1].Value : null;
            if (place == null)
            {
                NpcWorldPlaces.Place real = NpcWorldPlaces.ByName(words);
                if (real != null)
                    place = real.Name.StartsWith("The ") ? "the " + real.Name.Substring(4) : real.Name;
            }
            return "the " + m.Value.ToLowerInvariant() + (place != null ? " at " + place : "");
        }

        static string Claim(string what, Regex kind, TownState t)
        {
            int since = NpcProfileStore.CurrentDay() - RecordDays;
            for (int i = t.Journal.Count - 1; i >= 0 && NpcSaveWorld.DayOf(t.Journal[i]) >= since; i--)
                if (kind.IsMatch(t.Journal[i]) && !t.Journal[i].Contains(" went to the city watch about "))
                    return what;
            return what + " the stranger spoke of";
        }

        /// <summary>T1.04: BeastsAt keeps creature + place instead of "beasts prowling the town".</summary>
        public static string TestBeastsNaming()
        {
            string named = BeastsAt("warn the watch about the skeletons at the Woodwing Graveyard, then fight");
            bool place = named.IndexOf("skeleton", System.StringComparison.OrdinalIgnoreCase) >= 0 &&
                         named.IndexOf("Woodwing", System.StringComparison.OrdinalIgnoreCase) >= 0;
            // Reason: any BeastNoun hit returns "the <noun>"; the prowling fallback is only when no noun matched.
            string vague = BeastsAt("trouble the stranger spoke of near the gate");
            bool fallback = vague.IndexOf("beasts prowling", System.StringComparison.OrdinalIgnoreCase) >= 0;
            bool ok = place && fallback;
            return "beasts place=" + place + " fallback=" + fallback + " named=" + named + " ok=" + ok;
        }

        /// <summary>H257: unverified bandit talk stays "the stranger spoke of"; a journal hit is bare fact.</summary>
        public static string TestClaimWording(TownState t, TownSim ts)
        {
            if (t == null || ts == null)
                return "need town";
            if (t.Journal == null)
                t.Journal = new List<string>();
            var snap = new List<string>(t.Journal);
            t.Journal.Clear();
            string soft = About("bandits near the gate", t, ts);
            bool softOk = soft.IndexOf("stranger spoke of", StringComparison.Ordinal) >= 0;
            t.Journal.Add(NpcProfileStore.CurrentDay() + "|Bandits robbed a merchant on the road.");
            string hard = About("bandits near the gate", t, ts);
            bool hardOk = hard == "the bandits";
            t.Journal.Clear();
            t.Journal.AddRange(snap);
            bool ok = softOk && hardOk;
            string result = "softOk=" + softOk + " hardOk=" + hardOk + " soft=" + soft + " hard=" + hard + " ok=" + ok;
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "claim_test.txt"), result);
            }
            catch { }
            return result;
        }
    }
}
