// NPC Minds - journal sources for the world around the player: the people they met, and each town's council,
// proposals, votes and building works, read from the saved profiles and the town simulation.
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
        const int MemoriesShown = 8, HistoryShown = 10;

        /// <summary>Player stands in this sim town right now.</summary>
        static bool IsHere(TownSim t)
        {
            if (t == null) return false;
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            return gps != null && gps.CurrentLocation.Loaded && t.Town == gps.CurrentLocation.Name && t.Region == gps.CurrentRegionName;
        }

        public static void AddPeople(List<JEntry> all)
        {
            foreach (NpcProfile p in NpcProfileStore.All())
            {
                if (p.TimesMet <= 0 || string.IsNullOrEmpty(p.Name) || p.Key.Contains("|past"))
                    continue;
                bool gone = p.Status == "dead" || p.Status == "exiled";
                var e = new JEntry { Id = "person:" + p.Key, Cat = JCat.People, PersonKey = p.Key, Title = p.Name, Open = !gone };
                e.Location = p.Town + (string.IsNullOrEmpty(p.Region) ? "" : ", " + p.Region);
                string job = !string.IsNullOrEmpty(p.Occupation) ? p.Occupation : p.Role;
                e.Summary = NpcJournalText.Cap(job) + (string.IsNullOrEmpty(p.Town) ? "" : " of " + p.Town) + " - " + Feeling(p.Disposition);
                e.Description = string.IsNullOrEmpty(p.Bio) ? "You know little about them yet." : p.Bio;
                e.Source = "You met them " + p.TimesMet + (p.TimesMet == 1 ? " time" : " times");
                e.Confirm = "Known in person";
                e.EventDay = p.LastMetDay;
                e.Fact("Known as", p.Name + (string.IsNullOrEmpty(p.Race) ? "" : ", " + p.Race) + (string.IsNullOrEmpty(p.Gender) ? "" : ", " + p.Gender));
                e.Fact("Work", NpcJournalText.Cap(job) + (p.HasShop && !string.IsNullOrEmpty(p.ShopName) ? " at " + p.ShopName : ""));
                e.Fact("Lives", string.IsNullOrEmpty(p.HomeName) ? "" : p.HomeName);
                e.Fact("Towards you", Feeling(p.Disposition) + " (" + p.Disposition + ")");
                e.Fact("Mood", p.Mood);
                e.Fact("Bond", p.Bond == "partner" ? "Your partner" : p.Bond == "sweetheart" ? "Your sweetheart" : "");
                e.Fact("Married to", p.Spouse);
                e.Fact("Where now", Where(p));
                e.Fact("Last met", p.LastMetDay >= 0 ? NpcJournalText.When(p.LastMetDay) : "");
                if (p.Relations.Count > 0)
                    e.Fact("Relationships", string.Join("; ", p.Relations.ToArray()));
                if (p.QuestsGiven > 0)
                    e.Fact("Work given to you", p.QuestsGiven + (p.QuestsGiven == 1 ? " job" : " jobs"));
                if (p.Promises != null)
                    foreach (NpcPromise pr in p.Promises)
                        e.Note(pr.Day, (pr.By == "player" ? "You promised: " : "They promised: ") + pr.Text + (pr.Done ? " (settled)" : ""));
                for (int i = Mathf.Max(0, p.Memories.Count - MemoriesShown); i < p.Memories.Count; i++)
                {
                    // Reason: T7.08 - private memories (hidden gold, unspoken secrets) stay out of the player journal.
                    if (!NpcLegible.PlayerFacing(p, p.Memories[i]))
                        continue;
                    e.Note(-1, "What " + NpcJournalText.First(p.Name) + " remembers: " + p.Memories[i]);
                }
                ActivePlan plan = NpcPlan.Of(p.Key);
                if (plan != null)
                    e.Fact("Plan with you", NpcJournalText.Cap(plan.Goal));
                e.Status = gone ? JStatus.Info : JStatus.Active;
                e.StatusText = p.Status == "dead" ? "Dead" : p.Status == "exiled" ? "Exiled" : Where(p) == "In town" ? "Known" : NpcJournalText.Cap(p.Status);
                all.Add(e);
            }
        }

        static string Where(NpcProfile p)
        {
            switch (p.Status)
            {
                case "home": return "In town";
                case "away": return "Away" + (string.IsNullOrEmpty(p.AwayPlace) ? "" : " - " + p.AwayPlace);
                case "injured": return "Injured";
                case "jailed": return "In jail";
                case "hiding": return "In hiding";
                case "kidnapped": return "Taken captive";
                case "with_player": return "With you";
                case "dead": return "Dead";
                case "exiled": return "Exiled";
                default: return NpcJournalText.Cap(p.Status);
            }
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
            for (int i = Mathf.Max(0, t.History.Count - HistoryShown); i < t.History.Count; i++)
            {
                string[] f = t.History[i].Split('|');
                int day;
                int.TryParse(f[0], out day);
                e.Note(day, f.Length > 2 ? f[2] : t.History[i]);
            }
            // Reason: T7.08 - exact books without meeting a councillor are inspection data, not player knowledge.
            NpcLegible.SoftenCityBooks(e, t, NpcLegible.MetCouncillor(t));
            return e;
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
            return e;
        }
    }
}
