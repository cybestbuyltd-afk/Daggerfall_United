// NPC Minds - the town builds for itself. The council puts public works to the vote when the town's own history calls
// for them: a monument to the day it was saved, a lamplit road after the wagons were robbed, a granary after the market
// ran empty, new houses when the town is full and people still want to come. Each councillor votes their own way; what
// passes is paid from the purse and built by the town's builders like any other works, standing on its plot. Finished,
// it really changes the town: the monument lifts everyone's heart, the road is safer and draws more merchants, the
// granary keeps the surplus for lean days, and new houses let the town grow.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcPublicWorks
    {
        /// <summary>Funded building works that never got a work day (Progress=0 / LastWorkDay unset / Cost was 0).</summary>
        public static bool StuckBuilding(TownSim ts)
        {
            if (ts == null || ts.Projects == null)
                return false;
            foreach (Project pr in ts.Projects)
            {
                if (pr == null || pr.Status != "building" || pr.Funds <= 0 || pr.Progress >= 100)
                    continue;
                if (pr.Cost <= 0 || pr.LastWorkDay < 0 || pr.Progress <= 0)
                    return true;
            }
            return false;
        }

        /// <summary>Cost=0 town works with Funds>0 stay stuck; heal so Building/Work books match (Gothway #1086).</summary>
        public static int HealTownCost(TownSim ts)
        {
            if (ts == null || ts.Projects == null)
                return 0;
            int n = 0;
            foreach (Project pr in ts.Projects)
            {
                if (pr == null || pr.Status != "building" || !IsTown(pr))
                    continue;
                if (pr.Cost > 0 || pr.Funds <= 0)
                    continue;
                pr.Cost = Mathf.Max(pr.Funds, 40);
                n++;
            }
            if (n > 0)
                NpcSimStore.MarkDirty();
            return n;
        }

        /// <summary>F-road-topup - mid-progress town works with empty Funds get purse coin so hands keep working.</summary>
        public static int TopUpFunds(TownState t, TownSim ts)
        {
            if (ts == null || ts.Projects == null || ts.Purse < 20)
                return 0;
            int n = 0;
            foreach (Project pr in ts.Projects)
            {
                if (pr == null || pr.Status != "building" || !IsTown(pr))
                    continue;
                if (pr.Progress <= 0 || pr.Progress >= 100 || pr.Funds > 6)
                    continue;
                int want = Mathf.Min(40, Mathf.Max(20, (100 - pr.Progress) / 2));
                int give = Mathf.Min(want, ts.Purse / 2);
                if (give < 10)
                    continue;
                ts.Purse -= give;
                pr.Funds += give;
                n++;
                if (t != null)
                    NpcWorldStore.AddEvent(t, "The town put " + give + " gold toward finishing " + pr.Name + ".");
            }
            if (n > 0)
                NpcSimStore.MarkDirty();
            return n;
        }

        public const string Monument = "monument", Road = "road", Granary = "granary", TownHouse = "townhouse", Watchhouse = "watchhouse",
            Market = "market", Farm = "farm";
        // Reason: costs kept for Finished/Start paths; Propose scoring lives in NpcWorksPick.
        const int MonumentCost = 160, RoadCost = 220, GranaryCost = 200, TownHouseCost = 260, WatchCost = 240, MarketCost = 180, FarmCost = 150,
                  KillingsForWatch = 2;
        const int BaseRoom = 40, RoomPerHouse = 2, RoomPerTownHouse = 6, GranaryMax = 300;

        public static bool IsTown(Project pr)
        {
            return pr != null && (pr.Kind == Monument || pr.Kind == Road || pr.Kind == Granary || pr.Kind == TownHouse ||
                                 pr.Kind == Watchhouse || pr.Kind == Market || pr.Kind == Farm ||
                                 NpcWorksPick.IsPolity(pr.Kind));
        }

        public static bool Has(TownSim ts, string kind)
        {
            return ts.Projects.Exists(x => x.Kind == kind && x.Status == "done");
        }

        /// <summary>How many people the town has homes for: what it had, and every house built since.</summary>
        public static int Capacity(TownSim ts)
        {
            int room = ts.Homes > 0 ? ts.Homes : BaseRoom;
            foreach (Project pr in ts.Projects)
                if (pr.Status == "done")
                    room += pr.Kind == TownHouse ? RoomPerTownHouse : pr.Kind == "house" ? RoomPerHouse : 0;
            return room;
        }

        /// <summary>Counts once the homes a town already has: everyone living there has one, and never fewer than BaseRoom.</summary>
        public static void CountHomes(TownSim ts, int folk)
        {
            // Reason: a city of 120 with a flat 40 homes could never take a newcomer, however many houses it built -
            // its "room for 6 more people" was never true.
            if (ts.Homes <= 0)
                ts.Homes = Mathf.Max(BaseRoom, folk);
        }

        /// <summary>What the town's history asks of the council now; scored pick of the best real need.</summary>
        public static bool Propose(TownState t, TownSim ts, List<NpcProfile> folk, NpcProfile by, int day)
        {
            // Reason: fuller polity - NpcWorksPick scores every need (incl. hall/cistern/guildhall) and takes the top.
            return NpcWorksPick.Propose(t, ts, folk, by, day);
        }

        static bool Building(TownSim ts, string kind)
        {
            // Reason: T5.12 - a stalled copy of this kind must not freeze every future proposal of it.
            return ts.Projects.Exists(x => x.Kind == kind && x.Status == "building");
        }

        static bool Remembers(TownSim ts, string words)
        {
            return ts.History.Exists(h => h.IndexOf(words, System.StringComparison.OrdinalIgnoreCase) >= 0);
        }

        /// <summary>Killings in the streets the town remembers (its history keeps them for good, unlike the journal).</summary>
        static int StreetKillings(TownSim ts)
        {
            int n = 0;
            foreach (string h in ts.History)
                if (h.Contains("|violence|") && h.Contains(" was killed in the streets"))
                    n++;
            return n;
        }

        /// <summary>Townsfolk who remember being robbed on the road (their trips, or wagons).</summary>
        static int Robbed(List<NpcProfile> folk)
        {
            int n = 0;
            foreach (NpcProfile p in folk)
                if (p.Memories.Exists(m => m.Contains("robbed me on the way") || m.Contains("robbed on the road")))
                    n++;
            return n;
        }

        /// <summary>A day the town was saved (and by whom) that has no monument yet.</summary>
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

        /// <summary>How a councillor leans on a public work: their own nature and what happened to them.</summary>
        public static int Stance(NpcProfile c, CouncilMotion m, TownSim ts)
        {
            // Reason: the one who put the work forward stands by it - Rodore proposed the watch house and then voted against it.
            if (m.ByKey == c.Key)
                return 100;
            LifeState l = NpcSimStore.Life(c);
            int stingy = l.Generosity < 30 ? 15 : 0, poor = ts.Purse < m.Cost * 2 ? 15 : 0;
            // Reason: T3.09 - councillors who learned finished works raise standing lean yes on works.
            int learnedWorks = NpcLessonChoice.HasWords(l, "Finished public works raise") ? 15 : 0;
            int raw = 0;
            switch (m.Target)
            {
                case Monument:
                    raw = l.Loyalty / 3 + l.Sociability / 4 + (m.Text.Contains(c.Name) || m.Why.Contains(c.Name) ? 30 : 0) + 10 + learnedWorks - stingy - poor;
                    break;
                case Road:
                    bool trades = c.Occupation == "merchant" || c.Occupation == "farmer" || c.Occupation == "weaver" || c.Occupation == "smith";
                    // Reason: F-road-lean - town cut-off Remember must tip the vote, not only personal robbed mem.
                    int cutOff = (ts != null && ts.History != null &&
                        ts.History.Exists(h => h != null &&
                            h.IndexOf("Bandits cut off the road", System.StringComparison.OrdinalIgnoreCase) >= 0))
                        ? 40 : 0;
                    raw = l.Caution / 3 + l.Ambition / 4 + cutOff + (trades ? 20 : 0) +
                           (c.Memories.Exists(x => x.Contains("robbed")) ? 25 : 0) + 10 + learnedWorks - stingy - poor;
                    break;
                case Granary:
                    // Reason: F-granary-lean - town famine Remember must tip the vote, not only personal hunger mem.
                    int famine = (ts != null && ts.History != null &&
                        ts.History.Exists(h => h != null &&
                            (h.IndexOf("famine", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                             h.IndexOf("ran out of food", System.StringComparison.OrdinalIgnoreCase) >= 0)))
                        ? 40 : 0;
                    raw = l.Caution / 2 + l.Empathy / 4 + famine +
                           (c.Memories.Exists(x => x.Contains("hungry") || x.Contains("no food")) ? 25 : 0) +
                           learnedWorks - stingy - poor;
                    break;
                case TownHouse:
                    bool builds = c.Occupation == "carpenter" || c.Occupation == "labourer" || c.Occupation == "builder";
                    // Reason: F-house-lean - full homes must tip the vote, not only builder jobs.
                    int crowded = 0;
                    if (ts != null)
                    {
                        List<NpcProfile> houseFolk = NpcProfileStore.AllInTown(ts.Region, ts.Town);
                        int folkN = houseFolk != null ? houseFolk.Count : 0;
                        if (folkN >= Capacity(ts) - 2) crowded = 40;
                    }
                    raw = l.Ambition / 3 + l.Generosity / 4 + crowded + (builds ? 20 : 0) + 15 +
                           learnedWorks - (l.Caution > 70 ? 10 : 0) - poor;
                    break;
                case Watchhouse:
                    // Reason: those who saw the killing or fear the streets want the watch near; the stingy grumble at the cost.
                    bool saw = c.Memories.Exists(x => x.StartsWith("I saw it with my own eyes") || x.Contains("killed in the streets"));
                    // Reason: the motion names the killings, so every councillor hears of them even if they did not see them.
                    int told = Mathf.Min(30, StreetKillings(ts) * 10);
                    // Reason: T3.09 - a street-blood lesson leans the vote toward the watch house.
                    // Reason: F-watch-lean - WantsWatch lesson must tip the vote hard (+40), not a weak +25.
                    raw = l.Caution / 2 + l.Empathy / 5 + told + (saw ? 25 : 0) + (c.Occupation == "guard" ? 20 : 0) +
                           (NpcLessonChoice.WantsWatch(l) ? 40 : 0) + learnedWorks - stingy - poor;
                    break;
                case Market:
                    bool trade = c.Occupation == "merchant" || c.Occupation == "shop owner" || c.HasShop;
                    // Reason: F-market-lean - town empty-market Remember must tip the vote, not only trade jobs.
                    int emptyMkt = (ts != null && ts.History != null &&
                        ts.History.Exists(h => h != null &&
                            h.IndexOf("market went empty", System.StringComparison.OrdinalIgnoreCase) >= 0))
                        ? 40 : 0;
                    raw = l.Ambition / 3 + l.Sociability / 4 + emptyMkt + (trade ? 25 : 0) + 10 +
                           learnedWorks - stingy - poor;
                    break;
                case Farm:
                    bool grows = c.Occupation == "farmer" || c.Occupation == "labourer";
                    // Reason: F-granary-lean - same famine town Remember tips farm votes when fields are needed.
                    int farmFamine = (ts != null && ts.History != null &&
                        ts.History.Exists(h => h != null &&
                            (h.IndexOf("famine", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                             h.IndexOf("hungry", System.StringComparison.OrdinalIgnoreCase) >= 0)))
                        ? 40 : 0;
                    raw = l.Caution / 3 + l.Empathy / 4 + farmFamine + (grows ? 25 : 0) +
                           (c.Memories.Exists(x => x.Contains("hungry")) ? 20 : 0) + learnedWorks - stingy - poor;
                    break;
                default:
                    // Reason: hall / cistern / guildhall stances live with the polity picker.
                    raw = NpcWorksPick.Stance(c, m, ts) + learnedWorks;
                    break;
            }
            // Reason: F-works-proposer — respected proposers tip yes beyond need alone.
            return raw + NpcCouncilLean.WorksProposer(c, m);
        }

        /// <summary>The council said yes (the purse already paid): the works start on a plot of their own.</summary>
        public static void Start(TownState t, TownSim ts, CouncilMotion m)
        {
            // Reason: T8.07 - council works respect the same open-build cap as private projects.
            if (!NpcLimits.CanBuild(ts))
                return;
            string polity = NpcWorksPick.Label(m.Target, t.Town);
            Project dirtNeed = m.Target == Road ? NpcTownRoads.PickNeed(t.Region, t.Town, ts) : null;
            string name = !string.IsNullOrEmpty(polity) ? polity :
                          m.Target == Monument ? NameFromText(m.Text, "the monument") :
                          m.Target == Road ? (dirtNeed != null ? "the paved way to " + dirtNeed.Name : "the lamplit road") :
                          m.Target == Granary ? "the town granary" : m.Target == Watchhouse ? "the watch house" :
                          m.Target == Market ? "the town market" : m.Target == Farm ? "the town farmland" :
                          "the new houses of " + t.Town;
            var pr = new Project
            {
                Id = NpcSimStore.NextId(), Kind = m.Target, OwnerKey = "", OwnerName = "the council of " + t.Town, Name = name,
                Funds = m.Cost, Cost = m.Cost, StartDay = NpcWorldStore.Today(), Status = "building",
            };
            ts.Projects.Add(pr);
            // Reason: keep-improve-67 / OT-D2 - PlaceBeside applies a clear RoadPlan (surface/cost/site).
            if (dirtNeed != null)
            {
                RoadPlan plan = NpcTownRoads.Propose(t.Region, t.Town, ts, dirtNeed);
                if (plan.Feasible && plan.Cost > 0)
                    pr.Cost = plan.Cost;
                NpcTownRoads.PlaceBeside(pr, dirtNeed, t.Region, t.Town, ts);
            }
            else
                NpcSitePlots.EnsureOffline(pr, t.Region, t.Town, ts);
            NpcWorldStore.AddEvent(t, "Work began on " + name + ", paid for by the town.");
            NpcWorldStore.AddNews(t.Region, t.Town, t.Town + " is building " + name + ".");
            // #region agent log
            NpcHandover.Dbg("H121", "works started", "{\"town\":" + NpcHandover.Q(t.Town) + ",\"kind\":" + NpcHandover.Q(m.Target) + ",\"name\":" + NpcHandover.Q(name) + ",\"funds\":" + m.Cost + "}");
            // #endregion
        }

        static string NameFromText(string text, string fallback)
        {
            int a = text.IndexOf("Raise "), b = text.IndexOf(" in ");
            return a >= 0 && b > a ? text.Substring(a + 6, b - a - 6) : fallback;
        }

        /// <summary>The town's own works are finished: they change the town for real.</summary>
        public static void Finished(TownState t, TownSim ts, Project pr)
        {
            ts.Purse += pr.Funds;
            pr.Funds = 0;
            List<NpcProfile> folk = NpcProfileStore.AllInTown(t.Region, t.Town);
            string text;
            switch (pr.Kind)
            {
                case Monument:
                    foreach (NpcProfile p in folk)
                        if (SocietySim.CanAct(p))
                        {
                            NpcFeelings.Feel(p, 10, 0, -5, -5, 0, "the town raised " + pr.Name);
                            NpcProfileStore.AddMemory(p, "We raised " + pr.Name + " in " + t.Town + ". I am proud of my town.");
                        }
                    text = pr.Name + " now stands in " + t.Town + ", and the townsfolk gather to see it.";
                    break;
                case Road:
                    // Reason: keep-improve-67 / OT-D3 - Maintain + registry + lamps; DFU cannot paint cobbles (D15).
                    NpcMaintain.BoostPublic(ts, NpcMaintain.Road, 40);
                    text = pr.Name + " is finished and lit with lamps - the marked way is open for wagons and walkers.";
                    break;
                case Granary:
                    text = t.Town + " has a granary: good harvests are kept for the lean days.";
                    break;
                case Watchhouse:
                    // Reason: the watch close at hand takes some of the fear out of the streets - the wary breathe easier.
                    foreach (NpcProfile p in folk)
                        if (SocietySim.CanAct(p))
                        {
                            // Reason: T3.06 - watchhouse ease goes through Shape, not a raw Caution write.
                            NpcTraits.Shape(p, "caution", -5, null);
                            NpcFeelings.Feel(p, 5, 0, -10, 0, 0, "the watch house stands in town");
                        }
                    text = "The watch house of " + t.Town + " is finished - the watch is never far from the streets now.";
                    break;
                case Market:
                    text = "The town market of " + t.Town + " is open - traders and farmers meet there.";
                    break;
                case Farm:
                    // Reason: finish while pools were still -1 skipped the +40; Setup then boost so the site matters.
                    if (ts.Farmland < 0)
                        NpcResources.Setup(ts, folk != null ? folk.Count : 1);
                    ts.Farmland += 40;
                    text = "Town farmland outside " + t.Town + " is cleared - the fields feed the market.";
                    break;
                default:
                    string polityDone = NpcWorksPick.Finished(t, ts, pr, folk);
                    if (polityDone != null)
                    {
                        text = polityDone;
                        break;
                    }
                    NpcProfile owner = NewHouseholder(folk);
                    if (owner != null)
                    {
                        pr.OwnerKey = owner.Key;
                        pr.OwnerName = owner.Name;
                        // Reason: each townhouse gets the resident's name - not the shared "the new houses of Town" label.
                        pr.Name = NpcSiteModel.HomeName(pr);
                        NpcProfileStore.AddMemory(owner, "The council gave me a home of my own: " + pr.Name + ".");
                        NpcFeelings.Feel(owner, 25, 0, -5, -10, 0, "I have a home of my own");
                        NpcProperty.MoveIn(pr, ts);
                    }
                    // Reason: empty homes and a growing town draw people - word goes out for someone of a trade it lacks.
                    if (string.IsNullOrEmpty(ts.Wanted))
                        ts.Wanted = Lacking(folk) + "|" + t.Town + " has new houses for those who come";
                    text = pr.Name + " are finished - " + t.Town + " has room for " + RoomPerTownHouse + " more people" +
                           (owner != null ? ", and " + owner.Name + " moved into the first of them" : "") + ".";
                    break;
            }
            NpcWorldStore.AddEvent(t, text);
            NpcWorldStore.AddNews(t.Region, t.Town, text);
            NpcSimStore.Remember(ts, "built", text);
            // Reason: shop/granary/market keepers must match the building (herbalist ≠ granary staff).
            NpcSiteStaff.Assign(pr, ts, folk);
            // Reason: finishing a real work raises the sitting council's office reputation.
            NpcPolitics.RewardBuilt(ts, pr.Kind);
            // Reason: OT-B1/B2 - registry + townsfolk learning of the finished place.
            NpcCityKnow.NoticeFinished(t, ts, pr, folk);
            // #region agent log
            NpcHandover.Dbg("H121", "works finished", "{\"town\":" + NpcHandover.Q(t.Town) + ",\"kind\":" + NpcHandover.Q(pr.Kind) + ",\"name\":" + NpcHandover.Q(pr.Name) + ",\"room\":" + Capacity(ts) +
                            ",\"owner\":" + NpcHandover.Q(pr.OwnerName) + "}");
            // #endregion
        }

        /// <summary>A grown-up who has no home of their own: the newest arrival first.</summary>
        internal static NpcProfile NewHouseholder(List<NpcProfile> folk)
        {
            NpcProfile best = null;
            foreach (NpcProfile p in folk)
                if (SocietySim.CanAct(p) && p.Occupation != "child" && string.IsNullOrEmpty(p.HomeName) && string.IsNullOrEmpty(p.Spouse) &&
                    (best == null || p.ArrivedDay > best.ArrivedDay))
                    best = p;
            return best;
        }

        static string Lacking(List<NpcProfile> folk)
        {
            string[] trades = { "farmer", "smith", "cook", "weaver", "herbalist", "labourer", "merchant" };
            foreach (string job in trades)
                if (!folk.Exists(x => x.Occupation == job))
                    return job;
            return "labourer";
        }

        /// <summary>A safer road: fewer robberies, more merchants who dare come.</summary>
        public static int RobBonus(TownSim ts)
        {
            return (Has(ts, Road) ? -5 : 0) + NpcMaintain.RobBonus(ts);
        }

        /// <summary>How much braver the streets feel with a watch house (added to the caution a person needs to stay in).</summary>
        public static int SafeStreets(TownSim ts)
        {
            return Has(ts, Watchhouse) ? 15 : 0;
        }

        public static int MerchantBonus(TownSim ts)
        {
            return (Has(ts, Road) ? 15 : 0) + (Has(ts, Market) ? 10 : 0) + NpcMaintain.MerchantBonus(ts);
        }

        /// <summary>The granary takes the surplus instead of the wagons (what does not fit is sold); returns meals kept.</summary>
        public static int Store(TownSim ts, int surplus)
        {
            if (!Has(ts, Granary) || surplus <= 0)
                return 0;
            int kept = Mathf.Min(surplus, GranaryMax - ts.Granary);
            ts.Granary += kept;
            return kept;
        }

        /// <summary>F-granary-remote: remotes with a done granary and market surplus never Store unless Day reopens.</summary>
        public static int HealGranaryTowns(string hereR, string hereT)
        {
            int n = 0, filled = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                if (!Has(ots, Granary) || ots.Granary > 0 || ots.FoodStock <= 20)
                    continue;
                int folkN = NpcProfileStore.AllInTown(ots.Region, ots.Town).Count;
                int keep = Mathf.Max(40, folkN);
                int spare = ots.FoodStock - keep;
                int kept = Store(ots, spare);
                if (kept > 0)
                {
                    ots.FoodStock -= kept;
                    filled++;
                    if (sample.Length == 0)
                        sample = ots.Town + " gran=" + ots.Granary + " stock=" + ots.FoodStock;
                }
                n++;
            }
            if (filled > 0)
                NpcSimStore.MarkDirty();
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "granary_remote_test.txt"),
                    "towns=" + n + " filled=" + filled + " sample=" + sample + " ok=" + (filled > 0 || n == 0));
            }
            catch { }
            return filled;
        }

        /// <summary>Lean days: the granary feeds the market before any wagon is bought; returns meals given.</summary>
        public static int Draw(TownSim ts, int want)
        {
            int n = Mathf.Min(want, ts.Granary);
            ts.Granary -= n;
            return n;
        }

        /// <summary>Truth list of finished council works for talk (empty when none).</summary>
        public static string BuiltList(TownSim ts)
        {
            var parts = new List<string>();
            if (Has(ts, NpcWorksPick.Hall)) parts.Add("town hall");
            if (Has(ts, NpcWorksPick.Cistern)) parts.Add("cistern");
            if (Has(ts, NpcWorksPick.Guildhall)) parts.Add("guild hall");
            if (Has(ts, NpcWorksPick.Fountain)) parts.Add("fountain");
            if (Has(ts, Market)) parts.Add("market");
            if (Has(ts, Farm)) parts.Add("farmland");
            if (Has(ts, Granary)) parts.Add("granary");
            if (Has(ts, Road)) parts.Add("lamplit road");
            if (Has(ts, Watchhouse)) parts.Add("watch house");
            if (parts.Count == 0) return "";
            if (parts.Count == 1) return parts[0];
            return string.Join(", ", parts.GetRange(0, parts.Count - 1).ToArray()) + " and " + parts[parts.Count - 1];
        }
    }
}
