// NPC Minds - classes at the guild hall (L14, D21). Asking someone to teach you works only with people you know;
// a town that has raised a guild hall has a place where anyone may come. Every third day the hand most people want
// to learn from holds a class there: grown people who feel like learning and children of every roof come, the town
// pays the teacher from its purse, and everyone leaves with what they really took in - never more than the teacher
// knows, and a child never more than their years allow. No hall, no class; no pupils, no class.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcSkillHall
    {
        public const int Every = 3, MinMaster = 40, MaxPupils = 5, Gap = 10, Fee = 3, Keep = 12, MinLean = 8;
        public const string Place = "at the guild hall";
        const int MinUrge = 40, Points = 10, UrgeSpent = 50, FreeFrom = 60, WantStep = 4, WantMax = 16, Shown = 6;

        public static bool Open(TownSim ts)
        {
            return ts != null && ts.Projects != null && NpcPublicWorks.Has(ts, NpcWorksPick.Guildhall);
        }

        /// <summary>One town day (from NpcSkillUrge.Day, once a day): a class on every third day when the hall stands.</summary>
        public static void Day(TownState t, TownSim ts, int day)
        {
            if (!NpcEconomy.On || t == null || !Open(ts) || day < 0 || day % Every != 0)
                return;
            if (ts.Classes != null && ts.Classes.Exists(c => c != null && c.Day == day))
                return;
            // Reason: children are not among the people "free to act" the daily step hands on - the hall takes the whole town.
            Hold(t, ts, NpcProfileStore.AllInTown(t.Region, t.Town), day);
        }

        /// <summary>How much this person wants this class; 0 = they do not come.</summary>
        public static int Wish(NpcProfile p, NpcProfile master, LearnedSkill s, TownSim ts, List<NpcProfile> folk)
        {
            if (p == null || master == null || s == null || p == master || p.Status != "home" || NpcPlayerCouncil.IsPlayerKey(p.Key))
                return 0;
            LifeState l = NpcSimStore.Life(p);
            LearnedSkill own = NpcSkills.Find(l, s.Name);
            bool room = NpcSkills.Of(l).Count < NpcSkills.MaxPerPerson;
            if (p.Occupation == "child")
            {
                // Reason: children of every roof are sent to the hall; what they can take in is bounded by their years.
                int cap = Mathf.Min(NpcSkillChild.Cap(p), s.Level - 1);
                return cap > 0 && (own == null ? room : own.Level < cap) ? 30 : 0;
            }
            // Reason: a class is for those well behind the teacher; nobody sits at the feet of someone they cannot stand.
            if (own == null ? !room : own.Level + Gap > s.Level)
                return 0;
            if (NpcTiesRich.BallotLean(p, master) < MinLean)
                return 0;
            bool wants = NpcSkills.IdOf(l.WantSkill) == s.Id;
            string name, domain, why;
            bool needs = !wants && NpcSkillUrge.Need(p, l, ts, folk, out name, out domain, out why) && domain == s.Domain;
            if (!wants && !needs && l.LearnUrge < MinUrge)
                return 0;
            return (wants ? 100 : 0) + (needs ? 60 : 0) + l.LearnUrge / 2 + 1;
        }

        static List<NpcProfile> Pupils(NpcProfile master, LearnedSkill s, TownSim ts, List<NpcProfile> folk)
        {
            var come = new List<KeyValuePair<int, NpcProfile>>();
            foreach (NpcProfile p in folk)
            {
                int w = Wish(p, master, s, ts, folk);
                if (w > 0)
                    come.Add(new KeyValuePair<int, NpcProfile>(w, p));
            }
            come.Sort((a, b) => b.Key != a.Key ? b.Key.CompareTo(a.Key) : string.CompareOrdinal(a.Value.Name, b.Value.Name));
            var list = new List<NpcProfile>();
            for (int i = 0; i < come.Count && i < MaxPupils; i++)
                list.Add(come[i].Value);
            return list;
        }

        /// <summary>Holds today's class if someone can teach and somebody comes. Returns it, or null.</summary>
        public static HallClass Hold(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null || folk == null)
                return null;
            if (ts.Classes == null)
                ts.Classes = new List<HallClass>();
            HallClass last = ts.Classes.Count > 0 ? ts.Classes[ts.Classes.Count - 1] : null;
            NpcProfile master = null;
            LearnedSkill what = null;
            List<NpcProfile> pupils = null;
            int best = int.MinValue;
            foreach (NpcProfile q in folk)
            {
                if (!NpcSkillUrge.Learner(q))
                    continue;
                foreach (LearnedSkill s in NpcSkills.Of(NpcSimStore.Life(q)))
                {
                    if (s.Told || s.Level < MinMaster)
                        continue;
                    List<NpcProfile> come = Pupils(q, s, ts, folk);
                    // Reason: the class most people want is held; whoever taught last time lets another have a turn
                    // unless far more people want theirs.
                    int score = come.Count * 100 + s.Level - (last != null && last.MasterKey == q.Key ? 150 : 0);
                    if (come.Count > 0 && score > best)
                    {
                        best = score;
                        master = q;
                        what = s;
                        pupils = come;
                    }
                }
            }
            if (master == null)
                return null;
            // Reason: the teacher is paid from the town's purse; when it is empty only the generous still teach.
            int fee = Fee + pupils.Count;
            bool paid = ts.Purse >= fee;
            if (!paid && NpcSimStore.Life(master).Generosity < FreeFrom)
                return null;
            int edge = Mathf.Max(0, NpcSkills.Use(master, "teach", "Teaching", "holding classes " + Place, 6));
            var c = new HallClass { Day = day, MasterKey = master.Key, Master = master.Name, Skill = what.Name, Domain = what.Domain };
            foreach (NpcProfile p in pupils)
                if (Teach(master, what, p, edge))
                    c.Pupils.Add(p.Name);
            if (c.Pupils.Count == 0)
                return null;
            c.Paid = paid ? Fee + c.Pupils.Count : 0;
            if (paid)
                NpcLedger.FromPurseTo(master, ts, c.Paid, "class at the guild hall");
            ts.Classes.Add(c);
            while (ts.Classes.Count > Keep)
                ts.Classes.RemoveAt(0);
            ts.ClassesHeld++;
            string mem = "I held a class in " + what.Name + " " + Place + ".";
            if (!master.Memories.Exists(m => m == mem))
                NpcProfileStore.AddMemory(master, mem);
            NpcWorldStore.Record(t, Line(c));
            NpcSimStore.MarkDirty();
            NpcProfileStore.MarkDirty();
            // #region agent log
            NpcHandover.Dbg("H277", "hall class", "{\"town\":" + NpcHandover.Q(t.Town) + ",\"day\":" + day + ",\"master\":" + NpcHandover.Q(master.Name) + ",\"skill\":" +
                NpcHandover.Q(what.Name) + ",\"level\":" + what.Level + ",\"pupils\":" + c.Pupils.Count + ",\"paid\":" + c.Paid + ",\"edge\":" + edge + "}");
            // #endregion
            return c;
        }

        static bool Teach(NpcProfile master, LearnedSkill theirs, NpcProfile p, int edge)
        {
            LifeState l = NpcSimStore.Life(p);
            bool child = p.Occupation == "child";
            LearnedSkill mine = NpcSkills.Find(l, theirs.Name);
            bool fresh = mine == null;
            if (fresh)
                mine = NpcSkills.Learn(p, l, theirs.Name, theirs.Domain, "taught by " + master.Name + " " + Place, theirs.How, 0, false, false, "");
            if (mine == null)
                return false;
            // Reason: the teacher's way of doing it replaces a beginner's plain one - know-how really passes on.
            if (!string.IsNullOrEmpty(theirs.How) && (fresh || NpcSkillWays.Plain(mine)))
                mine.How = theirs.How;
            // Reason: nobody is taught past the teacher, and a child not past what their years allow.
            int cap = child ? Mathf.Min(NpcSkillChild.Cap(p), theirs.Level - 1) : theirs.Level - 1;
            int room = NpcSkillBook.XpFor(cap) - mine.Xp;
            NpcSkills.Gain(p, l, mine, Mathf.Clamp(Points + edge, 1, Mathf.Max(1, room)), true);
            // Reason: no constant switching (spec 31) - an evening at the hall stills the wish to learn for a while.
            if (!child)
                l.LearnUrge = Mathf.Max(0, l.LearnUrge - UrgeSpent);
            if (NpcSkills.IdOf(l.WantSkill) == mine.Id)
                l.WantSkill = "";
            if (fresh)
            {
                NpcProfileStore.AddMemory(p, "I went to " + master.Name + "'s class " + Place + " and began to learn " + theirs.Name + ".");
                NpcTiesRich.Shift(p, master, 1, 1, 2, 0, 1, 1, "they taught me at the guild hall");
            }
            return true;
        }

        /// <summary>"Ana, Ben and Cal".</summary>
        public static string Names(List<string> names)
        {
            if (names == null || names.Count == 0)
                return "nobody";
            if (names.Count == 1)
                return names[0];
            return string.Join(", ", names.GetRange(0, names.Count - 1).ToArray()) + " and " + names[names.Count - 1];
        }

        /// <summary>The town journal's line for a class.</summary>
        public static string Line(HallClass c)
        {
            return c.Master + " held a class in " + c.Skill + " " + Place + "; " + Names(c.Pupils) + " came. " +
                   (c.Paid > 0 ? "The town paid " + c.Paid + " gold for it." : "Nothing was paid: the town's purse was empty.");
        }

        /// <summary>The council page of the journal: the classes held, newest first.</summary>
        public static void Page(JEntry e, TownSim t)
        {
            if (e == null || !Open(t) || t.Classes == null || t.Classes.Count == 0)
                return;
            JSection sec = e.Section("Classes at the guild hall", "Every third day someone good at a thing teaches whoever comes, and the town pays them. " +
                t.ClassesHeld + (t.ClassesHeld == 1 ? " class" : " classes") + " held so far; the newest first.");
            for (int i = t.Classes.Count - 1, n = 0; i >= 0 && n < Shown; i--, n++)
            {
                HallClass c = t.Classes[i];
                if (c == null)
                    continue;
                sec.Add(c.Skill, c.Master + " taught " + Names(c.Pupils) + ", " + NpcDays.Spoken(c.Day) + "." + (c.Paid > 0 ? "  Paid " + c.Paid + " gold." : "  Unpaid."),
                        NpcJournalData.IdOf("day", c.Day.ToString()));
            }
        }

        /// <summary>For the prompt, when the player asks who could teach: what the whole town knows of the classes.</summary>
        public static string Told(NpcProfile p)
        {
            TownSim ts = p == null ? null : NpcSimStore.Town(p.Region, p.Town);
            if (!Open(ts) || ts.Classes == null || ts.Classes.Count == 0)
                return "";
            HallClass c = ts.Classes[ts.Classes.Count - 1];
            return " The townsfolk teach each other at the guild hall every third day; the last class was " + c.Master + "'s in " + c.Skill + ", " + NpcDays.Spoken(c.Day) +
                   ". (These classes are among the people of the town; a stranger learns by asking a person.)";
        }

        /// <summary>What people who want to learn and found no teacher add to the council's wish for a hall (0..16).</summary>
        public static int Wanted(List<NpcProfile> folk)
        {
            if (folk == null || !NpcEconomy.On)
                return 0;
            int n = 0;
            foreach (NpcProfile p in folk)
                if (NpcSkillUrge.Learner(p) && !string.IsNullOrEmpty(NpcSimStore.Life(p).WantSkill))
                    n++;
            return Mathf.Min(WantMax, n * WantStep);
        }
    }
}
