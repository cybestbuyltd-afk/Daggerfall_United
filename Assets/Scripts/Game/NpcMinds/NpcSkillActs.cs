// NPC Minds - what a person does when the urge to learn is full (D21): each act here really happens in the town -
// a skill is tried, begun, taught, practised, read, written down, or the country is walked - and only then is it
// remembered. Nothing is learned by being wished for.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcSkillActs
    {
        const int MaxWritten = 40;

        /// <summary>Carries the chosen act out. False when it could not be done (no room, the teacher refused).</summary>
        public static bool Do(TownState t, TownSim ts, NpcProfile p, LifeState l, SkillOption o, List<NpcProfile> folk, int day, System.Random rng)
        {
            switch (o.Kind)
            {
                case "try": return Try(p, l, o.Skill, rng);
                case "self": return Self(t, p, l, o.Name, o.Domain, o.Why);
                case "ask": return Ask(t, p, l, o.Who, o.Skill, rng);
                case "practise": return Practise(p, l, o.Skill);
                case "read": return Read(p, l, o.Writing);
                case "write": return Write(t, ts, p, l, o.Skill);
                case "explore": return Explore(t, ts, p, l, rng);
                case "invent": return NpcSkillInvent.Invent(t, p, l, o.Skill, rng);
                case "think": return NpcSkillThink.Think(p, l, o.Skill, folk, day);
                default: return false;
            }
        }

        /// <summary>They try for the first time what they were only told. It becomes their own either way.</summary>
        public static bool Try(NpcProfile p, LifeState l, LearnedSkill s, System.Random rng)
        {
            if (s == null)
                return false;
            // Reason: the patient and those with a kindred skill get it right more often; failing still teaches.
            LearnedSkill kin = NpcSkills.Best(l, s.Domain);
            bool won = rng.Next(100) < 45 + l.Patience / 4 + (kin == null ? 0 : kin.Level / 4);
            string from = s.From;
            NpcSkills.Gain(p, l, s, won ? 12 : 6, won);
            NpcProfileStore.AddMemory(p, "I tried my hand at " + s.Name + " for the first time, as I had it from " + from + ". " +
                (won ? "It went well." : "It went badly, but I see what I did wrong."));
            return true;
        }

        /// <summary>Nobody to ask: they begin to teach themself the skill a need calls for.</summary>
        public static bool Self(TownState t, NpcProfile p, LifeState l, string name, string domain, string why)
        {
            LearnedSkill s = NpcSkills.Learn(p, l, name, domain, "teaching themself after " + why, NpcSkillBook.BasicHow(domain), 0, false, false, "");
            if (s == null)
                return false;
            NpcSkills.Gain(p, l, s, 8, true);
            NpcProfileStore.AddMemory(p, "I began to teach myself " + name + " after " + why + ".");
            NpcWorldStore.Record(t, p.Name + " began to teach themself " + name + ".");
            if (NpcSkills.IdOf(l.WantSkill) == s.Id)
                l.WantSkill = "";
            return true;
        }

        /// <summary>They ask someone they know to show them. The teacher may say no; if yes, both remember it.</summary>
        public static bool Ask(TownState t, NpcProfile p, LifeState l, NpcProfile teacher, LearnedSkill theirs, System.Random rng)
        {
            if (teacher == null || theirs == null)
                return false;
            LifeState tl = NpcSimStore.Life(teacher);
            // Reason: teaching costs the teacher time - the generous, the patient and those who like the asker agree.
            // A practised talker asks well and is turned away less.
            int will = NpcTiesRich.BallotLean(teacher, p) + tl.Generosity / 4 + tl.Patience / 6 + (NpcSkillUrge.Close(teacher, p) ? 25 : 0) +
                       NpcSkills.Level(p, "speak") / 8;
            if (will < 30)
            {
                l.WantSkill = theirs.Name;
                NpcProfileStore.AddMemory(p, "I asked " + teacher.Name + " to show me " + theirs.Name + ", but they had no time for me.");
                NpcTiesRich.Shift(p, teacher, -1, 0, 0, 0, 1, 0, "they would not teach me");
                return false;
            }
            LearnedSkill mine = NpcSkills.Find(l, theirs.Name);
            bool fresh = mine == null;
            if (fresh)
                mine = NpcSkills.Learn(p, l, theirs.Name, theirs.Domain, "taught by " + teacher.Name, theirs.How, 0, false, false, "");
            if (mine == null)
                return false;
            // Reason: a pupil cannot be taught past the teacher; a practised teacher passes more on in one sitting.
            int points = 14 + NpcSkills.Use(teacher, "teach", "Teaching", "showing " + p.Name + " " + theirs.Name, 6);
            if (mine.Level >= theirs.Level)
                points = 2;
            // Reason: the teacher's way of doing it replaces the beginner's plain one - know-how really passes on.
            if (!string.IsNullOrEmpty(theirs.How) && (fresh || NpcSkillWays.Plain(mine)))
                mine.How = theirs.How;
            NpcSkills.Gain(p, l, mine, points, true);
            NpcProfileStore.AddMemory(p, teacher.Name + " showed me how they do " + theirs.Name + ".");
            NpcProfileStore.AddMemory(teacher, "I showed " + p.Name + " how I do " + theirs.Name + ".");
            NpcTiesRich.Shift(p, teacher, 2, 2, 3, 0, 2, 2, "they taught me");
            NpcTiesRich.Shift(teacher, p, 1, 0, 0, 0, 2, 0, "I taught them");
            NpcWorldStore.Record(t, teacher.Name + " showed " + p.Name + " how to do " + theirs.Name + ".");
            if (NpcSkills.IdOf(l.WantSkill) == mine.Id)
                l.WantSkill = "";
            return true;
        }

        /// <summary>An hour of their own time at the trade.</summary>
        public static bool Practise(NpcProfile p, LifeState l, LearnedSkill s)
        {
            if (s == null)
                return false;
            NpcSkills.Gain(p, l, s, 6, true);
            return true;
        }

        /// <summary>They read what someone wrote down: now they have been told how it is done - no more than that.</summary>
        public static bool Read(NpcProfile p, LifeState l, WrittenSkill w)
        {
            if (w == null)
                return false;
            LearnedSkill s = NpcSkills.Learn(p, l, w.Name, w.Domain, "the writing of " + w.Author, w.How, 0, true, false, "");
            if (s == null)
                return false;
            w.Readers++;
            NpcProfileStore.AddMemory(p, "I read what " + w.Author + " wrote down about " + w.Name + ". I have yet to try it.");
            return true;
        }

        /// <summary>They write a skill down for the town, in their own words.</summary>
        public static bool Write(TownState t, TownSim ts, NpcProfile p, LifeState l, LearnedSkill s)
        {
            if (s == null || s.Told)
                return false;
            if (ts.SkillBook == null)
                ts.SkillBook = new List<WrittenSkill>();
            ts.SkillBook.Add(new WrittenSkill { Day = NpcWorldStore.Today(), AuthorKey = p.Key, Author = p.Name, Name = s.Name, Domain = s.Domain, How = s.How, Level = s.Level });
            while (ts.SkillBook.Count > MaxWritten)
                ts.SkillBook.RemoveAt(0);
            // Reason: putting a thing into words is itself practised - it is how "Writing things down" begins.
            NpcSkills.Did(p, "lore", "Writing things down", "writing down how they do " + s.Name, 8, true);
            NpcProfileStore.AddMemory(p, "I wrote down how I do " + s.Name + ", so others in " + p.Town + " can learn it.");
            NpcWorldStore.Record(t, p.Name + " wrote down how they do " + s.Name + " for anyone in " + p.Town + " to read.");
            return true;
        }

        static readonly string[] Finds = { "herbs", "timber", "fish", "stone" };
        static readonly string[] FindText = { "a new stand of herbs", "a stand of good timber", "a pool full of fish", "a seam of good stone" };

        /// <summary>They walk the country round the town. Sometimes they find something the town can really use.</summary>
        public static bool Explore(TownState t, TownSim ts, NpcProfile p, LifeState l, System.Random rng)
        {
            LearnedSkill had = NpcSkills.Best(l, "explore");
            bool found = ts.Farmland >= 0 && rng.Next(100) < 30 + (had == null ? 0 : had.Level / 2) + l.Curiosity / 5;
            LearnedSkill s = NpcSkills.Did(p, "explore", "Pathfinding", "walking the country round " + p.Town, 10, found);
            if (s == null)
                return false;
            l.Energy = Mathf.Max(0, l.Energy - 10);
            if (!found)
                return true;
            // Reason: a find adds to a renewable pool the way the seasons do (NpcResources.Renew) - a few units, no coin.
            int kind = rng.Next(Finds.Length), amount = 2 + Mathf.Max(0, NpcSkillBook.Edge(s.Level, 3));
            if (kind == 0) ts.Herbs += amount;
            else if (kind == 1) ts.Timber += amount;
            else if (kind == 2) ts.Fish += amount;
            else ts.Stone += amount;
            NpcProfileStore.AddMemory(p, "I walked the country round " + p.Town + " and found " + FindText[kind] + ".");
            NpcWorldStore.Record(t, p.Name + " found " + FindText[kind] + " outside " + p.Town + ".");
            // #region agent log
            NpcHandover.Dbg("H264", "skill explore find", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"kind\":" + NpcHandover.Q(Finds[kind]) + ",\"amount\":" + amount + ",\"level\":" + s.Level + "}");
            // #endregion
            return true;
        }
    }
}
