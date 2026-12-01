// NPC Minds - fighting as a skill (D21). A fight is practice for both sides and a practised hand wins more often;
// someone who was bullied and learned to defend themself stands their ground the next time; robbers on the road
// are fought off by a trader or guard who can fight. Nothing is learned without a real fight, a real shake-down
// or a real road.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcSkillFight
    {
        public const string Brawling = "Brawling", Defence = "Self-defence", Guarding = "Guarding";
        /// <summary>From this level (novice) a victim no longer hands their gold over.</summary>
        public const int StandLevel = 10;
        /// <summary>They drill in their own time while there is a reason to, up to this level (capable).</summary>
        public const int DrillTo = 25;

        /// <summary>What their fighting skill adds in a street fight (set against Skill and a roll of 30).</summary>
        public static int Odds(NpcProfile p)
        {
            return NpcEconomy.On ? NpcSkills.Level(p, "fight") / 4 : 0;
        }

        /// <summary>A street fight was fought (NpcBonds.Brawl): both learn from it, the winner more.</summary>
        public static void Brawled(NpcProfile winner, NpcProfile loser)
        {
            if (winner == null || loser == null)
                return;
            Fought(winner, Brawling, "a street fight with " + loser.Name, 6, true);
            Fought(loser, Brawling, "a street fight with " + winner.Name, 3, false);
        }

        static LearnedSkill Fought(NpcProfile p, string name, string from, int points, bool won)
        {
            // Reason: the beaten one lies hurt by now (CanAct is false), but was in the fight all the same.
            if (!NpcEconomy.On || p == null || p.Occupation == "child" || NpcPlayerCouncil.IsPlayerKey(p.Key))
                return null;
            return NpcSkills.Did(p, "fight", name, from, points, won);
        }

        /// <summary>A shake-down with nobody to step in (NpcBonds.Bully). True when the victim can fight and stood
        /// their ground - no gold changes hands. False when they could not; they remember who did it to them.</summary>
        public static bool Faced(TownState t, NpcProfile bully, NpcProfile victim)
        {
            if (!NpcEconomy.On || t == null || bully == null || victim == null)
                return false;
            LifeState lv = NpcSimStore.Life(victim);
            int mine = NpcSkills.Level(victim, "fight"), theirs = NpcSkills.Level(bully, "fight");
            if (mine < StandLevel || mine < theirs)
            {
                lv.BulliedBy = bully.Name;
                return false;
            }
            Fought(victim, Defence, "standing up to " + bully.Name, 5, true);
            lv.BulliedBy = "";
            NpcWorldStore.Record(t, bully.Name + " tried to shake down " + victim.Name + ", who stood their ground; " + bully.Name + " left with nothing.");
            NpcProfileStore.AddMemory(victim, bully.Name + " tried to shake me down. I stood my ground and they left with nothing.");
            NpcProfileStore.AddMemory(bully, "I tried to shake down " + victim.Name + ", but they stood their ground. I left it.");
            NpcTiesRich.Shift(bully, victim, 0, 0, 6, 8, 0, 0, "they stood up to me");
            NpcTiesRich.Shift(victim, bully, 0, 0, 0, -10, 0, 0, "I stood up to them");
            NpcTraits.Shape(victim, "courage", 2, "Standing up to " + bully.Name + " worked - a bully backs down from a ready hand.");
            NpcTraits.Shape(bully, "caution", 1, "");
            // #region agent log
            NpcHandover.Dbg("H269", "stood their ground", "{\"victim\":" + NpcHandover.Q(victim.Name) + ",\"bully\":" + NpcHandover.Q(bully.Name) + ",\"mine\":" + mine + ",\"theirs\":" + theirs + "}");
            // #endregion
            return true;
        }

        /// <summary>A friend stepped in and drove the bully off (NpcBonds.Bully): that too is practice.</summary>
        public static void Defended(NpcProfile guard, NpcProfile bully, NpcProfile victim)
        {
            if (guard != null && bully != null && victim != null)
                Fought(guard, Defence, "standing up for " + victim.Name + " against " + bully.Name, 5, true);
        }

        /// <summary>A trader comes back from the road (NpcTrips.Return). The roll under the chance means robbers came;
        /// a trader or guard who can fight may drive them off. True = robbed.</summary>
        public static bool Road(NpcProfile p, NpcProfile guard, string where, int roll, int chance)
        {
            if (roll >= chance)
                return false;
            if (!NpcEconomy.On || p == null)
                return true;
            int mine = NpcSkills.Level(p, "fight"), theirs = guard == null ? 0 : NpcSkills.Level(guard, "fight");
            if (roll < chance - mine / 8 - theirs / 8)
                return true;
            // Reason: the same roll would have cost the load without the fighting hand - so the fight is real, and remembered.
            bool byGuard = guard != null && theirs >= mine;
            if (byGuard)
            {
                Fought(guard, Guarding, "robbers on the road to " + where, 8, true);
                NpcProfileStore.AddMemory(guard, "Robbers set on " + p.Name + "'s wares on the road to " + where + ". I fought them off.");
                NpcProfileStore.AddMemory(p, "Robbers set on us on the road to " + where + ". " + guard.Name + " fought them off.");
                NpcTiesRich.Shift(p, guard, 3, 5, 6, 0, 0, 3, "they fought off robbers for me");
            }
            else
            {
                Fought(p, Defence, "robbers on the road to " + where, 8, true);
                NpcProfileStore.AddMemory(p, "Robbers set on me on the road to " + where + ". I fought them off.");
            }
            TownState home = NpcWorldStore.Town(p.Region, p.Town);
            if (home != null)
                NpcWorldStore.Record(home, "Robbers set on " + p.Name + " on the road to " + where + "; " + (byGuard ? guard.Name : p.Name) + " fought them off.");
            // #region agent log
            NpcHandover.Dbg("H270", "robbers fought off", "{\"trader\":" + NpcHandover.Q(p.Name) + ",\"by\":" + NpcHandover.Q(byGuard ? guard.Name : p.Name) + ",\"roll\":" + roll + ",\"chance\":" + chance + "}");
            // #endregion
            return false;
        }

        /// <summary>A guard walked a trader to market and back (NpcTrips.Escorted): a day's practice at guarding.</summary>
        public static void Escort(NpcProfile guard, NpcProfile trader, string where, bool robbed)
        {
            if (guard != null && trader != null)
                Fought(guard, Guarding, "guarding " + trader.Name + " on the road to " + where, robbed ? 3 : 6, !robbed);
        }

        /// <summary>Spare time (NpcSkillUse): someone with a reason to fear - bullied, robbed, afraid - drills until capable.</summary>
        public static bool Drill(NpcProfile p, LifeState l, LearnedSkill s)
        {
            bool reason = !string.IsNullOrEmpty(l.BulliedBy) || !string.IsNullOrEmpty(l.AvoidTown) || p.Fear >= 40;
            if (!reason || s.Level >= DrillTo || l.Energy < 20)
                return false;
            // Reason: an hour of drill costs strength like any work does.
            l.Energy = Mathf.Max(0, l.Energy - 5);
            return true;
        }
    }

    /// <summary>Skills that pass on at work (D21): an apprentice's lessons and a finished building.</summary>
    public static class NpcSkillMentor
    {
        /// <summary>A day of apprenticeship (NpcApprentice.Teach): the youth learns the mentor's trade as a skill of
        /// their own, with the mentor's way of doing it; the mentor practises teaching.</summary>
        public static void Day(NpcProfile youth, LifeState l, NpcProfile mentor, string trade)
        {
            string name, domain;
            if (!NpcEconomy.On || youth == null || l == null || mentor == null ||
                !NpcSkillBook.ForJob(string.IsNullOrEmpty(trade) ? mentor.Occupation : trade, out name, out domain))
                return;
            LifeState ml = NpcSimStore.Life(mentor);
            LearnedSkill theirs = NpcSkills.Find(ml, name) ?? NpcSkills.Trade(mentor, ml);
            int edge = Mathf.Max(0, NpcSkills.Use(mentor, "teach", "Teaching", "training " + youth.Name, 4));
            string basic = NpcSkillBook.BasicHow(domain);
            LearnedSkill mine = NpcSkills.Find(l, name) ??
                                NpcSkills.Learn(youth, l, name, domain, "taught by " + mentor.Name, theirs != null && theirs.How.Length > 0 ? theirs.How : basic, 0, false, false, "");
            if (mine == null)
                return;
            if (theirs != null && theirs.How.Length > 0 && NpcSkillWays.Plain(mine))
                mine.How = theirs.How;
            // Reason: a pupil is not taught past the master; a practised teacher gets more across in a day.
            NpcSkills.Gain(youth, l, mine, theirs != null && mine.Level >= theirs.Level ? 2 : 8 + edge, true);
        }

        /// <summary>A building was finished (NpcProperty): every hand that worked on it has practised building.</summary>
        public static void Built(NpcProfile hand, string what)
        {
            if (hand != null && hand.Occupation != "child")
                NpcSkills.Did(hand, "build", "Building work", "helping build " + what, 8, true);
        }
    }
}
