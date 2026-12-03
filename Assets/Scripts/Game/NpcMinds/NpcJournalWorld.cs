// NPC Minds - journal sources for the towns the player knows: each town's council, proposals, votes and building
// works, read from the town simulation. A council's page lists its councillors, every proposal and work (each opens
// its own entry), its feasts and the whole of the town's remembered history. People are in NpcJournalPeople.
using System.Collections.Generic;
using DaggerfallWorkshop.Game;
using UnityEngine;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using FullSerializer;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static class NpcJournalWorld
    {
        /// <summary>Player stands in this sim town right now.</summary>
        static bool IsHere(TownSim t)
        {
            if (t == null) return false;
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            return gps != null && gps.CurrentLocation.Loaded && t.Town == gps.CurrentLocation.Name && t.Region == gps.CurrentRegionName;
        }

        public static string Feeling(int d)
        {
            return d >= 60 ? "devoted" : d >= 25 ? "friendly" : d > -25 ? "neutral" : d > -60 ? "unfriendly" : "hostile";
        }

        public static void AddCity(List<JEntry> all)
        {
            foreach (TownSim t in NpcSimStore.State.Towns)
            {
                if (NpcWorldStore.World.Towns.Find(x => x.Town == t.Town && x.Region == t.Region) == null)
                    continue;
                // Reason: heal stuck passed permits/works before listing so City Open matches carried-out truth.
                TownState tw = NpcWorldStore.World.Towns.Find(x => x.Town == t.Town && x.Region == t.Region);
                NpcPolitics.EnsureBuilt(tw, t);
                if (t.Purse >= 0 || t.Council.Count > 0)
                    all.Add(Council(t));
                foreach (CouncilMotion m in t.Motions)
                    all.Add(Motion(t, m));
                foreach (Project pr in t.Projects)
                    all.Add(Work(t, pr));
            }
        }

        static JEntry Council(TownSim t)
        {
            var e = new JEntry { Id = "town:" + t.Key, Cat = JCat.City, Title = "Council of " + t.Town, Status = JStatus.Info, StatusText = "Town" }.At(t.Region, t.Town);
            var names = new List<string>();
            foreach (string key in t.Council)
            {
                NpcProfile p = NpcProfileStore.FindByKey(key);
                if (p != null)
                {
                    names.Add(p.Name);
                    e.Person(p.Name);
                }
            }
            int open = t.Motions.FindAll(m => m.Status == "open").Count;
            bool busy = open > 0 || t.Projects.Exists(p => p != null && (p.Status == "building" || p.Status == "permit" || p.Status == "stalled"));
            // Reason: R9 - idle distant councils stayed "active" forever and padded City to 50+.
            e.Open = IsHere(t) || busy;
            e.Summary = (names.Count > 0 ? names.Count + " on the council" : "No council elected yet") + (open > 0 ? ", " + open + " open proposal" + (open == 1 ? "" : "s") : "");
            e.Description = "How " + t.Town + " is run, as far as you know.";
            e.Source = "The town of " + t.Town;
            e.Confirm = "Kept by the town simulation";
            e.Fact("Council", names.Count > 0 ? string.Join(", ", names.ToArray()) : "Not elected yet");
            if (t.ElectedDay >= 0) e.Fact("Elected", NpcTownJournal.Date(t.ElectedDay, true));
            if (t.NextElectionDay >= 0) e.Fact("Next election", NpcTownJournal.Date(t.NextElectionDay, true));
            if (t.Purse >= 0) e.Fact("Town purse", t.Purse + " gold");
            if (t.FoodStock >= 0) e.Fact("Food in the market", t.FoodStock + " meals at " + t.FoodPrice + " gold");
            e.Fact("Tax", t.TaxPercent + "%");
            if (t.Granary > 0) e.Fact("Granary", t.Granary + " meals stored");
            if (t.GuardFund > 0) e.Fact("Extra watch", t.GuardFund + " days paid");
            e.Fact("Road", string.IsNullOrEmpty(t.Blocked) ? "Open" : "Blocked - " + t.Blocked);
            if (!string.IsNullOrEmpty(t.Wanted)) e.Fact("Wanted", t.Wanted.Split('|')[0]);
            if (t.Festivals.Count > 0) e.Fact("Festivals", string.Join(", ", t.Festivals.ConvertAll(f => f.Name).ToArray()));
            if (t.Fairs != null && t.Fairs.Count > 0) e.Fact("Fairs", t.Fairs.Count + " voted, the latest kept on the town record");
            if (!string.IsNullOrEmpty(t.Cleaners)) e.Fact("Street crew", "Two townspeople are sent when a body is left in the streets");
            NpcJournalData.Link("town", t.Region + "|" + t.Town, e.Id);
            TownSim town = t;
            e.More = x => FillCouncil(x, town);
            // Reason: T7.08 - exact books without meeting a councillor are inspection data, not player knowledge.
            NpcLegible.SoftenCityBooks(e, t, NpcLegible.MetCouncillor(t));
            return e;
        }

        /// <summary>The long parts of a council's page, gathered when it is opened.</summary>
        static void FillCouncil(JEntry e, TownSim t)
        {
            JSection s = e.Section("Councillors", t.Council.Count > 0 ? "" : "No council has been elected yet.");
            foreach (string key in t.Council)
            {
                NpcProfile p = NpcProfileStore.FindByKey(key);
                if (p == null)
                    continue;
                string job = !string.IsNullOrEmpty(p.Occupation) ? p.Occupation : p.Role;
                // Reason: a councillor the player never met has no page of their own - the name stays plain text.
                s.Add(NpcJournalText.Cap(job), p.Name + (p.TimesMet > 0 ? "" : "  (not met)"), NpcJournalData.IdOf("person", p.Name));
            }
            Matters(e, t, "Open proposals", "Waiting for a vote, or being saved for.", m => m.Status != "done" && m.Status != "failed" && m.Status != "passed");
            Matters(e, t, "Passed, being carried out", "", m => m.Status == "passed");
            Matters(e, t, "Decided proposals", "Carried out or rejected, newest first.", m => m.Status == "done" || m.Status == "failed");
            if (t.Projects.Count > 0)
            {
                JSection w = e.Section("Works and buildings", "Each opens its entry.");
                for (int i = t.Projects.Count - 1; i >= 0; i--)
                {
                    Project pr = t.Projects[i];
                    if (pr == null)
                        continue;
                    JEntry x = NpcJournalData.Find("project:" + t.Key + ":" + pr.Id);
                    w.Add(x != null ? NpcJournalText.Label(x) : NpcJournalText.Cap(pr.Status), NpcJournalText.Cap(pr.Name) + "  -  " + pr.Progress + "%", x != null ? x.Id : "");
                }
            }
            // Reason: D21 - who is known for what, and the know-how the town wrote down.
            NpcSkillShow.Town(e, t);
            if (t.Festivals.Count > 0)
            {
                JSection f = e.Section("Feast days", "Days the town keeps, and what they remember.");
                foreach (Festival fe in t.Festivals)
                    f.Add(fe.Name, (string.IsNullOrEmpty(fe.Why) ? "Kept every year" : NpcJournalText.Cap(fe.Why)) +
                        (string.IsNullOrEmpty(fe.Founders) ? "" : ". Founded by " + fe.Founders) + (fe.LastHeldYear > 0 ? ". Last held in 3E " + fe.LastHeldYear : "") + ".");
            }
            var rows = new List<string[]>();
            for (int i = t.History.Count - 1; i >= 0; i--)
            {
                string[] f = t.History[i].Split('|');
                string text = HistoryText(f.Length > 2 ? f[1] : "", f.Length > 2 ? f[2] : t.History[i]);
                if (text.Length > 0)
                    rows.Add(new[] { f[0], text, f.Length > 3 ? f[3] : "" });
            }
            if (rows.Count > 0)
            {
                JSection h = e.Section("What the town remembers", rows.Count + (rows.Count == 1 ? " thing" : " things") + ", newest first.");
                foreach (string[] f in rows)
                {
                    int day;
                    if (!int.TryParse(f[0], out day))
                        day = -1;
                    string names = f[2].Length > 0 ? "  (" + f[2] + ")" : "";
                    h.Add(day >= 0 ? NpcDays.Label(day) : "", NpcJournalText.Cap(NpcJournalText.Clean(f[1])) + names, day >= 0 ? NpcJournalData.IdOf("day", day.ToString()) : "");
                }
            }
        }

        /// <summary>What a stored history row tells a reader: "" for the game's own bookkeeping (which street-talk line
        /// was already shown, test rows), and without the tag a reminder is stored under.</summary>
        public static string HistoryText(string kind, string text)
        {
            text = text ?? "";
            if (kind == "chat" || kind == "test" || text.StartsWith("chat-line-") || text.StartsWith("chat-shown-"))
                return "";
            if (text.StartsWith("elect-remind-"))
            {
                int space = text.IndexOf(' ');
                text = space > 0 ? text.Substring(space + 1) : "";
            }
            return text;
        }

        static void Matters(JEntry e, TownSim t, string title, string note, System.Predicate<CouncilMotion> which)
        {
            List<CouncilMotion> rows = t.Motions.FindAll(which);
            if (rows.Count == 0)
                return;
            JSection s = e.Section(title, note);
            for (int i = rows.Count - 1; i >= 0; i--)
            {
                JEntry x = NpcJournalData.Find("motion:" + t.Key + ":" + rows[i].Id);
                s.Add(NpcDays.Label(rows[i].Day), NpcJournalText.Cap(rows[i].Text) + (x != null ? "  (" + NpcJournalText.Label(x) + ")" : ""), x != null ? x.Id : "");
            }
        }

        /// <summary>A proposal's own record: each stage it went through, and who stood behind it.</summary>
        static void FillMotion(JEntry e, TownSim t, CouncilMotion m)
        {
            if (m.History.Count > 0)
            {
                JSection s = e.Section("How it went", "Every stage the council recorded.");
                foreach (string line in m.History)
                {
                    int bar = line.IndexOf('|'), day;
                    if (bar > 0 && int.TryParse(line.Substring(0, bar), out day))
                        s.Add(NpcDays.Label(day), NpcJournalText.Cap(NpcJournalText.Clean(line.Substring(bar + 1))), NpcJournalData.IdOf("day", day.ToString()));
                    else
                        s.Add("", NpcJournalText.Cap(NpcJournalText.Clean(line)));
                }
            }
            var backers = new List<NpcProfile>();
            foreach (string key in m.Supporters)
            {
                NpcProfile p = key.IndexOf('|') < 0 ? NpcProfileStore.FindByKey(key) : null;
                if (p != null && !backers.Contains(p))
                    backers.Add(p);
            }
            if (backers.Count > 0)
            {
                JSection s = e.Section("Who stood behind it", backers.Count + (backers.Count == 1 ? " townsperson" : " townspeople") + " put their name to it.");
                foreach (NpcProfile p in backers)
                    s.Add("", p.Name, NpcJournalData.IdOf("person", p.Name));
            }
            e.Section("See also").Add("Council", "Council of " + t.Town, NpcJournalData.IdOf("town", t.Region + "|" + t.Town))
                                 .Add("Day", NpcJournalText.DayName(m.Day), NpcJournalData.IdOf("day", m.Day.ToString()));
        }

        static JEntry Motion(TownSim t, CouncilMotion m)
        {
            var e = new JEntry { Id = "motion:" + t.Key + ":" + m.Id, Cat = JCat.City, Title = NpcJournalText.Cap(m.Text) }.At(t.Region, t.Town);
            // Reason: a motion about works (a permit) names the project's id as its target - its plot is where it happens.
            e.AtSite(t.Projects.Find(p => p.Id.ToString() == m.Target));
            e.Received = m.Day;
            e.Person(m.ByName);
            e.Source = string.IsNullOrEmpty(m.ByName) ? "The council of " + t.Town : "Proposed by " + m.ByName;
            e.Confirm = "Recorded by the council";
            e.Description = string.IsNullOrEmpty(m.Why) ? "Put to the council of " + t.Town + "." : "Why: " + NpcJournalText.Cap(m.Why);
            e.Fact("Proposal", NpcJournalText.Cap(m.Kind));
            e.Fact("Proposed by", m.ByName);
            if (m.Cost > 0) e.Fact("Cost", m.Cost + " gold from the town purse");
            e.Fact("Votes", m.Status == "open" ? "Not counted yet" : m.Yes + " for, " + m.No + " against");
            e.Step("Put to the council", JStep.Done);
            e.Step("Vote", m.Status == "open" ? JStep.Now : m.Status == "failed" ? JStep.Failed : JStep.Done);
            if (m.Status != "failed")
                e.Step("Carried out", m.Status == "done" ? JStep.Done : m.Status == "passed" ? JStep.Now : JStep.Todo);
            switch (m.Status)
            {
                case "open": e.Status = JStatus.Waiting; e.StatusText = "Open vote"; break;
                case "saving": e.Status = JStatus.Waiting; e.StatusText = "Saving"; e.Fact("Decision", "Agreed - saving " + m.Saved + " of " + m.Cost + " gold"); break;
                case "passed": e.Status = JStatus.Active; e.StatusText = "Passed"; e.Fact("Decision", "Passed - being carried out"); break;
                case "done": e.Status = JStatus.Done; e.StatusText = "Carried out"; e.Open = false; e.Fact("Decision", "Passed and carried out"); break;
                default: e.Status = JStatus.Failed; e.StatusText = "Rejected"; e.Open = false; e.Fact("Decision", "Rejected"); break;
            }
            // Reason: R9 - old passed motions in other towns stayed Open and padded City; keep open votes always.
            if (e.Open && m.Status != "open" && !IsHere(t) && NpcProfileStore.CurrentDay() - m.Day > 14)
                e.Open = false;
            e.Summary = e.StatusText + " - " + e.Source;
            TownSim town = t;
            CouncilMotion motion = m;
            e.More = x => FillMotion(x, town, motion);
            return e;
        }

        static JEntry Work(TownSim t, Project pr)
        {
            var e = new JEntry { Id = "project:" + t.Key + ":" + pr.Id, Cat = JCat.City, Title = NpcJournalText.Cap(pr.Name) }.At(t.Region, t.Town).AtSite(pr);
            e.Received = pr.StartDay;
            e.EventDay = pr.DoneDay;
            e.Person(pr.OwnerName);
            var workers = new List<string>();
            foreach (string key in pr.Workers)
            {
                NpcProfile w = NpcProfileStore.FindByKey(key);
                if (w != null)
                    workers.Add(w.Name);
            }
            e.Source = string.IsNullOrEmpty(pr.OwnerName) ? "The town of " + t.Town : "Built for " + pr.OwnerName;
            e.Confirm = "Kept by the town simulation";
            bool town = pr.Kind != "house" && pr.Kind != "shop";
            e.Description = (town ? "Public works of " + t.Town : "A " + pr.Kind + " for " + pr.OwnerName) + ".";
            e.Fact("Kind", NpcJournalText.Cap(pr.Kind));
            e.Fact("Assigned work", workers.Count > 0 ? string.Join(", ", workers.ToArray()) : "No one working on it now");
            e.Fact("Progress", pr.Progress + "%");
            if (pr.Cost > 0) e.Fact("Funds", pr.Funds + " of " + pr.Cost + " gold");
            bool permitted = pr.Status != "permit" && pr.Status != "refused";
            e.Step("Permit granted", pr.Status == "permit" ? JStep.Now : pr.Status == "refused" ? JStep.Failed : JStep.Done);
            if (pr.Cost > 0)
                e.Step("Money set aside (" + pr.Funds + " of " + pr.Cost + " gold)", pr.Funds >= pr.Cost || pr.Status == "done" ? JStep.Done : permitted ? JStep.Now : JStep.Todo);
            e.Step("Built (" + pr.Progress + "%)", pr.Status == "done" ? JStep.Done : pr.Status == "seized" ? JStep.Failed : pr.Status == "building" ? JStep.Now : JStep.Todo);
            switch (pr.Status)
            {
                case "permit": e.Status = JStatus.Waiting; e.StatusText = "Awaiting permit"; break;
                case "building": e.Status = JStatus.Active; e.StatusText = "Building"; break;
                case "stalled": e.Status = JStatus.Waiting; e.StatusText = "Stalled"; break;
                case "done": e.Status = JStatus.Done; e.StatusText = "Built"; e.Open = false; break;
                case "refused": e.Status = JStatus.Failed; e.StatusText = "Refused"; e.Open = false; break;
                default: e.Status = JStatus.Cancelled; e.StatusText = NpcJournalText.Cap(pr.Status); e.Open = false; break;
            }
            e.Summary = e.StatusText + " - " + pr.Progress + "% - " + e.Source;
            if (pr.StartDay >= 0) e.Fact("Begun", NpcJournalText.When(pr.StartDay));
            if (pr.LastWorkDay >= 0 && pr.Status != "done") e.Fact("Last worked on", NpcJournalText.When(pr.LastWorkDay));
            if (pr.DoneDay >= 0) e.Fact("Finished", NpcJournalText.When(pr.DoneDay));
            TownSim sim = t;
            e.More = x => x.Section("See also").Add("Council", "Council of " + sim.Town, NpcJournalData.IdOf("town", sim.Region + "|" + sim.Town));
            return e;
        }
    }
}
