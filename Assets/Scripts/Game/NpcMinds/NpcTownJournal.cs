// NPC Minds - the town journal (J): every town the player has visited keeps a dated record of what really happened
// there (adventures, shops, marriages, fights, thefts, trials, deaths, quests). Coming back catches the town up and
// tells the player how much happened; the townsfolk can talk about it too.
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using FullSerializer;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static class NpcTownJournal
    {
        const int SeedTarget = 8, SeedPerCheck = 3, Headlines = 2, ListChars = 34, NewsForNpc = 4;

        /// <summary>After the town caught up: tells the player what happened since they were last told.</summary>
        public static void Announce(TownState t, int days)
        {
            int fresh = t.Journal.Count - t.JournalSeen;
            if (fresh <= 0)
                return;
            if (days > 1)
                NpcHud.Say("While you were away, " + fresh + " thing" + (fresh == 1 ? "" : "s") + " happened in " + t.Town +
                                        ". Press " + NpcMindsConfig.Settings.JournalKey + " for the town journal.");
            for (int i = Mathf.Max(t.JournalSeen, t.Journal.Count - Headlines); i < t.Journal.Count; i++)
                NpcHud.Say(t.Town + ": " + Text(t.Journal[i]));
            t.JournalSeen = t.Journal.Count;
        }

        /// <summary>Prompt lines: what happened in town since this NPC last saw the player, so they can tell them.</summary>
        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            TownState t = NpcWorldStore.Town(p.Region, p.Town);
            var lines = new List<string>();
            for (int i = t.Journal.Count - 1; i >= 0 && lines.Count < NewsForNpc; i--)
            {
                if (Day(t.Journal[i]) < p.LastMetDay || t.Journal[i].Contains("for the first time"))
                    break;
                if (Talked(t.Journal[i]))
                    lines.Add(Text(t.Journal[i]));
            }
            if (lines.Count == 0)
                return;
            sb.Append("What has really happened in ").Append(p.Town).Append(" lately (tell the player about it when it fits, in your own words):\n");
            for (int i = lines.Count - 1; i >= 0; i--)
                sb.Append("- ").Append(lines[i]).Append('\n');
        }

        static readonly string[] Bookkeeping = { " set out: ", " - Done: ", " - Failed: ", " - Called off: ", "What came of it: ", "Plan result: ", " gave the stranger a job: " };

        /// <summary>
        /// A happening folk would talk about, not the record of a plan's steps.
        /// Reason: asked for rumours, a woman recited "Agristyr Hawkston and the stranger - Done: find someone who can break into a house".
        /// </summary>
        public static bool Talked(string entry)
        {
            foreach (string b in Bookkeeping)
                if (entry.Contains(b))
                    return false;
            return true;
        }

        /// <summary>A recent happening folk talk about, or "".</summary>
        public static string Rumour(TownState t, System.Random rng)
        {
            var heard = new List<string>();
            for (int i = t.Journal.Count - 1; i >= 0 && heard.Count < 8; i--)
                if (Talked(t.Journal[i]))
                    heard.Add(Text(t.Journal[i]));
            return heard.Count == 0 ? "" : heard[rng.Next(heard.Count)];
        }

        static readonly string[][] ToPlayer = { new[] { "The stranger's", "Your" }, new[] { "the stranger's", "your" },
            new[] { "The stranger is", "You are" }, new[] { "the stranger is", "you are" }, new[] { "The stranger", "You" }, new[] { "the stranger", "you" } };

        /// <summary>A journal line said to the player's face: "the stranger" is the one listening.</summary>
        public static string ToYou(string text)
        {
            foreach (string[] r in ToPlayer)
                text = text.Replace(r[0], r[1]);
            return text;
        }

        /// <summary>
        /// Gives a town some residents of its own from the people walking its streets.
        /// Reason: the simulation only lives through known people; a town where the player met nobody would stay empty.
        /// </summary>
        public static void Seed()
        {
            GameManager gm = GameManager.Instance;
            if (!NpcMindsConfig.Settings.SocietySim || !gm.PlayerGPS.CurrentLocation.Loaded || gm.PlayerEnterExit.IsPlayerInside)
                return;
            string region = gm.PlayerGPS.CurrentRegionName, town = gm.PlayerGPS.CurrentLocation.Name;
            int have = NpcProfileStore.AllInTown(region, town).Count;
            if (have >= SeedTarget)
                return;
            int added = 0;
            foreach (GameObject walker in DaggerfallWorkshop.ActiveGameObjectDatabase.GetActiveCivilianMobileObjects())
            {
                MobilePersonNPC npc = walker.GetComponent<MobilePersonNPC>();
                if (added >= SeedPerCheck || have + added >= SeedTarget)
                    break;
                if (npc == null || !npc.isActiveAndEnabled || npc.IsGuard || NpcPartnerBody.IsBody(npc) || string.IsNullOrEmpty(npc.NameNPC))
                    continue;
                NpcTarget target = NpcTarget.FromMobile(npc);
                if (NpcProfileStore.FindByKey(target.Key) != null)
                    continue;
                NpcProfile p = NpcProfileStore.GetOrCreate(target);
                p.FaceRecord = npc.PersonFaceRecordId;
                p.Outfit = npc.PersonOutfitVariant;
                p.LookRace = npc.DisplayRace.ToString();
                added++;
            }
            if (added > 0)
                NpcProfileStore.MarkDirty();
        }

        /// <summary>
        /// Opens the journal of the town the player is in. Reason: towns first seen before the journal existed (or with
        /// town life switched off) had no entry, so the journal claimed the player had visited nowhere.
        /// </summary>
        public static void Arrive(string region, string town)
        {
            if (string.IsNullOrEmpty(town))
                return;
            TownState t = NpcWorldStore.Town(region, town);
            if (t.Journal.Count > 0)
                return;
            NpcWorldStore.Record(t, "You arrived in " + town + (t.LastLifeDay < 0 ? " for the first time" : "") +
                                    ". This journal records what happens here.");
            t.JournalSeen = t.Journal.Count;
            NpcWorldStore.MarkDirty();
        }

        public static void Open()
        {
            NpcJournalWindow.Open();
        }

        public static int Day(string entry)
        {
            int bar = entry.IndexOf('|');
            int d;
            return bar > 0 && int.TryParse(entry.Substring(0, bar), out d) ? d : 0;
        }

        public static string Text(string entry)
        {
            int bar = entry.IndexOf('|');
            return bar >= 0 ? entry.Substring(bar + 1) : entry;
        }

        public static string Date(int day, bool longForm)
        {
            var dt = new DaggerfallDateTime();
            dt.FromClassicDaggerfallTime((uint)(day * 1440));
            if (longForm)
                return dt.DateString() + ", 3E " + dt.Year;
            string month = dt.MonthName;
            return (dt.Day + 1) + " " + (month.Length > 3 ? month.Substring(0, 3) : month);
        }

        public static string Short(string text)
        {
            return text.Length <= ListChars ? text : text.Substring(0, ListChars - 2) + "..";
        }
    }
}
