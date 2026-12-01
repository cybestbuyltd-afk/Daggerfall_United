// NPC Minds - the city overview: one town's living record read by subject - what the town owns, its purse and market,
// the council and every decision it took, what the council built and what its citizens built, its people, its laws
// and its safety, and the chronicle of what it remembers. Everything comes from the real simulation state, nothing
// is made up for the page. Opened from the journal (J) -> a town -> City overview.
using System.Collections.Generic;
using DaggerfallWorkshop.Game.UserInterface;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcCityOverview
    {
        public static readonly string[] Subjects =
        {
            "At a glance", "Treasury and market", "What the town owns", "The council and its decisions",
            "Built by the council", "Built by citizens", "The people", "Families and bonds",
            "City registry", "Town hall", "Safety and the watch", "Chronicle of the town"
        };

        static readonly Dictionary<string, string> KindWords = new Dictionary<string, string>
        {
            { "elected", "Election" }, { "law", "Council decision" }, { "built", "Built" }, { "crisis", "Hard times" },
            { "defence", "Defence" }, { "festival", "Festival" }, { "crime", "Crime" }, { "rescue", "Rescue" }, { "deed", "Deed" },
            { "event", "Happening" }, { "violence", "Violence" }, { "watch", "The watch" }
        };

        /// <summary>The town's simulation record, or null when its life was never simulated (no new entry is made).</summary>
        public static TownSim Sim(TownState t)
        {
            return NpcSimStore.State.Towns.Find(x => x.Region == t.Region && x.Town == t.Town);
        }

        public static bool IsTownWork(Project pr)
        {
            return pr.Kind != "house" && pr.Kind != "shop";
        }

        public static List<string> Page(TownState t, int subject)
        {
            TownSim ts = Sim(t);
            List<NpcProfile> folk = NpcProfileStore.AllInTown(t.Region, t.Town);
            var pages = new List<string>();
            // Reason: OT-A5/B1/C1 - 7 families, 8 registry, 9 town hall; Safety is 10.
            if (ts == null && subject != 6 && subject != 7)
            {
                pages.Add("The life of " + t.Town + " has not been followed yet: spend a day here and its purse, council and works appear.");
                return pages;
            }
            switch (subject)
            {
                case 0: Glance(pages, t, ts, folk); break;
                case 1: Treasury(pages, ts, folk); break;
                case 2: Owns(pages, ts); break;
                case 3: Council(pages, ts); break;
                case 4: Works(pages, ts, true); break;
                case 5: Works(pages, ts, false); break;
                case 6: People(pages, folk); break;
                case 7: NpcFamilyTree.AppendInspection(pages, folk); break;
                case 8: NpcCityRegistry.AppendInspection(pages, ts); break;
                case 9: NpcHallPlace.AppendInspection(pages, ts); break;
                case 10: Safety(pages, t, ts); break;
                default: Chronicle(pages, ts); break;
            }
            if (pages.Count == 0)
                pages.Add("Nothing of this kind yet.");
            return pages;
        }

        static void Glance(List<string> pages, TownState t, TownSim ts, List<NpcProfile> folk)
        {
            // Reason: T7.08 - City overview is the inspection view; the normal journal stays player-facing.
            pages.Add("Inspection: full town books (not only what you were told).");
            int alive = folk.FindAll(p => p.Status != "dead").Count;
            pages.Add(t.Town + ", " + t.Region + ".");
            pages.Add("People known to live here: " + alive + ".");
            pages.Add("Town purse: " + Mathf.Max(0, ts.Purse) + " gold, tax " + ts.TaxPercent + "%.");
            pages.Add("Market: " + Mathf.Max(0, ts.FoodStock) + " meals at " + ts.FoodPrice + " gold" + (ts.Granary > 0 ? ", " + ts.Granary + " in the granary" : "") + ".");
            pages.Add("Council: " + (ts.Council.Count > 0 ? Names(ts.Council) : "none elected yet") + ".");
            int works = ts.Projects.FindAll(p => IsTownWork(p) && p.Status == "done").Count, homes = ts.Projects.FindAll(p => !IsTownWork(p) && p.Status == "done").Count;
            int building = ts.Projects.FindAll(p => p.Status == "building" || p.Status == "permit").Count;
            pages.Add("Built: " + works + " town work" + (works == 1 ? "" : "s") + ", " + homes + " citizen building" + (homes == 1 ? "" : "s") +
                      (building > 0 ? "; " + building + " under way" : "") + ".");
            pages.Add("Decisions taken: " + ts.Motions.FindAll(m => m.Status != "open").Count + ", festivals kept: " + ts.Festivals.Count + ".");
            pages.Add(ts.GuardFund > 0 ? "Extra watch paid for " + ts.GuardFund + " more days." : "The watch walks its usual rounds.");
            if (!string.IsNullOrEmpty(ts.Blocked))
                pages.Add("The road is cut: " + ts.Blocked + ".");
            pages.Add("What the town thinks of you: " + NpcWorldStore.StandingWord(t.Standing) + " (" + t.Standing + ").");
        }

        static void Treasury(List<string> pages, TownSim ts, List<NpcProfile> folk)
        {
            int savings = 0;
            foreach (NpcProfile p in folk)
                if (p.Status != "dead")
                    savings += Mathf.Max(0, p.Gold);
            pages.Add("== The purse ==");
            pages.Add("- Town purse: " + Mathf.Max(0, ts.Purse) + " gold. It pays wages and buys food; it takes " + ts.TaxPercent + "% in tax.");
            pages.Add("- The townsfolk's own savings: " + savings + " gold.");
            pages.Add("== The market ==");
            pages.Add("- Food in the market: " + Mathf.Max(0, ts.FoodStock) + " meals, " + ts.FoodPrice + " gold a meal.");
            if (ts.Granary > 0)
                pages.Add("- In the granary: " + ts.Granary + " meals kept for short days.");
            if (ts.ShortDays > 0)
                pages.Add("- The market has been empty " + ts.ShortDays + " day" + (ts.ShortDays == 1 ? "" : "s") + " in a row.");
            if (!string.IsNullOrEmpty(ts.Blocked))
                pages.Add("- The wagons cannot come: " + ts.Blocked + ".");
            if (!string.IsNullOrEmpty(ts.Wanted))
                pages.Add("- Word sent out for a newcomer: " + ts.Wanted.Split('|')[0] + (ts.Wanted.Contains("|") ? " (" + ts.Wanted.Split('|')[1] + ")" : "") + ".");
            List<Loan> open = ts.Loans.FindAll(l => !l.Closed);
            pages.Add("== Loans from the town ==");
            if (open.Count == 0)
                pages.Add("- Nobody owes the town anything.");
            foreach (Loan l in open)
                pages.Add("- " + l.BorrowerName + " owes " + l.Owed + " gold for " + l.For + ", " + l.PerWeek + " a week" + (l.Missed > 0 ? ", " + l.Missed + " payment(s) missed" : "") + ".");
        }

        static void Owns(List<string> pages, TownSim ts)
        {
            pages.Add("== Town works standing ==");
            List<Project> works = ts.Projects.FindAll(p => IsTownWork(p) && p.Status == "done");
            if (works.Count == 0)
                pages.Add("- The town has built nothing of its own yet.");
            foreach (Project p in works)
                pages.Add("- " + Cap(p.Name) + " (" + p.Kind + "), finished " + Date(p.DoneDay) + ".");
            List<Project> seized = ts.Projects.FindAll(p => p.Status == "seized");
            if (seized.Count > 0)
            {
                pages.Add("== Taken back for debts ==");
                foreach (Project p in seized)
                    pages.Add("- " + Cap(p.Name) + ", once " + p.OwnerName + "'s.");
            }
            pages.Add("== Stores and services ==");
            pages.Add("- Purse: " + Mathf.Max(0, ts.Purse) + " gold. Market: " + Mathf.Max(0, ts.FoodStock) + " meals." + (ts.Granary > 0 ? " Granary: " + ts.Granary + " meals." : ""));
            pages.Add("- Extra watch: " + (ts.GuardFund > 0 ? ts.GuardFund + " days paid for." : "none paid for now."));
            int lent = 0;
            foreach (Loan l in ts.Loans)
                if (!l.Closed)
                    lent += l.Owed;
            if (lent > 0)
                pages.Add("- Owed to the town: " + lent + " gold in loans.");
            pages.Add("== Festivals the town keeps ==");
            if (ts.Festivals.Count == 0)
                pages.Add("- None yet.");
            foreach (Festival f in ts.Festivals)
                pages.Add("- " + f.Name + " (since " + f.FoundedYear + "): " + f.Why + (f.Founders.Length > 0 ? " - first kept by " + f.Founders : "") + ".");
        }

        static void Council(List<string> pages, TownSim ts)
        {
            pages.Add("== Members ==");
            if (ts.Council.Count == 0)
                pages.Add("- No council yet: a town needs five grown folk to elect one.");
            foreach (string key in ts.Council)
            {
                NpcProfile m = NpcProfileStore.FindByKey(key);
                if (m != null)
                    pages.Add("- " + m.Name + ", " + m.Occupation + (m.Status == "dead" ? " (dead)" : ""));
            }
            if (ts.ElectedDay >= 0)
                pages.Add("Elected " + Date(ts.ElectedDay) + (ts.NextElectionDay >= 0 ? "; next election " + Date(ts.NextElectionDay) : "") + ".");
            int day = int.MinValue;
            pages.Add("== Decisions, newest first ==");
            if (ts.Motions.Count == 0)
                pages.Add("- Nothing put to the council yet.");
            var motions = new List<CouncilMotion>(ts.Motions);
            motions.Sort((a, b) => a.Day != b.Day ? b.Day.CompareTo(a.Day) : b.Id.CompareTo(a.Id));
            foreach (CouncilMotion m in motions)
            {
                if (m.Day != day)
                {
                    day = m.Day;
                    pages.Add("-- " + Date(day) + " --");
                }
                pages.Add("- " + m.Text + ": " + Verdict(m) + (m.ByName.Length > 0 ? " Put by " + m.ByName + "." : "") + (m.Why.Length > 0 ? " Why: " + m.Why + "." : ""));
            }
        }

        static string Verdict(CouncilMotion m)
        {
            string votes = m.Yes + " for, " + m.No + " against";
            switch (m.Status)
            {
                case "open": return "still to be voted on.";
                case "saving": return "AGREED (" + votes + "), saving for it: " + m.Saved + " of " + m.Cost + " gold set aside.";
                case "passed": return "PASSED (" + votes + ").";
                case "done": return "PASSED and done (" + votes + ").";
                default: return "REFUSED (" + votes + ").";
            }
        }

        static void Works(List<string> pages, TownSim ts, bool town)
        {
            List<Project> list = ts.Projects.FindAll(p => IsTownWork(p) == town);
            list.Sort((a, b) => b.Id.CompareTo(a.Id));
            if (list.Count == 0)
            {
                pages.Add(town ? "The council has not built anything yet." : "No citizen has built a house or shop yet.");
                return;
            }
            foreach (Project p in list)
            {
                pages.Add("== " + Cap(p.Name) + " ==");
                if (!town)
                    pages.Add("- Owner: " + p.OwnerName + " (" + p.Kind + ").");
                else
                    pages.Add("- A " + p.Kind + " of the town" + (p.OwnerName.Length > 0 ? ", proposed by " + p.OwnerName : "") + ".");
                pages.Add("- " + State(p));
                if (p.Cost > 0)
                    pages.Add("- Cost " + p.Cost + " gold; " + p.Funds + " gold still set aside for it.");
                if (p.Workers.Count > 0)
                    pages.Add("- Builders: " + Names(p.Workers) + ".");
            }
        }

        static string State(Project p)
        {
            switch (p.Status)
            {
                case "done": return "Finished " + Date(p.DoneDay) + (p.StartDay >= 0 ? ", begun " + Date(p.StartDay) : "") + ".";
                case "building": return "Being built: " + p.Progress + "% done" + (p.StartDay >= 0 ? ", begun " + Date(p.StartDay) : "") + ".";
                case "permit": return "Waiting for the council's leave to build.";
                case "stalled": return "Stalled at " + p.Progress + "% - no coin or no builders.";
                case "refused": return "The council refused it.";
                case "seized": return "Taken by the town for unpaid debts.";
                default: return p.Status + ".";
            }
        }

        static void People(List<string> pages, List<NpcProfile> folk)
        {
            List<NpcProfile> alive = folk.FindAll(p => p.Status != "dead");
            pages.Add("== Who lives here: " + alive.Count + " ==");
            var trades = new List<string>();
            foreach (NpcProfile p in alive)
                trades.Add(string.IsNullOrEmpty(p.Occupation) ? "no trade" : p.Occupation);
            foreach (KeyValuePair<string, int> g in Tally(trades))
                pages.Add("- " + g.Value + " " + g.Key);
            pages.Add("== How they are ==");
            var states = new List<string>();
            foreach (NpcProfile p in folk)
                states.Add(StatusWord(p.Status));
            foreach (KeyValuePair<string, int> g in Tally(states))
                pages.Add("- " + g.Value + " " + g.Key);
            int away = alive.FindAll(p => NpcSimStore.Life(p).TripBackDay >= 0).Count;
            if (away > 0)
                pages.Add("- " + away + " on a trip to another town.");
            pages.Add("== Wealthiest ==");
            var rich = new List<NpcProfile>(alive);
            rich.Sort((a, b) => b.Gold.CompareTo(a.Gold));
            for (int i = 0; i < rich.Count && i < 5; i++)
                pages.Add("- " + rich[i].Name + " (" + rich[i].Occupation + "): " + rich[i].Gold + " gold" + (rich[i].HasShop && rich[i].ShopName.Length > 0 ? ", owns " + rich[i].ShopName : "") + ".");
            pages.Add("== What life has taught them ==");
            int shown = 0;
            foreach (NpcProfile p in alive)
            {
                List<string> lessons = NpcSimStore.Life(p).Lessons;
                if (lessons.Count == 0 || shown >= 8)
                    continue;
                string last = lessons[lessons.Count - 1];
                pages.Add("- " + p.Name + ": " + last.Substring(last.IndexOf('|') + 1));
                shown++;
            }
            if (shown == 0)
                pages.Add("- Nothing yet.");
        }

        static string StatusWord(string status)
        {
            switch (status)
            {
                case "home": return "going about their lives";
                case "with_player": return "with you or on your errand";
                case "away": return "away";
                case "dead": return "dead";
                default: return status;
            }
        }

        static void Safety(List<string> pages, TownState t, TownSim ts)
        {
            pages.Add(ts.GuardFund > 0 ? "The council pays for extra watch: " + ts.GuardFund + " more days." : "The watch walks its usual rounds.");
            if (!string.IsNullOrEmpty(ts.Blocked))
                pages.Add("The road is cut: " + ts.Blocked + ".");
            foreach (Crisis c in NpcWorldStore.World.Crises.FindAll(x => x.Region == t.Region && x.Town == t.Town && !x.Over))
                pages.Add("Happening now: a " + c.Kind + " since " + Date(c.StartDay) + ".");
            pages.Add("== Violence, crime and defence, newest first ==");
            int n = 0;
            for (int i = ts.History.Count - 1; i >= 0; i--)
            {
                string[] f = ts.History[i].Split('|');
                if (f.Length < 3 || (f[1] != "violence" && f[1] != "crime" && f[1] != "defence" && f[1] != "watch" && f[1] != "rescue"))
                    continue;
                pages.Add("- " + Date(Day(f[0])) + ": " + f[2]);
                n++;
            }
            if (n == 0)
                pages.Add("- Nothing recorded - a quiet town.");
        }

        static void Chronicle(List<string> pages, TownSim ts)
        {
            int day = int.MinValue;
            for (int i = ts.History.Count - 1; i >= 0; i--)
            {
                string[] f = ts.History[i].Split('|');
                // Reason: bookkeeping rows (which street-talk line was shown) are not the town's history.
                if (f.Length < 3 || (f[2] = NpcJournalWorld.HistoryText(f[1], f[2])).Length == 0)
                    continue;
                int d = Day(f[0]);
                if (d != day)
                {
                    day = d;
                    pages.Add("== " + NpcDays.Full(d) + " ==");
                }
                string kind;
                pages.Add("- " + (KindWords.TryGetValue(f[1], out kind) ? kind : Cap(f[1])) + ": " + f[2]);
            }
        }

        /// <summary>How many times each word appears, most first.</summary>
        static List<KeyValuePair<string, int>> Tally(List<string> words)
        {
            var counts = new Dictionary<string, int>();
            foreach (string w in words)
                counts[w] = counts.ContainsKey(w) ? counts[w] + 1 : 1;
            var list = new List<KeyValuePair<string, int>>(counts);
            list.Sort((a, b) => b.Value.CompareTo(a.Value));
            return list;
        }

        static string Names(List<string> keys)
        {
            var names = new List<string>();
            foreach (string k in keys)
            {
                NpcProfile p = NpcProfileStore.FindByKey(k);
                if (p != null)
                    names.Add(p.Name);
            }
            return names.Count > 0 ? string.Join(", ", names.ToArray()) : "unknown";
        }

        static int Day(string s)
        {
            int d;
            return int.TryParse(s, out d) ? d : 0;
        }

        static string Date(int day)
        {
            return day >= 0 ? NpcTownJournal.Date(day, true) : "on a day not recorded";
        }

        static string Cap(string s)
        {
            return string.IsNullOrEmpty(s) ? "" : char.ToUpperInvariant(s[0]) + s.Substring(1);
        }
    }

    /// <summary>One town's overview: a row per subject, each opening the full page.</summary>
    public class CityOverviewWindow : NpcMenuWindow
    {
        readonly TownState town;

        public CityOverviewWindow(IUserInterfaceManager uiManager, IUserInterfaceWindow previous, TownState t) : base(uiManager, previous)
        {
            town = t;
        }

        protected override void Build()
        {
            Heading(town.Town + " - city overview", "The town's own record by subject: its purse, what it owns, the council's decisions, what was built and by whom, its people and its safety.");
            for (int i = 0; i < NpcCityOverview.Subjects.Length; i++)
            {
                int subject = i;
                Row(NpcCityOverview.Subjects[i], () => Read(town.Town + " - " + NpcCityOverview.Subjects[subject], NpcCityOverview.Page(town, subject)));
            }
        }
    }
}
