// NPC Minds - the skill book (D21): finding, learning, practising and using a person's skills. Every skill here came
// from something that happened - days worked, being taught, a talk, working it out - and its level changes what the
// person's work really yields. The urge to learn lives in NpcSkillUrge, new skills in NpcSkillInvent.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcSkills
    {
        public const int MaxPerPerson = 8;      // Reason: bounded (spec 31) - a person is not good at everything
        public const int DayPoints = 10;        // one plain day of practice
        const int MaxNotes = 3;

        public static List<LearnedSkill> Of(LifeState l)
        {
            if (l.Skills == null)
                l.Skills = new List<LearnedSkill>();
            return l.Skills;
        }

        public static string IdOf(string name)
        {
            return (name ?? "").Trim().ToLowerInvariant();
        }

        public static LearnedSkill Find(LifeState l, string name)
        {
            string id = IdOf(name);
            return id.Length == 0 ? null : Of(l).Find(x => x.Id == id);
        }

        /// <summary>Their best skill of a domain that they have really used (what was only told does not count).</summary>
        public static LearnedSkill Best(LifeState l, string domain)
        {
            LearnedSkill best = null;
            foreach (LearnedSkill s in Of(l))
                if (s.Domain == domain && !s.Told && (best == null || s.Level > best.Level))
                    best = s;
            return best;
        }

        public static int Level(NpcProfile p, string domain)
        {
            if (p == null)
                return 0;
            LearnedSkill s = Best(NpcSimStore.Life(p), domain);
            return s == null ? 0 : s.Level;
        }

        const string SeedYears = "years at the trade", SeedPlain = "their work at the trade";
        const int WorkFromAge = 16, YearsCap = 40;

        /// <summary>What a grown person brings to the trade of their life from the years they have lived: two levels a
        /// year from sixteen, "capable" at twenty-nine - and no further, a skilled hand is made by practice in the game.</summary>
        public static int FromYears(NpcProfile p)
        {
            return p == null ? 0 : Mathf.Clamp((p.Age - WorkFromAge) * 2, 0, YearsCap);
        }

        // Reason: people who lived before the skill book already worked for years - their days at work, the old Skill
        // number and their years become the level of their first trade.
        static int First(NpcProfile p, LifeState l)
        {
            return Mathf.Max(Mathf.Max(NpcSkillBook.LevelOf(l.Xp * DayPoints), p.Skill * 6 / 10), FromYears(p));
        }

        static void Raise(LearnedSkill s, int level)
        {
            if (s.Level >= level)
                return;
            s.Xp = NpcSkillBook.XpFor(level);
            s.Level = NpcSkillBook.LevelOf(s.Xp);
            s.Peak = Mathf.Max(s.Peak, s.Level);
        }

        /// <summary>The skill of the trade they follow now; made on first use from the days they already worked.</summary>
        public static LearnedSkill Trade(NpcProfile p, LifeState l)
        {
            string name, domain;
            if (p == null || l == null || !NpcSkillBook.ForJob(p.Occupation, out name, out domain))
                return null;
            LearnedSkill s = Find(l, name);
            if (s != null && s.Trade && !s.Told)
            {
                // Reason: L13 - a book written before a person's years counted is put right: the trade they have
                // always followed is worth at least their years at it (and a year more of it, a little more).
                if (s.From == SeedPlain && s.Level < FromYears(p))
                {
                    Raise(s, FromYears(p));
                    if (s.Level >= 25)
                        s.From = SeedYears;
                    NpcSimStore.MarkDirty();
                }
                return s;
            }
            LearnedSkill old = Of(l).Find(x => x.Trade);
            foreach (LearnedSkill x in Of(l))
                x.Trade = false;
            if (s == null)
            {
                // Reason: a first trade starts from the life already lived (First). A changed trade starts low; a
                // kindred one keeps half the old hand.
                int level = old == null ? First(p, l) : old.Domain == domain ? old.Level / 2 : 0;
                s = Add(l, name, domain, old == null ? (level >= 25 ? SeedYears : SeedPlain) : "taking up the trade", NpcSkillBook.BasicHow(domain), level);
            }
            else if (old == null)
            {
                // Reason: L11 - a first trade they were already shown (as a child at home) starts from what they
                // learned then, and never below where anybody starts a first trade from.
                Raise(s, First(p, l));
            }
            if (s == null)
                return null;
            s.Trade = true;
            s.Told = false;
            NpcSimStore.MarkDirty();
            return s;
        }

        /// <summary>Writes a new skill into their book. Null when the name or domain is no good or the book is full
        /// of skills they use more. "told" = they only heard how it is done.</summary>
        public static LearnedSkill Learn(NpcProfile p, LifeState l, string name, string domain, string from, string how,
                                         int level, bool told, bool made, string parent)
        {
            name = NpcProfileStore.Clip((name ?? "").Trim(), 40);
            if (p == null || l == null || name.Length < 3 || !NpcSkillBook.IsDomain(domain))
                return null;
            LearnedSkill s = Find(l, name);
            if (s != null)
                return s;
            s = Add(l, name, domain, from, how, level);
            if (s == null)
                return null;
            s.Told = told;
            s.Made = made;
            s.Parent = IdOf(parent);
            // #region agent log
            NpcHandover.Dbg("H260", "skill learned", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"skill\":" + NpcHandover.Q(s.Name) +
                ",\"domain\":" + NpcHandover.Q(domain) + ",\"from\":" + NpcHandover.Q(s.From) + ",\"told\":" + NpcHandover.B(told) +
                ",\"made\":" + NpcHandover.B(made) + ",\"count\":" + l.Skills.Count + "}");
            // #endregion
            return s;
        }

        static LearnedSkill Add(LifeState l, string name, string domain, string from, string how, int level)
        {
            List<LearnedSkill> all = Of(l);
            if (all.Count >= MaxPerPerson)
            {
                // Reason: a full book gives up its least practised side skill - never the trade, never a better one.
                LearnedSkill drop = null;
                foreach (LearnedSkill x in all)
                    if (!x.Trade && (drop == null || x.Xp < drop.Xp))
                        drop = x;
                if (drop == null || drop.Level >= 25)
                    return null;
                all.Remove(drop);
            }
            int today = NpcWorldStore.Today();
            LearnedSkill s = new LearnedSkill
            {
                Id = IdOf(name), Name = name, Domain = domain, From = NpcProfileStore.Clip(from ?? "", 60),
                How = NpcProfileStore.Clip(NpcSkillWays.For(name, domain, how), 160), Day = today, LastDay = today
            };
            s.Xp = NpcSkillBook.XpFor(level);
            s.Level = NpcSkillBook.LevelOf(s.Xp);
            s.Peak = s.Level;
            all.Add(s);
            NpcSimStore.MarkDirty();
            return s;
        }

        /// <summary>The skill was put to use: practice points, and a memory when a new rank is reached.</summary>
        public static void Gain(NpcProfile p, LifeState l, LearnedSkill s, int points, bool won)
        {
            if (p == null || s == null)
                return;
            int before = s.Level;
            s.Uses++;
            if (won)
                s.Wins++;
            // Reason: what was only told becomes their own the first time they really try it.
            s.Told = false;
            NpcSkillWays.Mend(s);
            s.Xp += Mathf.Max(0, points);
            s.Level = NpcSkillBook.LevelOf(s.Xp);
            if (s.Level > s.Peak)
                s.Peak = s.Level;
            s.LastDay = NpcWorldStore.Today();
            NpcSimStore.MarkDirty();
            if (NpcSkillBook.Rank(s.Level) > NpcSkillBook.Rank(before))
                Milestone(p, s);
        }

        static void Milestone(NpcProfile p, LearnedSkill s)
        {
            string word = NpcSkillBook.Word(s.Level);
            NpcProfileStore.AddMemory(p, "With practice I have " + NpcSkillBook.Reached(s.Level, s.Name) + ".");
            // Reason: the old Skill number (about forty pick rules read it) follows real practice at the trade.
            if (s.Trade && s.Level > p.Skill)
            {
                p.Skill = s.Level;
                NpcProfileStore.MarkDirty();
            }
            // Reason: the town only takes note of a hand that stands out; first steps stay the person's own memory.
            if (NpcSkillBook.Rank(s.Level) >= 3)
                NpcWorldStore.Record(NpcWorldStore.Town(p.Region, p.Town), p.Name + " has " + NpcSkillBook.Reached(s.Level, s.Name) + ".");
            // #region agent log
            NpcHandover.Dbg("H261", "skill rank", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"skill\":" + NpcHandover.Q(s.Name) +
                ",\"level\":" + s.Level + ",\"rank\":" + NpcHandover.Q(word) + ",\"uses\":" + s.Uses + "}");
            // #endregion
        }

        /// <summary>A paid day at their trade: the trade's skill is practised (NpcEconomy.Work).</summary>
        public static void Practice(NpcProfile p, LifeState l)
        {
            LearnedSkill s = Trade(p, l);
            if (s == null)
                return;
            // Reason: the curious pick more up from the same day, a mentor at their side more still; a broken tool less.
            int points = DayPoints + (l.Curiosity >= 65 ? 2 : 0) + (string.IsNullOrEmpty(l.Mentor) ? 0 : 3) - (l.Tool == 0 ? 3 : 0);
            Gain(p, l, s, points, true);
            // Reason: a way they worked out for this trade is used at the same work, so it grows with it.
            foreach (LearnedSkill x in Of(l).ToArray())
                if (x.Parent == s.Id && x.Domain == s.Domain && !x.Told)
                    Gain(p, l, x, 3, true);
        }

        /// <summary>A day their trade brought nothing in: it counts as a use that came to nothing (they think it over later).</summary>
        public static void Failed(NpcProfile p, LifeState l)
        {
            LearnedSkill s = Trade(p, l);
            if (s != null)
                Gain(p, l, s, 0, false);
        }

        // Reason: techniques grown out of the trade's skill add a little on top (at most a tenth), each by its own level.
        static float Extra(LifeState l, LearnedSkill s)
        {
            float extra = 0f;
            if (s != null)
                foreach (LearnedSkill x in Of(l))
                    if (x.Parent == s.Id && x.Domain == s.Domain && !x.Told)
                        extra += x.Level * 0.0005f;
            return Mathf.Min(0.1f, extra);
        }

        /// <summary>They really did something of this domain: their best skill of it is practised - or, the first time
        /// they do such a thing, begun under this name (learning by doing).</summary>
        public static LearnedSkill Did(NpcProfile p, string domain, string name, string from, int points, bool won)
        {
            if (p == null || !NpcEconomy.On)
                return null;
            LifeState l = NpcSimStore.Life(p);
            LearnedSkill s = Best(l, domain);
            if (s == null)
                s = Find(l, name) ?? Learn(p, l, name, domain, from, NpcSkillBook.BasicHow(domain), 0, false, false, "");
            Gain(p, l, s, points, won);
            return s;
        }

        /// <summary>Did + the whole-number edge it gives this once (0 for a plain hand, up to max for a master).</summary>
        public static int Use(NpcProfile p, string domain, string name, string from, int max)
        {
            LearnedSkill s = Did(p, domain, name, from, DayPoints, true);
            return s == null ? 0 : NpcSkillBook.Edge(s.Level, max);
        }

        /// <summary>What a day at their trade yields, raised or cut by how good they are at it.</summary>
        public static int AtTrade(NpcProfile p, LifeState l, int amount)
        {
            LearnedSkill s = Trade(p, l);
            return Apply(s, amount, Extra(l, s));
        }

        /// <summary>The same for work outside the trade: their best skill of that domain decides.</summary>
        public static int Scale(NpcProfile p, LifeState l, string domain, int amount)
        {
            return p == null || l == null ? amount : Apply(Best(l, domain), amount, 0f);
        }

        static int Apply(LearnedSkill s, int amount, float extra)
        {
            if (amount <= 0)
                return amount;
            if (s == null)
                return Mathf.Max(1, Mathf.RoundToInt(amount * NpcSkillBook.Factor(0)));
            // Reason: yields are small whole numbers; the fraction is carried so the level shows over days, not luck.
            float x = amount * (NpcSkillBook.Factor(s.Level) + extra) + s.Part;
            int whole = (int)x;
            s.Part = x - whole;
            return whole;
        }

        /// <summary>A small whole-number edge (about -max/5 .. +max) for counts such as building progress.</summary>
        public static int Edge(NpcProfile p, LifeState l, string domain, int max)
        {
            if (p == null || l == null)
                return 0;
            LearnedSkill s = Best(l, domain);
            return NpcSkillBook.Edge(s == null ? 0 : s.Level, max);
        }

        /// <summary>What thinking a skill over taught them, kept with the skill (newest last).</summary>
        public static void Note(LearnedSkill s, string text)
        {
            if (s == null || string.IsNullOrEmpty(text))
                return;
            if (s.Notes == null)
                s.Notes = new List<string>();
            s.Notes.Add(NpcWorldStore.Today() + "|" + NpcProfileStore.Clip(text, 140).Replace("|", "/"));
            NpcProfileStore.TrimList(s.Notes, MaxNotes);
            NpcSimStore.MarkDirty();
        }
    }
}
