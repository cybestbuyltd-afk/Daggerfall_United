// NPC Minds - what the towns and the world had heard of, kept inside each game save. The journals, gossip, deeds and news
// live in one file per playthrough; a save keeps a full copy of the short lists and the last line of the long ones, so
// loading it can cut away what was written after - an errand done, a rumour spread - in a timeline the player walked away from.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using DaggerfallWorkshop.Game;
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
    public static class NpcSaveWorld
    {
        const string Full = "F|", SaveDay = "D";

        static IEnumerable<KeyValuePair<string, List<string>>> Lists(WorldState w)
        {
            yield return new KeyValuePair<string, List<string>>("deeds", w.Deeds);
            yield return new KeyValuePair<string, List<string>>("news", w.News);
            yield return new KeyValuePair<string, List<string>>("story", w.StoryLog);
            yield return new KeyValuePair<string, List<string>>("leads", w.Leads);
            yield return new KeyValuePair<string, List<string>>("framed", w.Framed);
            foreach (TownState t in w.Towns)
            {
                yield return new KeyValuePair<string, List<string>>("T|" + t.Key + "|g", t.Gossip);
                yield return new KeyValuePair<string, List<string>>("T|" + t.Key + "|e", t.Events);
                yield return new KeyValuePair<string, List<string>>("T|" + t.Key + "|j", t.Journal);
            }
        }

        /// <summary>
        /// Lists capped at a few dozen lines. Reason: once the later timeline trimmed the saved last line away, the cut
        /// found nothing and kept everything - news of days never lived and the same death three times stayed after a load.
        /// </summary>
        static bool Short(string key)
        {
            return key == "news" || key.EndsWith("|g", StringComparison.Ordinal) || key.EndsWith("|e", StringComparison.Ordinal);
        }

        /// <summary>"list key TAB last line" for every list, "F|list key TAB line" for every line of a short list,
        /// "D TAB day" and "S|town TAB standing".</summary>
        public static List<string> Take()
        {
            WorldState w = NpcWorldStore.World;
            var marks = new List<string> { SaveDay + "\t" + NpcProfileStore.CurrentDay() };
            foreach (var l in Lists(w))
            {
                if (l.Value == null)
                    continue;
                marks.Add(l.Key + "\t" + (l.Value.Count > 0 ? l.Value[l.Value.Count - 1] : ""));
                if (Short(l.Key))
                    foreach (string line in l.Value)
                        marks.Add(Full + l.Key + "\t" + line);
            }
            foreach (TownState t in w.Towns)
                marks.Add("S|" + t.Key + "\t" + t.Standing);
            return marks;
        }

        /// <summary>
        /// Puts every list back as it was in the save. Null (older saves) leaves the world as it is.
        /// Reason: the game clock is restored before mod data, so today is the save's day for saves that did not store it.
        /// </summary>
        public static void Restore(List<string> marks)
        {
            if (marks == null)
                return;
            var last = new Dictionary<string, string>();
            var full = new Dictionary<string, List<string>>();
            foreach (string m in marks)
            {
                int tab = m == null ? -1 : m.IndexOf('\t');
                if (tab <= 0)
                    continue;
                string key = m.Substring(0, tab), value = m.Substring(tab + 1);
                if (key.StartsWith(Full, StringComparison.Ordinal))
                {
                    List<string> copy;
                    if (!full.TryGetValue(key.Substring(Full.Length), out copy))
                        full[key.Substring(Full.Length)] = copy = new List<string>();
                    copy.Add(value);
                }
                else
                    last[key] = value;
            }
            string dayText;
            int saveDay;
            // Reason: only saves that stored their day also stored the full copies; an older save's short lists would be wiped.
            bool hasCopies = last.TryGetValue(SaveDay, out dayText);
            if (!hasCopies || !int.TryParse(dayText, out saveDay))
                saveDay = NpcProfileStore.CurrentDay();
            WorldState w = NpcWorldStore.World;
            int cut = 0, future = 0, copied = 0;
            foreach (var l in Lists(w))
            {
                List<string> list = l.Value;
                if (list == null)
                    continue;
                List<string> copy;
                string mark;
                if (hasCopies && Short(l.Key) && last.TryGetValue(l.Key, out mark))
                {
                    // Saved with its full copy (an empty list has a mark and no copy lines).
                    cut += Math.Max(0, list.Count - (full.TryGetValue(l.Key, out copy) ? copy.Count : 0));
                    list.Clear();
                    if (full.TryGetValue(l.Key, out copy))
                        list.AddRange(copy);
                    copied++;
                    continue;
                }
                if (list.Count == 0)
                    continue;
                int keep;
                if (!last.TryGetValue(l.Key, out mark))
                    // Reason: a town first visited after the save had heard nothing of the player yet.
                    keep = l.Key.StartsWith("T|", StringComparison.Ordinal) ? 0 : list.Count;
                else if (mark.Length == 0)
                    keep = 0;
                else
                {
                    // Not found: the line was trimmed away since - the day check below still removes the later days.
                    int at = list.LastIndexOf(mark);
                    keep = at >= 0 ? at + 1 : list.Count;
                }
                if (keep < list.Count)
                {
                    cut += list.Count - keep;
                    list.RemoveRange(keep, list.Count - keep);
                }
                // Reason: nothing dated after the save's day belongs to its timeline, wherever it sits in the list.
                if (saveDay > 0)
                    future += list.RemoveAll(x => DayOf(x) > saveDay);
            }
            foreach (TownState t in w.Towns)
            {
                string s;
                int standing;
                if (last.TryGetValue("S|" + t.Key, out s) && int.TryParse(s, out standing))
                    t.Standing = standing;
                t.JournalSeen = Math.Min(t.JournalSeen, t.Journal.Count);
            }
            // #region agent log
            NpcHandover.Dbg("H84", "world lists cut back to the save", "{\"marks\":" + last.Count + ",\"cut\":" + cut + ",\"future\":" + future +
                ",\"copied\":" + copied + ",\"saveDay\":" + saveDay + ",\"stored\":" + NpcHandover.B(hasCopies) + ",\"now\":" + NpcProfileStore.CurrentDay() + "}");
            // #endregion
        }

        /// <summary>
        /// The day of a list line: "383|…" (journal, story), "Day 383: …" (events, gossip) or "Region|Town|Day 383: …"
        /// (news). -1 when the line carries no day.
        /// </summary>
        public static int DayOf(string line)
        {
            if (string.IsNullOrEmpty(line))
                return -1;
            int bar = line.IndexOf('|'), day;
            if (bar > 0 && int.TryParse(line.Substring(0, bar), out day))
                return day;
            int at = line.StartsWith("Day ", StringComparison.Ordinal) ? 4 : line.IndexOf("|Day ", StringComparison.Ordinal);
            if (at < 0)
                return -1;
            if (!line.StartsWith("Day ", StringComparison.Ordinal))
                at += 5;
            int end = at;
            while (end < line.Length && char.IsDigit(line[end]))
                end++;
            return end > at && end < line.Length && line[end] == ':' && int.TryParse(line.Substring(at, end - at), out day) ? day : -1;
        }

        /// <summary>
        /// F3/R4/R10 chord: Take marks, inject future news + a false death + a future Case, Restore, assert cut/revive.
        /// Reason: inventory still said Broken after R4/R10; this re-checks without a multi-day F4 round trip.
        /// </summary>
        public static string TestRollback()
        {
            WorldState w = NpcWorldStore.World;
            int saveDay = NpcProfileStore.CurrentDay();
            PlayerGPS gps = GameManager.Instance != null ? GameManager.Instance.PlayerGPS : null;
            TownState t = gps != null && gps.CurrentLocation.Loaded
                ? NpcWorldStore.Town(gps.CurrentRegionName, gps.CurrentLocation.Name) : null;
            if (t == null || saveDay <= 0)
                return "saveRollback ok=False where=noTown";
            List<string> marks = Take();
            List<NpcLifeMark> lives = NpcSaveLives.Take();
            Mystery keptCase = w.Case;
            string futureNews = t.Region + "|" + t.Town + "|Day " + (saveDay + 12) + ": rollback-test killing never lived";
            string futureEv = "Day " + (saveDay + 12) + ": rollback-test brawl never lived";
            // Reason: flood past the 30-line news / 12-line events caps so a last-line-only mark would miss.
            for (int i = 0; i < 40; i++)
                w.News.Add(t.Region + "|" + t.Town + "|Day " + (saveDay + 1 + (i % 10)) + ": pad " + i);
            w.News.Add(futureNews);
            for (int i = 0; i < 20; i++)
                t.Events.Add("Day " + (saveDay + 1 + (i % 8)) + ": pad ev " + i);
            t.Events.Add(futureEv);
            NpcProfile victim = null;
            foreach (NpcProfile p in NpcProfileStore.AllInTown(t.Region, t.Town))
                if (p != null && p.Status != "dead" && SocietySim.CanAct(p)) { victim = p; break; }
            string wasStatus = victim != null ? victim.Status : "";
            int wasMem = victim != null ? victim.Memories.Count : 0;
            if (victim != null)
            {
                victim.Status = "dead";
                victim.Memories.Add((saveDay + 12) + "|rollback-test false death memory");
            }
            w.Case = new Mystery { Region = t.Region, Town = t.Town, Kind = "murder", Victim = "rollback", StartDay = saveDay + 12 };
            NpcSaveLives.Restore(lives);
            if (w.Case != null && w.Case.StartDay > NpcProfileStore.CurrentDay())
                w.Case = null;
            Restore(marks);
            int futureLeft = 0;
            foreach (string line in w.News)
                if (DayOf(line) > saveDay) futureLeft++;
            foreach (string line in t.Events)
                if (DayOf(line) > saveDay) futureLeft++;
            bool newsGone = !w.News.Contains(futureNews);
            bool evGone = !t.Events.Contains(futureEv);
            bool revived = victim == null || victim.Status == wasStatus;
            bool memCut = victim == null || victim.Memories.Count <= wasMem;
            bool caseCut = w.Case == null || w.Case.StartDay <= saveDay;
            w.Case = keptCase;
            bool ok = newsGone && evGone && futureLeft == 0 && revived && memCut && caseCut;
            string lineOut = "saveRollback day=" + saveDay + " newsGone=" + newsGone + " evGone=" + evGone +
                " futureLeft=" + futureLeft + " revived=" + revived + " memCut=" + memCut +
                " caseCut=" + caseCut + " ok=" + ok;
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "save_test.txt"), lineOut);
            }
            catch { }
            return lineOut;
        }
    }
}
