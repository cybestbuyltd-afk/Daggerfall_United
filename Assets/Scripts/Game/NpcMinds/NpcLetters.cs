// NPC Minds - letters. People who care about the player write when they are far away: a partner who misses them,
// a friend with news from home, someone who still needs help. A courier brings the letter; it is kept in the notebook.
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using FullSerializer;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static class NpcLetters
    {
        const int DaysBetween = 3, FriendOpinion = 60, RecentWriters = 3;
        const float WriteChance = 0.5f;

        static string pendingKey;
        static bool writing;
        static float nextTry;

        /// <summary>Once a day: maybe someone far away picks up a quill.</summary>
        public static void Daily(int today)
        {
            WorldState w = NpcWorldStore.World;
            if (pendingKey != null || today - w.LastLetterDay < DaysBetween || UnityEngine.Random.value > WriteChance)
                return;
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            string here = gps.CurrentLocation.Loaded ? gps.CurrentLocation.Name : "";
            var writers = new List<NpcProfile>();
            foreach (NpcProfile p in NpcProfileStore.All())
            {
                if (p.Status == "dead" || p.Status == "jailed" || p.Status == "kidnapped" || p.Status == "away" || p.Status == "exiled" || p.Key.Contains("|past") || p.TimesMet < 2 || p.Town == here || w.LetterKeys.Contains(p.Key))
                    continue;
                bool needs = p.NeedText.Length > 0 && p.NeedQuest.Length == 0 && p.Disposition >= 10;
                if (p.Bond.Length > 0 || p.Disposition >= FriendOpinion || needs)
                    writers.Add(p);
            }
            if (writers.Count == 0)
                return;
            writers.Sort((a, b) => Weight(b).CompareTo(Weight(a)));
            pendingKey = writers[UnityEngine.Random.Range(0, Mathf.Min(3, writers.Count))].Key;
            w.LastLetterDay = today;
        }

        static int Weight(NpcProfile p)
        {
            return (p.Bond.Length > 0 ? 100 : 0) + p.Disposition + p.Sadness / 2;
        }

        /// <summary>The courier arrives when the player is free (on the HUD, not talking to anyone).</summary>
        public static void Tick()
        {
            if (pendingKey == null || writing || Time.realtimeSinceStartup < nextTry || NpcSession.Current != null)
                return;
            nextTry = Time.realtimeSinceStartup + 5f;
            if (!(DaggerfallUI.UIManager.TopWindow is DaggerfallHUD) || GameManager.Instance.AreEnemiesNearby())
                return;
            NpcProfile p = NpcProfileStore.FindByKey(pendingKey);
            if (p == null)
            {
                pendingKey = null;
                return;
            }
            NpcMindsSettings s = NpcMindsConfig.Settings;
            if (!s.AiEnabled || !NpcMindsConfig.HasKey || NpcMindsMod.Instance == null)
            {
                Deliver(p, Offline(p));
                return;
            }
            writing = true;
            var messages = new List<string[]> { new[] { "system", Prompt(p) }, new[] { "user", "(Write the letter now.)" } };
            NpcMindsMod.Instance.StartCoroutine(LlmClient.SendBackground(messages,
                text => { writing = false; Deliver(p, Clean(text, p)); },
                err => { writing = false; Deliver(p, Offline(p)); }));
        }

        public static void Reset()
        {
            pendingKey = null;
            writing = false;
        }

        static string Prompt(NpcProfile p)
        {
            var sb = new StringBuilder();
            sb.Append("You are ").Append(p.Name).Append(", ").Append(p.Occupation).Append(" of ").Append(p.Town).Append(" (Daggerfall, 3E 405), ")
              .Append(p.Personality).Append(". ").Append(p.Bio).Append('\n');
            sb.Append("You are writing a letter to the stranger (the player), who is far away. ");
            if (p.Bond.Length > 0) sb.Append("You are their ").Append(p.Bond).Append(" and miss them. ");
            else if (p.Disposition >= FriendOpinion) sb.Append("They are a dear friend. ");
            if (p.NeedText.Length > 0 && p.NeedQuest.Length == 0) sb.Append("You still need help: ").Append(p.NeedText).Append(' ');
            sb.Append("\nWhat you remember of them: ");
            foreach (string m in NpcWorldStore.Last(p.Memories, 4)) sb.Append(m).Append(' ');
            TownState t = NpcWorldStore.Town(p.Region, p.Town);
            sb.Append("\nNews from your town: ");
            foreach (string e in NpcWorldStore.Last(t.Journal, 2)) sb.Append(NpcTownJournal.Text(e)).Append(' ');
            if (NpcMindsConfig.Settings.StrictTruth)
                sb.Append("\nShare only the news and memories above as fact; never invent an event, person, place or trouble.");
            sb.Append("\nWrite 3 to 5 sentences in your own voice (medieval fantasy, no modern words), share a bit of news, ")
              .Append("say how you feel, and sign with your name. Reply with ONLY the letter text.");
            return sb.ToString();
        }

        static string Offline(NpcProfile p)
        {
            string first = p.Name.Split(' ')[0];
            TownState t = NpcWorldStore.Town(p.Region, p.Town);
            List<string> news = NpcWorldStore.Last(t.Journal, 1);
            string line = news.Count > 0 ? " Here, " + Lower(NpcTownJournal.Text(news[0])) : "";
            if (p.Bond.Length > 0)
                return "My love, " + p.Town + " feels empty without you." + line + " Come home to me soon. - " + first;
            if (p.NeedText.Length > 0 && p.NeedQuest.Length == 0)
                return "Friend, I hate to ask again, but I have no one else. " + p.NeedText + " If you can, find me in " + p.Town + ". - " + first;
            return "Friend, I hope the road treats you kindly." + line + " Raise a cup to me wherever you are. - " + first;
        }

        static void Deliver(NpcProfile p, string letter)
        {
            pendingKey = null;
            WorldState w = NpcWorldStore.World;
            var keys = new List<string>(w.LetterKeys.Split(new[] { ';' }, System.StringSplitOptions.RemoveEmptyEntries));
            keys.Add(p.Key);
            while (keys.Count > RecentWriters) keys.RemoveAt(0);
            w.LetterKeys = string.Join(";", keys.ToArray());
            NpcProfileStore.AddMemory(p, "I wrote a letter to the stranger.");
            if (GameManager.Instance.PlayerEntity != null)
                NpcNotes.Add("Letter", "from " + p.Name + ", " + p.Town, letter);
            var rows = new List<string> { "A courier hands you a letter from " + p.Name + " of " + p.Town + ".", "" };
            rows.AddRange(QuestForge.Wrap(letter, 48));
            var box = new DaggerfallMessageBox(DaggerfallUI.UIManager, DaggerfallUI.UIManager.TopWindow, true);
            box.SetText(rows.ToArray());
            box.ClickAnywhereToClose = true;
            box.Show();
            NpcProfileStore.MarkDirty();
            NpcWorldStore.MarkDirty();
        }

        static string Clean(string text, NpcProfile p)
        {
            string t = (text ?? "").Trim().Trim('"', '`');
            if (NpcMindsConfig.Settings.StrictTruth)
                t = NpcTruthStrict.Filter(p, t);
            return t.Length < 20 ? Offline(p) : NpcProfileStore.Clip(t, 700);
        }

        static string Lower(string s)
        {
            return s.Length > 0 ? char.ToLowerInvariant(s[0]) + s.Substring(1) : s;
        }
    }
}
