// NPC Minds - the urge to learn (D21, spec 31). Every day a person's wish to learn grows - faster for the curious,
// the ambitious, the idle and those with a need they cannot meet. When it is full they do ONE thing about it, chosen
// by scores over what they really know of: try what they were told, teach themself what a need calls for, ask
// someone they know, practise, read or write the town's know-how, go exploring, think their skills over.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public class SkillOption
    {
        public string Kind = "";                // try | self | ask | practise | read | write | explore | invent | think
        public int Score;
        public LearnedSkill Skill;              // their own skill (try, practise, write) or the teacher's (ask)
        public NpcProfile Who;                  // the teacher
        public WrittenSkill Writing;
        public string Name = "", Domain = "", Why = "";
    }

    public static class NpcSkillUrge
    {
        public const int Full = 100;

        /// <summary>One town day: spare-time use of side skills, the urge grows, and the full act on it.</summary>
        public static void Day(TownState t, List<NpcProfile> folk, int day, System.Random rng)
        {
            if (!NpcEconomy.On || t == null || folk == null || rng == null)
                return;
            TownSim ts = NpcSimStore.Town(t.Region, t.Town);
            // Reason: a day that is replayed (F-day-replay) must not grow the urge twice.
            if (ts.SkillDay == day)
                return;
            ts.SkillDay = day;
            int acts = 0;
            foreach (NpcProfile p in folk.ToArray())
            {
                if (!Learner(p))
                    continue;
                LifeState l = NpcSimStore.Life(p);
                NpcSkills.Trade(p, l);
                NpcSkillUse.SpareTime(p, l, ts, folk, day, rng);
                NpcSkillThink.Rust(p, l, day);
                l.LearnUrge = Mathf.Min(Full, l.LearnUrge + Rise(p, l, ts, folk));
                if (l.LearnUrge < Full)
                    continue;
                SkillOption o = Choose(p, l, ts, folk, day, rng);
                bool done = o != null && NpcSkillActs.Do(t, ts, p, l, o, folk, day, rng);
                // Reason: no constant switching (spec 31) - after acting the urge starts over; a failed try waits a few days.
                l.LearnUrge = done ? 0 : 60;
                if (done)
                    acts++;
            }
            NpcSkillHall.Day(t, ts, day);
            NpcSimStore.MarkDirty();
            // #region agent log
            if (acts > 0)
                NpcHandover.Dbg("H262", "skill urge day", "{\"town\":" + NpcHandover.Q(t.Town) + ",\"day\":" + day + ",\"people\":" + folk.Count + ",\"acts\":" + acts + "}");
            // #endregion
        }

        public static bool Learner(NpcProfile p)
        {
            return p != null && SocietySim.CanAct(p) && p.Occupation != "child" && !NpcPlayerCouncil.IsPlayerKey(p.Key);
        }

        /// <summary>How much the wish to learn grows today.</summary>
        public static int Rise(NpcProfile p, LifeState l, TownSim ts, List<NpcProfile> folk)
        {
            int r = 3 + l.Curiosity / 12 + l.Ambition / 20;
            // Reason: idle hands look for something to learn; a need they cannot meet presses hardest.
            if (l.IdleDays > 0)
                r += 5;
            string name, domain, why;
            if (Need(p, l, ts, folk, out name, out domain, out why))
                r += 10;
            return r;
        }

        /// <summary>A need they have no skill for: the skill it calls for, and why (said in the skill's "from").</summary>
        public static bool Need(NpcProfile p, LifeState l, TownSim ts, List<NpcProfile> folk, out string name, out string domain, out string why)
        {
            name = domain = why = "";
            bool noFood = NpcSkills.Best(l, "grow") == null && NpcSkills.Best(l, "gather") == null;
            if (noFood && (l.Hunger >= 60 || (l.Food == 0 && p.Gold < ts.FoodPrice * 3)))
            {
                bool land = ts.Farmland > 0;
                name = land ? "Kitchen gardening" : "Foraging";
                domain = land ? "grow" : "gather";
                why = "food ran short at home";
                return true;
            }
            if (NpcSkills.Best(l, "heal") == null && folk != null)
            {
                NpcProfile hurt = folk.Find(q => q != p && q.Status == "injured" && Close(p, q));
                if (hurt != null)
                {
                    name = "Tending the sick"; domain = "heal"; why = hurt.Name + " lay hurt";
                    return true;
                }
            }
            if (NpcSkills.Best(l, "fight") == null && (!string.IsNullOrEmpty(l.BulliedBy) || !string.IsNullOrEmpty(l.AvoidTown) || p.Fear >= 60))
            {
                name = NpcSkillFight.Defence; domain = "fight";
                why = !string.IsNullOrEmpty(l.BulliedBy) ? "being bullied by " + l.BulliedBy
                    : string.IsNullOrEmpty(l.AvoidTown) ? "living in fear" : "being robbed on the road to " + l.AvoidTown;
                return true;
            }
            if (NpcSkills.Best(l, "craft") == null && l.Tool == 0 && p.Gold < 8)
            {
                name = "Tool mending"; domain = "craft"; why = "having no coin for new tools";
                return true;
            }
            return false;
        }

        /// <summary>Kin and housemates.</summary>
        public static bool Close(NpcProfile p, NpcProfile q)
        {
            if (p == null || q == null || p == q)
                return false;
            if (p.Spouse == q.Name || NpcHouseholds.SameRoof(p, q))
                return true;
            return p.Relations.Exists(r => r.EndsWith(": " + q.Name) && !r.StartsWith("rival") && !r.StartsWith("enemy"));
        }

        /// <summary>People they really know: kin, housemates, their master and fellow hands, anyone they hold a tie to.</summary>
        public static bool Knows(NpcProfile p, NpcProfile q)
        {
            if (p == null || q == null || p == q)
                return false;
            if (Close(p, q) || p.EmployerKey == q.Key || q.EmployerKey == p.Key ||
                (!string.IsNullOrEmpty(p.EmployerKey) && p.EmployerKey == q.EmployerKey))
                return true;
            int aff, trust, respect, fear, fam, oblig;
            NpcTiesRich.Get(p, q, out aff, out trust, out respect, out fear, out fam, out oblig);
            return fam > 0 || aff != 0 || trust != 50 || respect != 50;
        }

        /// <summary>Someone they know who can do this (or anything of this domain) well enough to show it.</summary>
        public static NpcProfile Teacher(NpcProfile p, List<NpcProfile> folk, string domain, out LearnedSkill what)
        {
            what = null;
            NpcProfile best = null;
            int bestScore = int.MinValue;
            foreach (NpcProfile q in folk)
            {
                if (q == null || !SocietySim.CanAct(q) || !Knows(p, q))
                    continue;
                LearnedSkill s = NpcSkills.Best(NpcSimStore.Life(q), domain);
                if (s == null || s.Level < 20)
                    continue;
                int score = s.Level + NpcTiesRich.BallotLean(p, q) * 2;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = q;
                    what = s;
                }
            }
            return best;
        }

        /// <summary>What they could do about the urge, each with a score; the best (with a little chance) is done.</summary>
        public static SkillOption Choose(NpcProfile p, LifeState l, TownSim ts, List<NpcProfile> folk, int day, System.Random rng)
        {
            List<SkillOption> all = Options(p, l, ts, folk, day);
            SkillOption best = null;
            int bestScore = int.MinValue;
            foreach (SkillOption o in all)
            {
                int s = o.Score + rng.Next(10);
                if (s > bestScore)
                {
                    bestScore = s;
                    best = o;
                }
            }
            // #region agent log
            if (best != null)
                NpcHandover.Dbg("H263", "skill urge choice", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"options\":" + all.Count + ",\"chose\":" + NpcHandover.Q(best.Kind) +
                    ",\"score\":" + best.Score + ",\"what\":" + NpcHandover.Q(best.Skill != null ? best.Skill.Name : best.Name) + "}");
            // #endregion
            return best;
        }

        public static List<SkillOption> Options(NpcProfile p, LifeState l, TownSim ts, List<NpcProfile> folk, int day)
        {
            var all = new List<SkillOption>();
            List<LearnedSkill> mine = NpcSkills.Of(l);
            bool room = mine.Count < NpcSkills.MaxPerPerson;
            // Try what they were only told
            foreach (LearnedSkill s in mine)
                if (s.Told)
                    all.Add(new SkillOption { Kind = "try", Skill = s, Score = 60 + l.Curiosity / 4 });
            // A need: ask someone they know who can do it, else teach themself
            string name, domain, why;
            if (room && Need(p, l, ts, folk, out name, out domain, out why))
            {
                LearnedSkill theirs;
                NpcProfile who = Teacher(p, folk, domain, out theirs);
                if (who != null)
                    all.Add(new SkillOption { Kind = "ask", Who = who, Skill = theirs, Why = why, Score = 85 });
                all.Add(new SkillOption { Kind = "self", Name = name, Domain = domain, Why = why, Score = 75 });
            }
            // Ask someone they know to show them something they cannot do (or do much worse)
            foreach (NpcProfile q in folk)
            {
                if (q == null || !SocietySim.CanAct(q) || !Knows(p, q))
                    continue;
                foreach (LearnedSkill s in NpcSkills.Of(NpcSimStore.Life(q)))
                {
                    if (s.Told || s.Level < 25)
                        continue;
                    LearnedSkill own = NpcSkills.Find(l, s.Name);
                    if (own == null ? !room : own.Level + 20 > s.Level)
                        continue;
                    int score = 30 + NpcTiesRich.BallotLean(p, q) + l.Sociability / 5 + (own != null ? 10 : 0) +
                                (NpcSkills.IdOf(l.WantSkill) == s.Id ? 30 : 0);
                    all.Add(new SkillOption { Kind = "ask", Who = q, Skill = s, Score = score });
                }
            }
            // Practise the trade in their own time
            LearnedSkill trade = mine.Find(x => x.Trade);
            if (trade != null && trade.Level < 100)
                all.Add(new SkillOption { Kind = "practise", Skill = trade, Score = 30 + l.Ambition / 3 + (l.IdleDays > 0 ? 10 : 0) });
            // Read what someone wrote down
            if (room && ts.SkillBook != null)
                foreach (WrittenSkill w in ts.SkillBook)
                    if (w.AuthorKey != p.Key && NpcSkills.Find(l, w.Name) == null)
                    {
                        all.Add(new SkillOption { Kind = "read", Writing = w, Score = 35 + l.Curiosity / 3 });
                        break;
                    }
            // Write their own skill down for others
            foreach (LearnedSkill s in mine)
                if (!s.Told && s.Level >= 45 && (ts.SkillBook == null || !ts.SkillBook.Exists(w => w.AuthorKey == p.Key && NpcSkills.IdOf(w.Name) == s.Id)))
                {
                    all.Add(new SkillOption { Kind = "write", Skill = s, Score = 25 + l.Generosity / 3 + (s.Level >= 65 ? 15 : 0) });
                    break;
                }
            // Go and look at the country round the town
            if (l.Energy >= 40)
                all.Add(new SkillOption { Kind = "explore", Score = 15 + l.Curiosity / 2 - l.Caution / 5 });
            NpcSkillInvent.Options(all, p, l, day);
            NpcSkillThink.Options(all, p, l, day);
            return all;
        }
    }
}
