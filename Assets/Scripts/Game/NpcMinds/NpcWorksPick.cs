// NPC Minds - smarter council works: score every real need and put the highest before the vote.
// Adds town hall, cistern and guild hall as buildable public works that change the town when done.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcWorksPick
    {
        public const string Hall = "hall", Cistern = "cistern", Guildhall = "guildhall", Fountain = "fountain";
        const int HallCost = 200, CisternCost = 170, GuildCost = 190, FountainCost = 140;

        /// <summary>True for polity works (also registered on NpcPublicWorks.IsTown).</summary>
        public static bool IsPolity(string kind)
        {
            return kind == Hall || kind == Cistern || kind == Guildhall || kind == Fountain;
        }

        /// <summary>Score needs, pick the top one the purse can save for, and put it before the council.</summary>
        public static bool Propose(TownState t, TownSim ts, List<NpcProfile> folk, NpcProfile by, int day)
        {
            NpcPublicWorks.CountHomes(ts, folk.Count);
            // Reason: only an active build, an open works vote, or saving coin blocks the next pick -
            // finished works must not freeze the council for a week (H255).
            if (ts.Projects.Exists(x => NpcPublicWorks.IsTown(x) && x.Status == "building") ||
                ts.Motions.Exists(m => m.Status == "saving" || (m.Kind == "works" && m.Status == "open")))
                return false;
            string custom = NpcCustoms.Top(ts);
            int kills = StreetKillings(ts);
            var opts = new List<Need>();
            // Reason: each option is a real town need with a score; the council takes the cleverest first.
            Add(opts, NpcPublicWorks.Watchhouse, WatchScore(ts, custom, kills, folk), 240,
                "Build a watch house in " + t.Town + " so the watch is always near (" + 240 + " gold)",
                kills + " people were killed in the streets of " + t.Town);
            Add(opts, NpcPublicWorks.TownHouse, HouseScore(ts, folk, custom), 260,
                "Build new houses at the edge of " + t.Town + " so more people can settle (" + 260 + " gold)",
                "every home in " + t.Town + " is taken");
            // Reason: keep-improve-67 / OT-D2 - dirt-side need gets a feasible surface+cost proposal, not a flat 220.
            int dirtNeed = NpcTownRoads.UnpavedCount(t.Region, t.Town, ts);
            int roadHave = NpcTownRoads.RoadCount(ts);
            Project dirtPick = dirtNeed > roadHave ? NpcTownRoads.PickNeed(t.Region, t.Town, ts) : null;
            RoadPlan roadPlan = dirtPick != null ? NpcTownRoads.Propose(t.Region, t.Town, ts, dirtPick) : null;
            int roadCost = roadPlan != null && roadPlan.Feasible ? roadPlan.Cost : 220;
            string roadWhy = dirtNeed > roadHave
                ? dirtNeed + " buildings stand on dirt without a paved way"
                : "travellers were robbed on the road";
            string roadText;
            if (roadPlan != null && roadPlan.Feasible && dirtPick != null)
                roadText = "Lay a " + roadPlan.Surface + " to " + dirtPick.Name + " in " + t.Town + " (" + roadCost + " gold)";
            else if (dirtNeed > roadHave)
                roadText = "Pave and light a road to the dirt plots where new buildings stand in " + t.Town + " (" + roadCost + " gold)";
            else
                roadText = "Pave and light the road out of " + t.Town + " so the wagons and traders are safe (" + roadCost + " gold)";
            Add(opts, NpcPublicWorks.Road, RoadScore(t.Region, t.Town, ts, folk), roadCost, roadText, roadWhy);
            Add(opts, NpcPublicWorks.Granary, GranaryScore(ts, custom), 200,
                "Build a town granary to keep the good harvests for lean days (" + 200 + " gold)",
                custom == NpcCustoms.Food ? "the town keeps the Harvest Blessing" : "the market ran empty");
            Add(opts, NpcPublicWorks.Market, MarketScore(ts, folk, custom), 180,
                "Raise a town market in " + t.Town + " so traders and farmers meet (" + 180 + " gold)",
                "the town needs a place for trade");
            Add(opts, NpcPublicWorks.Farm, FarmScore(ts, custom), 150,
                "Clear town farmland outside " + t.Town + " so the fields feed the market (" + 150 + " gold)",
                "the town must grow its own food");
            Add(opts, Hall, HallScore(ts, custom), HallCost,
                "Raise a town hall in " + t.Town + " where the council meets the people (" + HallCost + " gold)",
                "the town needs a place for open council");
            Add(opts, Cistern, CisternScore(ts), CisternCost,
                "Build a stone cistern so " + t.Town + " keeps clean water (" + CisternCost + " gold)",
                "the town well is failing or water runs short");
            Add(opts, Guildhall, GuildScore(ts, folk), GuildCost,
                "Raise a guild hall so crafts and apprentices have a home (" + GuildCost + " gold)",
                "trades need a hall for masters and learners");
            Add(opts, Fountain, FountainScore(ts, custom), FountainCost,
                "Raise a town fountain where folk gather and drink (" + FountainCost + " gold)",
                "the square needs a place for meetings and clean water");
            string hero, deed;
            if (Defence(ts, day, out deed, out hero) &&
                !ts.Projects.Exists(x => x.Kind == NpcPublicWorks.Monument && x.Name.Contains(hero.Length > 0 ? hero : deed)))
            {
                string name = hero.Length > 0 ? "a statue of " + hero : "a monument to the defenders";
                Add(opts, NpcPublicWorks.Monument, 55, 160,
                    "Raise " + name + " in " + t.Town + " (" + 160 + " gold)", deed);
            }
            // Reason: Chesterwich re-passed guildhall SaveFor days after an empty-purse fail - cool that kind off.
            // Reason: keep-improve-67 - more than one road when dirt plots still lack a paved way (Has would freeze).
            opts.RemoveAll(n => n.Score <= 0 || Building(ts, n.Kind) || RecentFail(ts, n.Kind, day) ||
                                (n.Kind != NpcPublicWorks.Road && NpcPublicWorks.Has(ts, n.Kind)));
            if (opts.Count == 0)
                return false;
            opts.Sort((a, b) => b.Score.CompareTo(a.Score));
            // Reason: purse must be able to save ~4x today's takings over SaveDays; try next need if top is too dear.
            // Reason: Need is a struct (C# 5) - never assign null; use a found flag.
            Need best = opts[0];
            bool found = false;
            for (int i = 0; i < opts.Count; i++)
            {
                if (ts.Purse * 4 >= opts[i].Cost)
                {
                    best = opts[i];
                    found = true;
                    break;
                }
            }
            if (!found)
            {
                NpcHandover.Dbg("H255", "works too dear", "{\"town\":" + NpcHandover.Q(t.Town) +
                    ",\"kind\":" + NpcHandover.Q(opts[0].Kind) + ",\"cost\":" + opts[0].Cost + ",\"purse\":" + ts.Purse + "}");
                return false;
            }
            NpcCouncil.Put(ts, by, "works", best.Text, best.Kind, best.Cost, best.Why, day);
            NpcWorldStore.AddEvent(t, by.Name + " asked the council to " + char.ToLowerInvariant(best.Text[0]) +
                                   best.Text.Substring(1) + ".");
            NpcHandover.Dbg("H255", "works picked", "{\"town\":" + NpcHandover.Q(t.Town) +
                ",\"kind\":" + NpcHandover.Q(best.Kind) + ",\"score\":" + best.Score +
                ",\"by\":" + NpcHandover.Q(by.Name) + ",\"opts\":" + opts.Count + "}");
            return true;
        }

        /// <summary>How a councillor leans on polity works (hall / cistern / guildhall).</summary>
        public static int Stance(NpcProfile c, CouncilMotion m, TownSim ts)
        {
            if (m == null || c == null)
                return 0;
            if (m.ByKey == c.Key)
                return 100;
            LifeState l = NpcSimStore.Life(c);
            int stingy = l.Generosity < 30 ? 15 : 0, poor = ts != null && ts.Purse < m.Cost * 2 ? 15 : 0;
            int learned = NpcLessonChoice.HasWords(l, "Finished public works raise") ? 15 : 0;
            switch (m.Target)
            {
                case Hall:
                    // Reason: F-hall-lean - enough |law| history must tip the vote, not only personality.
                    int laws = 0;
                    if (ts != null && ts.History != null)
                        foreach (string h in ts.History)
                            if (h != null && h.Contains("|law|")) laws++;
                    int lawLean = laws >= 3 ? 40 : 0;
                    return l.Loyalty / 3 + l.Sociability / 4 + l.Ambition / 5 + 12 + lawLean +
                           learned - stingy - poor;
                case Cistern:
                    // Reason: F-cistern-lean - dry well Condition must lean the vote, not only a memory phrase.
                    int dry = ts != null && NpcMaintain.Condition(ts, NpcMaintain.Well) < 20 ? 40 : 0;
                    return l.Caution / 2 + l.Empathy / 4 + dry +
                           (c.Memories.Exists(x => x != null && x.Contains("well is failing")) ? 25 : 0) +
                           learned - stingy - poor;
                case Guildhall:
                    bool craft = c.Occupation == "smith" || c.Occupation == "weaver" || c.Occupation == "carpenter" ||
                                 c.Occupation == "builder" || c.Occupation == "herbalist";
                    // Reason: F-guild-lean - enough crafts in town must tip the vote, not only craft jobs.
                    int craftN = 0;
                    if (ts != null)
                    {
                        List<NpcProfile> gf = NpcProfileStore.AllInTown(ts.Region, ts.Town);
                        if (gf != null)
                            craftN = gf.FindAll(p => p != null && (p.Occupation == "smith" ||
                                p.Occupation == "weaver" || p.Occupation == "carpenter" ||
                                p.Occupation == "builder" || p.Occupation == "herbalist")).Count;
                    }
                    int craftLean = craftN >= 3 ? 40 : 0;
                    return l.Ambition / 3 + l.Empathy / 5 + craftLean + (craft ? 25 : 0) + 10 +
                           learned - stingy - poor;
                case Fountain:
                    // Reason: F-fountain-lean - feast/gather history must tip the vote, not only sociability.
                    int feasts = 0;
                    if (ts != null && ts.History != null)
                        foreach (string h in ts.History)
                            if (h != null && (h.Contains("|feast|") || h.Contains("|gather|"))) feasts++;
                    int feastLean = feasts >= 2 ? 40 : 0;
                    return l.Sociability / 2 + l.Empathy / 4 + 10 + feastLean + learned - stingy - poor;
                default:
                    return learned;
            }
        }

        /// <summary>Display name when the council starts building a polity work.</summary>
        public static string Label(string kind, string town)
        {
            if (kind == Hall) return "the town hall of " + town;
            if (kind == Cistern) return "the town cistern";
            if (kind == Guildhall) return "the guild hall of " + town;
            if (kind == Fountain) return "the town fountain of " + town;
            return "";
        }

        /// <summary>Side-effects when a polity work finishes; returns event text or null if not ours.</summary>
        public static string Finished(TownState t, TownSim ts, Project pr, List<NpcProfile> folk)
        {
            if (pr == null || !IsPolity(pr.Kind))
                return null;
            if (pr.Kind == Hall)
            {
                foreach (NpcProfile p in folk)
                    if (SocietySim.CanAct(p))
                        NpcFeelings.Feel(p, 5, 0, 0, -5, 0, "the town hall stands");
                return "The town hall of " + t.Town + " is finished - the council meets the people there.";
            }
            if (pr.Kind == Cistern)
            {
                // Reason: a new cistern restores the failing well (same service the maintain system tracks).
                NpcMaintain.BoostPublic(ts, NpcMaintain.Well, 50);
                return "The stone cistern of " + t.Town + " is finished - clean water is kept for the town.";
            }
            if (pr.Kind == Fountain)
            {
                // Reason: a fountain is a gathering place and a small water boost, not a full cistern.
                NpcMaintain.BoostPublic(ts, NpcMaintain.Well, 15);
                foreach (NpcProfile p in folk)
                    if (SocietySim.CanAct(p))
                        NpcFeelings.Feel(p, 6, 0, -3, 0, 0, "the town fountain stands");
                return "The town fountain of " + t.Town + " is finished - folk gather and drink in the square.";
            }
            foreach (NpcProfile p in folk)
                if (SocietySim.CanAct(p) && (p.Occupation == "smith" || p.Occupation == "weaver" ||
                    p.Occupation == "carpenter" || p.Occupation == "builder"))
                    NpcProfileStore.AddMemory(p, "The guild hall of " + t.Town + " is open - masters and apprentices meet there.");
            return "The guild hall of " + t.Town + " is finished - crafts and apprentices have a home.";
        }

        struct Need
        {
            public string Kind, Text, Why;
            public int Score, Cost;
        }

        static void Add(List<Need> opts, string kind, int score, int cost, string text, string why)
        {
            if (score <= 0) return;
            opts.Add(new Need { Kind = kind, Score = score, Cost = cost, Text = text, Why = why });
        }

        static bool Building(TownSim ts, string kind)
        {
            return ts.Projects.Exists(x => x.Kind == kind && x.Status == "building");
        }

        /// <summary>True when this works kind recently failed SaveFor (same cool as SaveDays).</summary>
        static bool RecentFail(TownSim ts, string kind, int day)
        {
            // Reason: empty-purse SaveFor fail must not instantly re-queue the same hall.
            const int cool = 40;
            return ts.Motions.Exists(m => m != null && m.Kind == "works" && m.Target == kind &&
                                         m.Status == "failed" && day - m.Day < cool);
        }

        /// <summary>Failed SaveFor cools that works kind 40 days (Chesterwich guildhall re-queue).</summary>
        public static string TestWorksCool(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null || folk == null || folk.Count == 0)
                return "need town";
            NpcProfile by = folk.Find(p => p != null && ts.Council != null && ts.Council.Contains(p.Key)) ?? folk[0];
            if (ts.Motions == null) ts.Motions = new List<CouncilMotion>();
            ts.Motions.RemoveAll(m => m != null && (m.Status == "saving" || (m.Kind == "works" && m.Status == "open")));
            var fail = new CouncilMotion
            {
                Id = NpcSimStore.NextId(), Kind = "works", Target = Guildhall,
                Text = "cool-test guild fail", Cost = 190, Day = day - 5, Status = "failed", Saved = 0
            };
            ts.Motions.Add(fail);
            ts.Purse = 500;
            int before = 0;
            foreach (CouncilMotion m in ts.Motions)
                if (m != null && m.Target == Guildhall && m.Day == day) before++;
            Propose(t, ts, folk, by, day);
            int after = 0;
            foreach (CouncilMotion m in ts.Motions)
                if (m != null && m.Target == Guildhall && m.Day == day) after++;
            bool cool = after == before;
            ts.Motions.RemoveAll(m => m == fail || (m != null && m.Day == day && m.Kind == "works" && m.ByKey == by.Key));
            NpcHandover.Dbg("H261", "works cool", "{\"cool\":" + NpcHandover.B(cool) + ",\"ok\":" + NpcHandover.B(cool) + "}");
            return "cool=" + cool + " ok=" + cool;
        }

        /// <summary>F-works-news: expose WatchScore so heals prove road lessons tip the need.</summary>
        public static int WatchNeedScore(TownSim ts, List<NpcProfile> folk)
        {
            if (ts == null)
                return 0;
            return WatchScore(ts, NpcCustoms.Top(ts), StreetKillings(ts), folk);
        }

        static int WatchScore(TownSim ts, string custom, int kills, List<NpcProfile> folk)
        {
            if (NpcPublicWorks.Has(ts, NpcPublicWorks.Watchhouse)) return 0;
            // Reason: F-watch-motion / T3.09 - lessons tip 110 to beat guild(95); kills still raise above that.
            int lesson = NpcLessonChoice.WatchBoost(folk);
            if (lesson > 0) return 110 + Mathf.Min(20, kills * 5);
            if (kills >= 2) return 90 + kills * 5;
            if (custom == NpcCustoms.Safety && kills >= 1) return 80;
            if (kills > 0) return 40;
            return 0;
        }

        /// <summary>F-house-motion: expose HouseScore for heals when folk fill capacity.</summary>
        public static int HouseNeedScore(TownSim ts, List<NpcProfile> folk)
        {
            return HouseScore(ts, folk, ts != null ? NpcCustoms.Top(ts) : "");
        }

        static int HouseScore(TownSim ts, List<NpcProfile> folk, string custom)
        {
            if (ts == null || folk == null) return 0;
            int room = NpcPublicWorks.Capacity(ts);
            if (folk.Count < room - 2) return 0;
            // Reason: F-house-motion - full homes must beat capped guild(95) even without Build custom.
            return 110 + Mathf.Min(20, folk.Count - room + 2);
        }

        static int RoadScore(string region, string town, TownSim ts, List<NpcProfile> folk)
        {
            int dirt = NpcTownRoads.UnpavedCount(region, town, ts);
            int roads = NpcTownRoads.RoadCount(ts);
            int robbed = 0;
            foreach (NpcProfile p in folk)
                if (p != null && p.Memories != null &&
                    p.Memories.Exists(m => m != null &&
                        (m.Contains("robbed me on the way") || m.Contains("robbed on the road"))))
                    robbed++;
            // Reason: F-road-motion - bandit tip must beat guild(~95)/watchhouse(~90), even with dirt need.
            int bandit = 0;
            if (Remembers(ts, "Bandits cut off the road") || robbed >= 2) bandit = 110 + robbed * 5;
            else if (robbed > 0) bandit = 35;
            // Reason: dirt houses beyond the old bounds need paving even when one outer road already exists.
            if (dirt > roads)
                return Mathf.Max(70 + Mathf.Min(30, (dirt - roads) * 10), bandit);
            // Reason: F-market-motion - with a road standing, do not keep bandit-tipping roads over an empty market.
            if (NpcPublicWorks.Has(ts, NpcPublicWorks.Road)) return 0;
            return bandit;
        }

        /// <summary>F-war-granary: expose GranaryScore for heals after road famine word.</summary>
        public static int GranaryNeedScore(TownSim ts)
        {
            return GranaryScore(ts, ts != null ? NpcCustoms.Top(ts) : "");
        }

        static int GranaryScore(TownSim ts, string custom)
        {
            if (NpcPublicWorks.Has(ts, NpcPublicWorks.Granary)) return 0;
            // Reason: F-granary-motion - famine tip must beat capped guild(95)/watchhouse(~90).
            if (Remembers(ts, "ran out of food") || Remembers(ts, "famine")) return 110;
            if (custom == NpcCustoms.Food) return 88;
            return 0;
        }

        static int MarketScore(TownSim ts, List<NpcProfile> folk, string custom)
        {
            if (NpcPublicWorks.Has(ts, NpcPublicWorks.Market)) return 0;
            bool traders = folk.Exists(x => x != null && x.Occupation == "merchant");
            // Reason: F-market-motion - empty tip must beat guild(95)/road bandit(110).
            if (Remembers(ts, "market went empty")) return 110;
            if (custom == NpcCustoms.Build || traders || Remembers(ts, "merchant"))
                return traders ? 65 : 55;
            return 20;
        }

        /// <summary>F-market-motion: memory tip only (ignores resident traders).</summary>
        public static int MarketNeedScore(TownSim ts)
        {
            if (ts == null || NpcPublicWorks.Has(ts, NpcPublicWorks.Market)) return 0;
            if (Remembers(ts, "market went empty")) return 110;
            return Remembers(ts, "merchant") ? 55 : 20;
        }

        /// <summary>F-farm-war: expose FarmScore for heals after road famine word.</summary>
        public static int FarmNeedScore(TownSim ts)
        {
            return FarmScore(ts, ts != null ? NpcCustoms.Top(ts) : "");
        }

        /// <summary>F-road-news: bandit road-cut history tip, ignoring dirt paving urgency.</summary>
        public static int RoadNeedScore(TownSim ts, List<NpcProfile> folk)
        {
            if (ts == null) return 0;
            int robbed = 0;
            if (folk != null)
                foreach (NpcProfile p in folk)
                    if (p != null && p.Memories != null &&
                        p.Memories.Exists(m => m != null &&
                            (m.Contains("robbed me on the way") || m.Contains("robbed on the road"))))
                        robbed++;
            if (Remembers(ts, "Bandits cut off the road") || robbed >= 2) return 110 + robbed * 5;
            return robbed > 0 ? 35 : 0;
        }

        static int FarmScore(TownSim ts, string custom)
        {
            if (NpcPublicWorks.Has(ts, NpcPublicWorks.Farm)) return 0;
            // Reason: F-farm-motion - famine tip must beat capped guild(95) when granary already stands.
            if (Remembers(ts, "famine") || Remembers(ts, "hungry")) return 110;
            if (custom == NpcCustoms.Food) return 70;
            return 15;
        }

        /// <summary>F-hall-motion: expose HallScore for heals after enough |law| history.</summary>
        public static int HallNeedScore(TownSim ts)
        {
            return HallScore(ts, ts != null ? NpcCustoms.Top(ts) : "");
        }

        static int HallScore(TownSim ts, string custom)
        {
            if (NpcPublicWorks.Has(ts, Hall)) return 0;
            int laws = 0;
            if (ts != null && ts.History != null)
                foreach (string h in ts.History)
                    if (h != null && h.Contains("|law|")) laws++;
            // Reason: F-hall-motion - enough laws must beat capped guild(95).
            if (laws >= 3) return 110;
            return 30 + Mathf.Min(40, laws * 8) + (custom == NpcCustoms.Build ? 10 : 0);
        }

        /// <summary>F-cistern-motion: expose CisternScore for heals after a dry well.</summary>
        public static int CisternNeedScore(TownSim ts)
        {
            return CisternScore(ts);
        }

        static int CisternScore(TownSim ts)
        {
            if (NpcPublicWorks.Has(ts, Cistern)) return 0;
            int well = NpcMaintain.Condition(ts, NpcMaintain.Well);
            // Reason: dry well must beat capped guild (large towns had crafts→122 > old 120).
            if (well < 20) return 150;
            if (well < 40) return 85;
            if (well < 70) return 45;
            return 10;
        }

        /// <summary>F-guild-motion: expose GuildScore for heals when crafts need a hall.</summary>
        public static int GuildNeedScore(TownSim ts, List<NpcProfile> folk)
        {
            return GuildScore(ts, folk);
        }

        static int GuildScore(TownSim ts, List<NpcProfile> folk)
        {
            if (NpcPublicWorks.Has(ts, Guildhall)) return 0;
            int crafts = folk == null ? 0 : folk.FindAll(p => p != null && (p.Occupation == "smith" ||
                p.Occupation == "weaver" || p.Occupation == "carpenter" || p.Occupation == "builder" ||
                p.Occupation == "herbalist")).Count;
            // Reason: uncapped crafts*3 let Gothway guild beat a failing well in TestPolity.
            int raw = (crafts >= 3 ? 50 + crafts * 3 : crafts > 0 ? 25 : 5) + NpcSkillHall.Wanted(folk); // Reason: L14 - those turned away by a teacher want a hall.
            return Mathf.Min(95, raw);
        }

        /// <summary>F-fountain-motion: expose FountainScore for heals after feast history.</summary>
        public static int FountainNeedScore(TownSim ts)
        {
            return FountainScore(ts, ts != null ? NpcCustoms.Top(ts) : "");
        }

        static int FountainScore(TownSim ts, string custom)
        {
            if (NpcPublicWorks.Has(ts, Fountain)) return 0;
            int feast = 0;
            if (ts != null && ts.History != null)
                foreach (string h in ts.History)
                    if (h != null && (h.Contains("|feast|") || h.Contains("|gather|"))) feast++;
            bool hasHall = NpcPublicWorks.Has(ts, Hall);
            // Reason: F-fountain-motion - feasts with a hall must beat capped guild(95).
            if (feast >= 2 && hasHall) return 110;
            return 18 + Mathf.Min(30, feast * 6) + (hasHall ? 20 : 0) +
                   (custom == NpcCustoms.Build ? 8 : 0);
        }

        static bool Remembers(TownSim ts, string words)
        {
            return ts.History.Exists(h => h.IndexOf(words, System.StringComparison.OrdinalIgnoreCase) >= 0);
        }

        static int StreetKillings(TownSim ts)
        {
            int n = 0;
            foreach (string h in ts.History)
                if (h.Contains("|violence|") && h.Contains(" was killed in the streets"))
                    n++;
            return n;
        }

        static bool Defence(TownSim ts, int day, out string deed, out string hero)
        {
            deed = hero = "";
            foreach (string h in ts.History)
            {
                string[] f = h.Split('|');
                int when;
                if (f.Length < 3 || f[1] != "defence" || !int.TryParse(f[0], out when) || day - when < 3)
                    continue;
                deed = f[2];
                hero = f.Length > 3 ? f[3].Split(',')[0].Trim() : "";
                return true;
            }
            return false;
        }
    }
}
