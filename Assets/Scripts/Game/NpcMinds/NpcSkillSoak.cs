// NPC Minds - the skill book watched over real days (D21). Nothing is forced here: the clock is moved on a week at
// a time and the whole town simulation (SocietySim.Simulate - work, hunger, fights, council, trips, the urge to
// learn) lives those days, exactly as when the player comes back after a week away. Then it is counted what
// people learned by themselves. Runs on a copy of the town (NpcChordSandbox); the clock is put back.
using System;
using System.Collections.Generic;
using System.Text;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Utility;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcSkillSoak
    {
        // Reason: town journal lines that tell of learning or of a skill at work - to see how loud the town gets.
        static readonly string[] Words =
        {
            "teach", "taught", "learn", "skill", "practice", "worked out", "wrote down", "written", "stood their ground",
            "fought them off", "spoke for it", "has become", "is now", "began", "know-how", "apprentice", "held a class",
        };

        public static string Run(string region, string town, int weeks)
        {
            return NpcChordSandbox.Run(delegate { return Live(region, town, weeks); });
        }

        static bool Counts(NpcProfile p)
        {
            return p != null && p.Occupation != "child" && p.Status != "dead" && !NpcPlayerCouncil.IsPlayerKey(p.Key);
        }

        static void Bump(Dictionary<string, int> d, string key)
        {
            int n;
            d.TryGetValue(key, out n);
            d[key] = n + 1;
        }

        static string Top(Dictionary<string, int> d)
        {
            var keys = new List<string>(d.Keys);
            keys.Sort((a, b) => d[b] != d[a] ? d[b].CompareTo(d[a]) : string.CompareOrdinal(a, b));
            var sb = new StringBuilder();
            foreach (string k in keys)
                sb.Append(sb.Length > 0 ? ", " : "").Append(k).Append(" ").Append(d[k]);
            return sb.Length > 0 ? sb.ToString() : "none";
        }

        // Reason: "taught by Name", "a talk with Name" - the first two words tell how it was come by.
        static string How(LearnedSkill s)
        {
            if (s.Made)
                return "worked out by themself";
            if (s.Told)
                return "told, not tried yet";
            // Reason: "showing Edward Farming" and "showing Anna Weaving" are one way of coming by a skill, not two.
            string from = s.From ?? "";
            if (from.EndsWith(NpcSkillHall.Place))
                return from.StartsWith("holding") ? "holding classes at the guild hall" : "a class at the guild hall";
            string[,] kinds =
            {
                { "taught by ", "taught by someone" }, { "showing ", "teaching someone" }, { "training ", "training an apprentice" },
                { "teaching themself", "teaching themself" }, { "finding the way", "finding the way through a dungeon" },
                { "the monsters of", "a fight on an expedition" }, { "meeting ", "a fight on an expedition" },
                { "selling at ", "keeping a stall" }, { "treating ", "treating the sick" },
                { "taking up the trade", "taking up a new trade" }, { "putting a matter", "speaking before the council" },
            };
            for (int i = 0; i < kinds.GetLength(0); i++)
                if (from.StartsWith(kinds[i, 0]))
                    return kinds[i, 1];
            string[] w = from.Split(' ');
            return w.Length >= 3 ? w[0] + " " + w[1] + " " + w[2] : from.Length > 0 ? from : "unknown";
        }

        /// <summary>What the town's children have in their books (lessons at home, L11).</summary>
        static string Children(string region, string town)
        {
            int kids = 0, learners = 0, skills = 0;
            var some = new List<string>();
            foreach (NpcProfile p in NpcProfileStore.AllInTown(region, town))
            {
                if (p.Occupation != "child" || p.Status == "dead")
                    continue;
                kids++;
                List<LearnedSkill> book = NpcSkills.Of(NpcSimStore.Life(p));
                if (book.Count > 0)
                    learners++;
                skills += book.Count;
                foreach (LearnedSkill s in book)
                    if (some.Count < 6)
                        some.Add(p.Name + " (" + p.Age + "): " + s.Name + " " + s.Level + ", " + s.From + ", " + s.Uses + " lessons");
            }
            return "children: " + kids + ", " + learners + " of them with " + skills + " skills in their book" + (some.Count > 0 ? " - " + string.Join("; ", some.ToArray()) : "");
        }

        /// <summary>How many town journal lines after the day hold these words.</summary>
        static int Count(TownState t, int afterDay, string words)
        {
            int n = 0;
            foreach (string j in t.Journal)
            {
                int bar = j.IndexOf('|'), day;
                if (bar > 0 && int.TryParse(j.Substring(0, bar), out day) && day > afterDay && j.IndexOf(words, StringComparison.Ordinal) > bar)
                    n++;
            }
            return n;
        }

        static string Live(string region, string town, int weeks)
        {
            var lines = new List<string>();
            TownState t = NpcWorldStore.Town(region, town);
            List<NpcProfile> folk = NpcProfileStore.AllInTown(region, town);
            int day0 = NpcProfileStore.CurrentDay(), last0 = t.LastLifeDay, classes0 = NpcSimStore.Town(region, town).ClassesHeld;
            var before = new Dictionary<string, Dictionary<string, int>>();
            int skills0 = 0, uses0 = 0, adults0 = 0;
            var status0 = new Dictionary<string, int>();
            foreach (NpcProfile p in folk)
            {
                if (p != null && p.Occupation != "child" && !NpcPlayerCouncil.IsPlayerKey(p.Key))
                    Bump(status0, p.Status);
                if (!Counts(p))
                    continue;
                adults0++;
                // Reason: a save from before the skill book has no skills yet; the trade's skill is made on first
                // use, so make it now - then "learned in these days" does not count what they could do all along.
                NpcSkills.Trade(p, NpcSimStore.Life(p));
                var book = new Dictionary<string, int>();
                foreach (LearnedSkill s in NpcSkills.Of(NpcSimStore.Life(p)))
                {
                    book[s.Id] = s.Level;
                    skills0++;
                    uses0 += s.Uses;
                }
                before[p.Key] = book;
            }
            lines.Add(town + ", " + NpcDays.Full(day0) + ": " + folk.Count + " people, " + adults0 + " living adults with " + skills0 + " skills, put to use " + uses0 + " times");

            DaggerfallDateTime now = DaggerfallUnity.Instance.WorldTime.Now;
            int y = now.Year, mo = now.Month, d = now.Day, h = now.Hour, mi = now.Minute;
            float sec = now.Second;
            string error = "";
            try
            {
                for (int w = 0; w < weeks; w++)
                {
                    now.RaiseTime(7 * 86400f);
                    SocietySim.Simulate(region, town);
                }
            }
            catch (Exception ex)
            {
                error = ex.ToString();
            }
            int day1 = NpcProfileStore.CurrentDay();
            // Reason: the clock is the game's own - it goes back exactly, within the same frame, so no day event fires.
            now.Year = y; now.Month = mo; now.Day = d; now.Hour = h; now.Minute = mi; now.Second = sec;

            t = NpcWorldStore.Town(region, town);
            folk = NpcProfileStore.AllInTown(region, town);
            int lived = last0 < 0 ? 0 : t.LastLifeDay - last0;
            int skills1 = 0, uses1 = 0, adults1 = 0, learners = 0, most = 0, rankUps = 0, tradeUp = 0, broken = 0, wants = 0, urge = 0, newSkills = 0;
            var how = new Dictionary<string, int>();
            var domain = new Dictionary<string, int>();
            var status = new Dictionary<string, int>();
            var samples = new List<string>();
            var places = new Dictionary<string, int>();
            var ails = new Dictionary<string, int>();
            int awayLate = 0, hurtLate = 0, lost = 0;
            foreach (NpcProfile p in folk)
            {
                if (p != null && p.Occupation != "child" && !NpcPlayerCouncil.IsPlayerKey(p.Key))
                {
                    Bump(status, p.Status);
                    // Reason: someone whose day to come home or to be up again is past was forgotten by the simulation.
                    if (p.Status == "away")
                    {
                        Bump(places, string.IsNullOrEmpty(p.AwayPlace) ? "(nowhere named)" : p.AwayPlace);
                        if (p.StatusUntilDay >= 0 && p.StatusUntilDay < day1)
                            awayLate++;
                        // Reason: away with no place and no day to come home is nobody's doing - the simulation lost them.
                        if (p.StatusUntilDay < 0 && string.IsNullOrEmpty(p.AwayPlace))
                            lost++;
                    }
                    else if (p.Status == "injured")
                    {
                        string ail = NpcSimStore.Life(p).Ailment ?? "";
                        Bump(ails, ail.Length == 0 ? "a wound" : ail.Contains("illness") ? "illness" : ail.Contains("injury") ? "injury" : "other");
                        if (p.StatusUntilDay < day1)
                            hurtLate++;
                    }
                }
                if (!Counts(p))
                    continue;
                adults1++;
                LifeState l = NpcSimStore.Life(p);
                Dictionary<string, int> old;
                before.TryGetValue(p.Key, out old);
                var seen = new HashSet<string>();
                bool grew = false;
                List<LearnedSkill> book = NpcSkills.Of(l);
                foreach (LearnedSkill s in book)
                {
                    skills1++;
                    uses1 += s.Uses;
                    if (!seen.Add(s.Id) || s.Level > 100 || s.Level < 0 || (s.Told && s.Uses > 0) || !NpcSkillBook.IsDomain(s.Domain))
                    {
                        broken++;
                        lines.Add("BROKEN: " + p.Name + " - " + s.Name + " level " + s.Level + " told=" + s.Told + " uses=" + s.Uses + " domain=" + s.Domain);
                    }
                    int was;
                    if (old != null && old.TryGetValue(s.Id, out was))
                    {
                        if (NpcSkillBook.Rank(s.Level) > NpcSkillBook.Rank(was))
                            rankUps++;
                        if (s.Trade && s.Level > was)
                            tradeUp++;
                        continue;
                    }
                    // Reason: a newcomer's whole book is new to this count, but was not learned in these days.
                    if (old == null)
                        continue;
                    grew = true;
                    newSkills++;
                    Bump(how, How(s));
                    Bump(domain, s.Domain);
                    if (samples.Count < 16)
                        samples.Add(p.Name + " (" + p.Occupation + "): " + NpcSkillShow.Line(s) + (s.How.Length > 0 ? " - \"" + s.How + "\"" : ""));
                }
                if (book.Count > NpcSkills.MaxPerPerson)
                {
                    broken++;
                    lines.Add("BROKEN: " + p.Name + " has " + book.Count + " skills");
                }
                most = Mathf.Max(most, book.Count);
                if (grew)
                    learners++;
                if (!string.IsNullOrEmpty(l.WantSkill))
                    wants++;
                urge += l.LearnUrge;
            }
            int fresh = 0, about = 0;
            var told = new List<string>();
            foreach (string j in t.Journal)
            {
                int bar = j.IndexOf('|'), day;
                if (bar <= 0 || !int.TryParse(j.Substring(0, bar), out day) || day <= day0)
                    continue;
                fresh++;
                string text = j.Substring(bar + 1), lower = text.ToLowerInvariant();
                if (Array.Exists(Words, x => lower.Contains(x)))
                {
                    about++;
                    if (told.Count < 30)
                        told.Add("  " + NpcDays.Label(day) + ": " + NpcProfileStore.Clip(text, 190));
                }
            }
            lines.Add("lived " + lived + " days in full (" + NpcDays.Full(day0) + " -> " + NpcDays.Full(day1) + "); the clock is back at " + NpcDays.Full(NpcProfileStore.CurrentDay()));
            lines.Add("after: " + adults1 + " living adults with " + skills1 + " skills, put to use " + uses1 + " times; biggest book " + most + " of " + NpcSkills.MaxPerPerson);
            lines.Add(learners + " people began " + newSkills + " new skills; " + rankUps + " skills reached a new rank; " + tradeUp + " people got better at their trade");
            lines.Add("how the new skills were come by: " + Top(how));
            lines.Add("what kind they are: " + Top(domain));
            lines.Add("where the people were before: " + Top(status0));
            lines.Add("where the people are now: " + Top(status));
            lines.Add("away: " + lost + " with no place and no day to come home (lost), " + awayLate + " past their day to come home; where: " + NpcProfileStore.Clip(Top(places), 400));
            lines.Add("injured: " + hurtLate + " are past their day to be up; of what: " + Top(ails));
            lines.Add("on the road: " + Count(t, day0, " set out for ") + " set out on an expedition, " + Count(t, day0, " returned from ") + " came back, " +
                      Count(t, day0, " crawled back from ") + " came back wounded, " + Count(t, day0, " never returned from ") + " never returned; " +
                      Count(t, day0, "The council ") + " council decisions, " + Count(t, day0, " spoke for it before the council") + " carried by a speech");
            lines.Add("still wanting a skill: " + wants + "; average urge to learn " + (adults1 > 0 ? urge / adults1 : 0) + " of 100");
            lines.Add(Children(region, town));
            // Reason: L15 - the days lived must leave the player's council record a record.
            NpcProfile standIn = NpcProfileStore.FindByKey(NpcPlayerCouncil.PlayerKey(region, town));
            string madeUp = NpcPlayerStandIn.Lived(standIn);
            if (madeUp.Length > 0)
                broken++;
            lines.Add(standIn == null ? "the player's council record: none here" : madeUp.Length == 0 ? "the player's council record: only a record (no life was lived for it)"
                : "BROKEN: the town lived a life for the player's council record - " + madeUp);
            TownSim hall = NpcSimStore.Town(region, town);
            lines.Add(!NpcSkillHall.Open(hall) ? "classes: no guild hall stands here"
                : "classes at the guild hall: " + (hall.ClassesHeld - classes0) + " held in these days" +
                  (hall.Classes != null && hall.Classes.Count > 0 ? "; the last: " + NpcSkillHall.Line(hall.Classes[hall.Classes.Count - 1]) : ""));
            lines.Add("town journal: " + fresh + " new lines, " + about + " of them about learning or a skill at work (" + t.Journal.Count + " lines kept in all)");
            lines.AddRange(told);
            lines.Add("some of what was learned:");
            foreach (string s in samples)
                lines.Add("  " + s);
            if (error.Length > 0)
                lines.Add("ERROR: " + error);
            bool ok = error.Length == 0 && broken == 0 && lost == 0 && lived == weeks * 7 && newSkills > 0 && uses1 > uses0 && NpcProfileStore.CurrentDay() == day0;
            lines.Add("Result: " + (ok ? "ALL PASS" : "FAILED") + " (error=" + (error.Length > 0) + ", broken=" + broken + ", lost=" + lost + ", lived=" + lived + " of " + weeks * 7 + ")");
            return string.Join("\n", lines.ToArray());
        }
    }
}
