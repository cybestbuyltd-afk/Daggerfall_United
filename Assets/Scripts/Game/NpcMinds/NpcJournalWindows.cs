// NPC Minds - the journal (J), in sections: help, story book, today so far, plans, notes, mystery, your stories and
// the town journals. A town opens by topic (your doings, people, crime, danger, trade, town talk); every page shows
// the whole text grouped by day, so nothing is cut off.
using System.Collections.Generic;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterface;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using FullSerializer;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static class NpcJournalTopics
    {
        public static readonly string[] Names =
        {
            "Your doings", "People and their lives", "Crime, the watch, fights", "Deaths and danger", "Trade and money", "Town talk"
        };

        public static readonly string[] About =
        {
            "What you did here and the plans you made with people: who set out with you, where, and how it ended.",
            "Friendships, quarrels, love, weddings, children, work, goals and the daily life of the townsfolk.",
            "Thefts, fights, jailings, trials and the city watch - including every time the watch came for you, and why.",
            "Deaths, wounds, illness, raids, fires, famine, monsters and dangerous adventures.",
            "Shops opened, trade, debts, wages, gold given and lost, and your investments.",
            "What people said and planned, claims you made and how the town debated them, rumours and news."
        };

        static readonly string[][] Words =
        {
            new[] { "set out", " - done", " - failed", "you took", "the stranger finished", "the stranger failed", "you arrived", "with the stranger", "for the stranger" },
            new string[0],
            new[] { "watch", "guard", "thief", "theft", "stole", "jail", "trial", "fine", "fight", "blows", "brawl", "attack", "crime", "assault", "witch", "exile" },
            new[] { "dead", "died", "dies", "killed", "murder", "death", "wound", "injur", "fell ill", "illness", "sick", "plague", " raid", "fire", "famine", "monster", "dungeon", "grief", "mourn" },
            new[] { "gold", "shop", "trade", "market", "sold", "bought", "invest", "debt", "coin", "wage", "business", "stall", "price" },
            new[] { "claim", "debate", "rumo", "says", "believe", "doubt", "news", "gossip" }
        };

        /// <summary>The topic of one journal line (people and their lives when nothing else fits).</summary>
        public static int Of(string text)
        {
            // Reason: "Name: I shall warn my family" is a resident's own reaction - town talk unless the words say
            // otherwise; only the words are matched, since names hide keywords ("Lysolda" holds "sold").
            int colon = text.IndexOf(": ");
            bool said = colon > 0 && colon < 40 && !text.Contains(" set out") && !text.Contains(" - Done") && !text.Contains(" - Failed");
            string t = (said ? text.Substring(colon + 2) : text).ToLowerInvariant();
            foreach (int topic in new[] { 0, 5, 3, 2, 4 })
                foreach (string w in Words[topic])
                    if (t.Contains(w))
                        return topic;
            return said ? 5 : 1;
        }

        /// <summary>Journal lines as pages: a heading per day, then a bullet per happening.</summary>
        public static List<string> Pages(TownState t, int topic)
        {
            var pages = new List<string>();
            if (topic >= 0)
                pages.Add(About[topic]);
            int day = int.MinValue;
            for (int i = t.Journal.Count - 1; i >= 0; i--)
            {
                string text = NpcTownJournal.Text(t.Journal[i]);
                if (topic >= 0 && Of(text) != topic)
                    continue;
                int d = NpcTownJournal.Day(t.Journal[i]);
                if (d != day)
                {
                    pages.Add("== " + NpcDays.Full(d) + " ==");
                    day = d;
                }
                pages.Add("- " + NpcDays.Untagged(text));
            }
            if (day == int.MinValue)
                pages.Add("Nothing of this kind has happened here yet.");
            return pages;
        }

        public static int Count(TownState t, int topic)
        {
            int n = 0;
            foreach (string e in t.Journal)
                if (Of(NpcTownJournal.Text(e)) == topic)
                    n++;
            return n;
        }
    }

    /// <summary>The journal's front page.</summary>
    public class TownListWindow : NpcMenuWindow
    {
        public TownListWindow(IUserInterfaceManager uiManager, IUserInterfaceWindow previous) : base(uiManager, previous) { }

        protected override void Build()
        {
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            string here = gps.CurrentLocation.Loaded ? gps.CurrentRegionName + "|" + gps.CurrentLocation.Name : "";
            if (here != "")
                NpcTownJournal.Arrive(gps.CurrentRegionName, gps.CurrentLocation.Name);
            Heading("NPC MINDS JOURNAL", NpcHelpText.JournalIntro);
            List<LogEntry> notes = NpcStoryLog.OfKind("note").FindAll(e => !e.Text.StartsWith("Plan result: "));
            if (notes.Count > 0)
                Row("Notes (" + notes.Count + ")", () => Read("Notes", Notes(notes)));

            var sagas = new List<SagaState>(NpcWorldStore.World.Sagas);
            sagas.Reverse();
            if (sagas.Count > 0)
            {
                Heading("Your stories", "Living stories - your own main quests, written as you play them. * marks the one still running. Open one to see what to do now and every chapter.");
                foreach (SagaState s in sagas)
                {
                    SagaState saga = s;
                    Row((s.Ended ? "  " : "* ") + NpcJournalText.Story(s.Title) + (s.Ended ? " (ended)" : ""), () => uiManager.PushWindow(new SagaWindow(uiManager, this, saga)));
                }
            }

            var towns = new List<TownState>();
            foreach (TownState t in NpcWorldStore.World.Towns)
                if (t.Journal.Count > 0 || t.Key == here)
                    towns.Add(t);
            towns.Sort((a, b) => a.Key == here ? -1 : b.Key == here ? 1 : LastDay(b).CompareTo(LastDay(a)));
            Heading("Town journals", "Every town you visited keeps a dated record of what really happened there. The town you are in comes first. Open a town to read it by topic or all at once.");
            foreach (TownState t in towns)
            {
                TownState town = t;
                Row(t.Town + (t.Key == here ? " (here)" : "") + " - " + t.Journal.Count, () => uiManager.PushWindow(new TownEntriesWindow(uiManager, this, town)));
            }
            if (towns.Count == 0)
                Row("(no town visited yet)", null);
        }

        static List<string> Notes(List<LogEntry> notes)
        {
            var pages = new List<string> { "Rumours, jobs, letters, secrets and meetings - newest first. They are also in the game's own notebook.", "" };
            int day = int.MinValue;
            for (int i = notes.Count - 1; i >= 0; i--)
            {
                if (notes[i].Day != day)
                {
                    day = notes[i].Day;
                    pages.Add("== " + NpcDays.Full(day) + " ==");
                }
                pages.Add("- " + (string.IsNullOrEmpty(notes[i].Place) ? "" : notes[i].Place + ": ") + notes[i].Text);
            }
            return pages;
        }

        static int LastDay(TownState t)
        {
            return t.Journal.Count > 0 ? NpcTownJournal.Day(t.Journal[t.Journal.Count - 1]) : int.MaxValue;
        }
    }

    /// <summary>One story: what to do now, the plan running, then every chapter (newest first).</summary>
    public class SagaWindow : NpcMenuWindow
    {
        readonly SagaState saga;

        public SagaWindow(IUserInterfaceManager uiManager, IUserInterfaceWindow previous, SagaState s) : base(uiManager, previous)
        {
            saga = s;
        }

        protected override void Build()
        {
            Row("About: " + saga.Title, () => Read(saga.Title, new List<string> { saga.Premise }));
            Row("NOW: " + saga.Objective, () => Read("What to do now", Now()));
            for (int i = saga.Chapters.Count - 1; i >= 0; i--)
            {
                string[] c = saga.Chapters[i].Split(new[] { '|' }, 3);
                if (c.Length < 3)
                    continue;
                int day = NpcTownJournal.Day(c[0] + "|");
                string title = c[1], text = c[2];
                Row(NpcTownJournal.Date(day, false) + ": " + title, () => Read(title, new List<string> { NpcTownJournal.Date(day, true), "", text }));
            }
            if (!saga.Ended)
                Row("(Walk away from this story)", () =>
                {
                    NpcSaga.Abandon();
                    NpcHud.Say("You walk away from " + saga.Title + ".");
                    CloseWindow();
                });
        }

        List<string> Now()
        {
            var pages = new List<string> { saga.Objective };
            ActivePlan plan = NpcPlan.All.Find(x => x.Story && !x.Waiting);
            if (!saga.Ended && plan != null)
            {
                pages.Add("== The plan ==");
                foreach (PlanStep st in plan.Steps)
                    pages.Add("- " + (st.Skipped ? "[did not happen] " : st.Done ? "[done] " : "") + NpcPlan.Describe(st));
            }
            return pages;
        }
    }

    /// <summary>One town's journal: about the town, everything by day, or one topic.</summary>
    public class TownEntriesWindow : NpcMenuWindow
    {
        readonly TownState town;

        public TownEntriesWindow(IUserInterfaceManager uiManager, IUserInterfaceWindow previous, TownState t) : base(uiManager, previous)
        {
            town = t;
        }

        protected override void Build()
        {
            Heading(town.Town, null);
            Row("About this town", () => Read(town.Town, About()));
            Row("City overview (owns, council, buildings, people...)", () => uiManager.PushWindow(new CityOverviewWindow(uiManager, this, town)));
            Row("Everything, day by day (" + town.Journal.Count + ")", () => Read(town.Town + " - everything", NpcJournalTopics.Pages(town, -1)));
            for (int i = 0; i < NpcJournalTopics.Names.Length; i++)
            {
                int topic = i;
                int n = NpcJournalTopics.Count(town, topic);
                if (n > 0)
                    Row(NpcJournalTopics.Names[i] + " (" + n + ")", () => Read(town.Town + " - " + NpcJournalTopics.Names[topic], NpcJournalTopics.Pages(town, topic)));
            }
        }

        List<string> About()
        {
            var pages = new List<string>
            {
                "Region: " + town.Region,
                "What the town thinks of you: " + NpcWorldStore.StandingWord(town.Standing) + " (" + town.Standing + ")",
                "People you know here: " + NpcProfileStore.AllInTown(town.Region, town.Town).Count,
                "Things recorded: " + town.Journal.Count
            };
            if (town.Journal.Count > 0)
                pages.Add("Since: " + NpcTownJournal.Date(NpcTownJournal.Day(town.Journal[0]), true));
            if (town.BanishedUntilDay >= NpcProfileStore.CurrentDay())
                pages.Add("The townsfolk drove you out - they shun you until " + NpcTownJournal.Date(town.BanishedUntilDay, true) + ".");
            pages.Add("");
            pages.Add("Townsfolk know this journal: ask them what happened and they tell you in their own words.");
            return pages;
        }
    }
}
