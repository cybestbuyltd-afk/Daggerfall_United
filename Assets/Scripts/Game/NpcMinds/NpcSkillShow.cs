// NPC Minds - the skill book made readable (D21): the lines the AI is given about what a person can truly do, the
// rows of the Bio window and the "What they can do" part of a person's journal page. Only real skills are listed;
// what was merely told is said to be told (Fix.md truth rule).
using System;
using System.Collections.Generic;
using System.Text;

namespace NpcMinds
{
    public static class NpcSkillShow
    {
        const int PromptSkills = 5;

        /// <summary>Their skills, best first; what was only told comes last.</summary>
        public static List<LearnedSkill> Sorted(NpcProfile p)
        {
            var list = new List<LearnedSkill>();
            if (p == null)
                return list;
            LifeState l = NpcSimStore.Life(p);
            // Reason: the trade's skill is made here too, so someone who has not worked since the book came is listed.
            NpcSkills.Trade(p, l);
            list.AddRange(NpcSkills.Of(l));
            list.Sort((a, b) => a.Told != b.Told ? (a.Told ? 1 : -1) : a.Trade != b.Trade ? (a.Trade ? -1 : 1) : b.Level.CompareTo(a.Level));
            return list;
        }

        /// <summary>"from years at the trade" / "taught by Ana" - how they came by it, to follow a comma.</summary>
        public static string Came(LearnedSkill s)
        {
            return s.From.Length == 0 ? "" : s.From.StartsWith("taught by") ? s.From : "from " + s.From;
        }

        /// <summary>"Farming - skilled, from years at the trade".</summary>
        public static string Line(LearnedSkill s)
        {
            if (s.Told)
                return s.Name + " - only told how (" + s.From + "), never tried";
            return s.Name + " - " + NpcSkillBook.Word(s.Level) + (s.From.Length > 0 ? ", " + Came(s) : "") +
                   (s.Made ? " (their own idea)" : "");
        }

        /// <summary>Prompt lines: what they can really do, in their own words - so they speak of it truthfully.</summary>
        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            if (!NpcEconomy.On || p == null)
                return;
            List<LearnedSkill> mine = Sorted(p);
            if (mine.Count == 0)
                return;
            sb.Append("What you can really do (true - claim no other skill, and no higher level): ");
            int n = 0;
            foreach (LearnedSkill s in mine)
            {
                if (s.Told || n >= PromptSkills)
                    continue;
                sb.Append(n++ > 0 ? "; " : "").Append(s.Name).Append(" - ").Append(NpcSkillBook.Word(s.Level))
                  .Append(s.Made ? ", you worked it out yourself" : s.From.Length > 0 ? ", " + Came(s) : "");
                if (s.How.Length > 0 && (s.Trade || s.Made))
                    sb.Append(" (your way: ").Append(s.How).Append(')');
            }
            sb.Append(".\n");
            foreach (LearnedSkill s in mine)
                if (s.Told)
                    sb.Append("You were told how ").Append(s.Name).Append(" is done (").Append(s.From)
                      .Append(") but have never tried it; say so if it comes up.\n");
            // Reason: D21 - every real conversation is practice, so how they talk follows from how much they have talked.
            sb.Append("How fluently you speak, from practice (your attitude is your own): ").Append(NpcSkillTalk.Manner(NpcSkills.Level(p, "speak"))).Append(".\n");
            LifeState life = NpcSimStore.Life(p);
            if (!string.IsNullOrEmpty(life.WantSkill))
                sb.Append("You have set your mind on learning ").Append(life.WantSkill).Append("; if the player seems to know it, you may ask them how it is done.\n");
            LearnedSkill last = mine.Find(x => x.Notes != null && x.Notes.Count > 0);
            if (last != null)
                sb.Append("What practice taught you lately about ").Append(last.Name).Append(": ")
                  .Append(Text(last.Notes[last.Notes.Count - 1])).Append('\n');
        }

        /// <summary>The talk window's Skills page: every skill in the book, so a new one is visible.</summary>
        public static void TalkRows(NpcProfile p, List<string> rows)
        {
            if (p == null)
            {
                rows.Add("No person.");
                return;
            }
            List<LearnedSkill> mine = Sorted(p);
            int learned = 0, told = 0;
            foreach (LearnedSkill s in mine)
            {
                if (s.Told)
                    told++;
                else if (!s.Trade)
                    learned++;
            }
            rows.Add(p.Name);
            if (mine.Count == 0)
            {
                rows.Add("Nothing is written in the skill book yet.");
                return;
            }
            rows.Add(mine.Count + (mine.Count == 1 ? " skill" : " skills") + " in the book. " +
                learned + " learned besides the trade" + (told > 0 ? ". " + told + " only heard, never tried." : "."));
            foreach (LearnedSkill s in mine)
            {
                rows.Add("");
                rows.Add(Head(s));
                rows.Add(NpcProfileStore.Clip(Detail(mine, s), 96));
                if (!s.Told && s.How != null && s.How.Length > 0)
                    rows.Add("Way: \"" + NpcProfileStore.Clip(s.How, 80) + "\"");
                if (s.Notes != null && s.Notes.Count > 0)
                    rows.Add("Lately: " + NpcProfileStore.Clip(Text(s.Notes[s.Notes.Count - 1]), 80));
            }
            LifeState life = NpcSimStore.Life(p);
            if (life != null && !string.IsNullOrEmpty(life.WantSkill))
            {
                rows.Add("");
                rows.Add("Wants to learn: " + life.WantSkill);
            }
        }

        static string Head(LearnedSkill s)
        {
            if (s.Told)
                return s.Name + " - only told, never tried";
            string kind = s.Trade ? "their trade" : s.Made ? "learned, their own idea" : "learned";
            return s.Name + " - " + NpcSkillBook.Word(s.Level) + ", level " + s.Level + " - " + kind;
        }

        static string Detail(List<LearnedSkill> mine, LearnedSkill s)
        {
            if (s.Told)
                return s.From != null && s.From.Length > 0 ? NpcJournalText.Cap(s.From) : "Heard how it is done";
            string line = s.From != null && s.From.Length > 0 ? NpcJournalText.Cap(Came(s)) : "No record of how it was learned";
            line += ". Used " + s.Uses + (s.Uses == 1 ? " time" : " times");
            if (s.Wins > 0)
                line += ", " + s.Wins + " went well";
            string parent = ParentName(mine, s);
            if (parent.Length > 0)
                line += ". Grew out of " + parent;
            if (s.Day >= 0)
                line += ". Since " + NpcDays.Spoken(s.Day);
            if (s.LastDay >= 0 && s.LastDay != s.Day)
                line += ". Last used " + NpcDays.Spoken(s.LastDay);
            return line;
        }

        static string ParentName(List<LearnedSkill> mine, LearnedSkill s)
        {
            if (s.Parent == null || s.Parent.Length == 0)
                return "";
            foreach (LearnedSkill o in mine)
                if (o.Id == s.Parent && o.Name != null)
                    return o.Name;
            return "";
        }

        /// <summary>Rows for the Bio & memories window.</summary>
        public static void BioRows(NpcProfile p, List<string> rows)
        {
            List<LearnedSkill> mine = Sorted(p);
            if (mine.Count == 0)
                return;
            rows.Add("");
            rows.Add("Skills (what they can really do):");
            foreach (LearnedSkill s in mine)
                rows.Add("- " + Line(s) + (s.Told ? "" : " - level " + s.Level + ", used " + s.Uses + " times"));
            LifeState l = NpcSimStore.Life(p);
            if (!string.IsNullOrEmpty(l.WantSkill))
                rows.Add("- Wants to learn: " + l.WantSkill);
        }

        /// <summary>The journal's "What they can do" section of a person's page.</summary>
        public static void Journal(JEntry e, NpcProfile p, string first)
        {
            List<LearnedSkill> mine = Sorted(p);
            if (mine.Count == 0)
                return;
            JSection sec = e.Section("What " + first + " can do", "Skills they have really practised, and how they came by them.");
            foreach (LearnedSkill s in mine)
            {
                if (s.Told)
                {
                    sec.Add(s.Name, "Only told how it is done (" + s.From + "); never tried.");
                    continue;
                }
                string text = NpcJournalText.Cap(NpcSkillBook.Word(s.Level)) + (s.Trade ? " - their trade" : "") +
                    (s.From.Length > 0 ? ". " + NpcJournalText.Cap(Came(s)) : "") + (s.Day >= 0 && !s.Trade ? ", " + NpcDays.Spoken(s.Day) : "") + "." +
                    (s.Made ? " Their own idea." : "") + (s.How.Length > 0 ? " Their way: \"" + s.How + "\"" : "");
                sec.Add(s.Name, text, s.Day >= 0 && !s.Trade ? NpcJournalData.IdOf("day", s.Day.ToString()) : "");
                if (s.Notes != null && s.Notes.Count > 0)
                    sec.Add("", "Lately: " + Text(s.Notes[s.Notes.Count - 1]));
            }
            LifeState l = NpcSimStore.Life(p);
            if (!string.IsNullOrEmpty(l.WantSkill))
                sec.Add("Wants to learn", l.WantSkill);
        }

        const int TownHands = 12, TownLevel = 45;

        /// <summary>The council page's parts on skill: the town's skilled hands (what the whole town knows - the town
        /// journal notes it when someone grows skilled) and the know-how people wrote down for each other.</summary>
        public static void Town(JEntry e, TownSim t)
        {
            if (!NpcEconomy.On || e == null || t == null)
                return;
            var hands = new List<KeyValuePair<NpcProfile, LearnedSkill>>();
            foreach (NpcProfile p in NpcProfileStore.AllInTown(t.Region, t.Town))
            {
                if (p == null || p.Status == "dead" || p.Status == "exiled" || p.Occupation == "child" || NpcPlayerCouncil.IsPlayerKey(p.Key))
                    continue;
                List<LearnedSkill> mine = Sorted(p);
                LearnedSkill best = null;
                foreach (LearnedSkill x in mine)
                    if (!x.Told && x.Level >= TownLevel && (best == null || x.Level > best.Level))
                        best = x;
                if (best != null)
                    hands.Add(new KeyValuePair<NpcProfile, LearnedSkill>(p, best));
            }
            hands.Sort((a, b) => b.Value.Level != a.Value.Level ? b.Value.Level.CompareTo(a.Value.Level) : string.CompareOrdinal(a.Key.Name, b.Key.Name));
            if (hands.Count > 0)
            {
                JSection sec = e.Section("Skilled hands", hands.Count + (hands.Count == 1 ? " person here is" : " people here are") + " known for what they can do" +
                    (hands.Count > TownHands ? "; the " + TownHands + " best are listed." : "."));
                for (int i = 0; i < hands.Count && i < TownHands; i++)
                {
                    NpcProfile p = hands[i].Key;
                    LearnedSkill x = hands[i].Value;
                    sec.Add(x.Name, p.Name + "  -  " + NpcSkillBook.Word(x.Level) + (x.Trade ? "" : ", beside their trade as " + p.Occupation) +
                        (x.Made ? "; their own idea" : "") + (p.TimesMet > 0 ? "" : "  (not met)"), NpcJournalData.IdOf("person", p.Name));
                }
            }
            if (t.SkillBook != null && t.SkillBook.Count > 0)
            {
                JSection w = e.Section("Know-how written down", "What people here wrote down for others to read, newest first.");
                for (int i = t.SkillBook.Count - 1; i >= 0; i--)
                {
                    WrittenSkill x = t.SkillBook[i];
                    if (x == null)
                        continue;
                    w.Add(x.Name, "By " + x.Author + ", " + NpcDays.Spoken(x.Day) + ": \"" + x.How + "\"" +
                        (x.Readers > 0 ? "  Read by " + x.Readers + (x.Readers == 1 ? " person." : " people.") : ""), NpcJournalData.IdOf("day", x.Day.ToString()));
                }
            }
            NpcSkillHall.Page(e, t);
        }

        /// <summary>The text of a "day|text" note.</summary>
        public static string Text(string note)
        {
            int bar = (note ?? "").IndexOf('|');
            return bar >= 0 ? note.Substring(bar + 1) : note ?? "";
        }
    }
}
