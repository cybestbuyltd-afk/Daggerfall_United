// NPC Minds - the skill book's checks, fifth part (D21): skills at work between people - a practised fighter wins
// the street fight, someone bullied learns to stand their ground, robbers on the road are fought off, and the sick
// go to the better healer. Run inside NpcChordSandbox.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static partial class NpcSkillTest
    {
        static void Fights(TownState t, List<NpcProfile> folk, List<NpcProfile> able)
        {
            TownSim ts = NpcSimStore.Town(t.Region, t.Town);
            List<NpcProfile> free = able.FindAll(p => !p.Protected);
            if (free.Count < 3)
            {
                Say("check 'skills at work between people': NOT RUN - fewer than three unprotected adults");
                return;
            }
            StreetFight(t, Pick(free, 0), Pick(free, 1));
            StandsGround(t, ts, Pick(free, 2), Pick(free, 0));
            OnTheRoad(t, Pick(free, 1), Pick(free, 2));
            BetterHealer(Pick(free, 0), Pick(free, 1), Pick(free, 2));
            Apprentice(t, folk, free);
            TownPage(t, ts, Pick(free, 1), Pick(free, 2));
            Expedition(t, folk, Pick(free, 0));
            CouncilSpeech(t, ts, free);
            Stall(ts, Pick(free, 1));
            ChildLessons(Pick(free, 0), Pick(free, 2));
            TeachesPlayer(Pick(free, 1), Pick(free, 2));
            TwiceNamed();
            Years(Pick(free, 0));
            HallClasses(t, ts, free);
            StandIn(t, ts, Pick(free, 0));
            SeatTruth(t, ts, Pick(free, 1));
        }

        // 35. A practised speaker carries a divided council; putting a matter before it is practice at speech.
        static void CouncilSpeech(TownState t, TownSim ts, List<NpcProfile> free)
        {
            NpcProfile by = Pick(free, 0);
            List<NpcProfile> seats = free.FindAll(x => x != by && x.Spouse != by.Name);
            if (seats.Count > 3)
                seats.RemoveRange(3, seats.Count - 3);
            var council = new List<string>(ts.Council);
            var kept = new List<LearnedSkill>(NpcSkills.Of(NpcSimStore.Life(by)));
            int tax = ts.TaxPercent;
            try
            {
                ts.Council.Clear();
                foreach (NpcProfile c in seats)
                {
                    // Reason: a council of two minds - no purse of their own to gain, no tie to the mover either way.
                    NoFight(c).Generosity = 0;
                    c.Gold = 0;
                    c.Relations.RemoveAll(r => r.EndsWith(": " + by.Name));
                    by.Relations.RemoveAll(r => r.EndsWith(": " + c.Name));
                    NpcTiesRich.Set(c, by, 0, 0, 0, 0, 0, 0, "skill test");
                    ts.Council.Add(c.Key);
                }
                int[] a = Votes(t, ts, by, tax, 0), b = Votes(t, ts, by, tax, 100);
                bool told = t.Journal.Exists(j => j.Contains(by.Name + " spoke for it before the council, and that is what carried it"));
                Check("a practised speaker carries a divided council, and speaking there is practice", seats.Count >= 2 && a[1] == TripCount && a[2] == 0 && a[0] < TripCount &&
                      b[0] > a[0] && b[2] == b[0] - a[0] && told,
                      by.Name + " put \"Lower the tax\" to " + seats.Count + " councillors " + TripCount + " times: agreed " + a[0] + " times with no skill at speech (practised on " + a[1] +
                      ", carried by the speech " + a[2] + "); as a master speaker agreed " + b[0] + " times, " + b[2] + " of them carried by the speech; the town journal tells of it=" + told);
            }
            finally
            {
                ts.Council.Clear();
                ts.Council.AddRange(council);
                ts.TaxPercent = tax;
                LifeState l = NpcSimStore.Life(by);
                l.Skills.Clear();
                l.Skills.AddRange(kept);
            }
        }

        /// <summary>The same seeded votes; returns times agreed, times the mover practised, times the speech carried it.</summary>
        static int[] Votes(TownState t, TownSim ts, NpcProfile by, int tax, int level)
        {
            int[] r = new int[3];
            LifeState l = NoFight(by);
            for (int i = 0; i < TripCount; i++)
            {
                l.Skills.RemoveAll(x => x.Domain == "speak");
                if (level > 0)
                    NpcSkills.Learn(by, l, "Oratory", "speak", "years of it", NpcSkillBook.BasicHow("speak"), level, false, false, "");
                by.Memories.RemoveAll(m => m.Contains("my words carried it"));
                if (by.MemoryRecords != null)
                    by.MemoryRecords.RemoveAll(m => m != null && m.Text != null && m.Text.Contains("my words carried it"));
                ts.TaxPercent = tax;
                var motion = new CouncilMotion
                {
                    Id = NpcSimStore.NextId(), Kind = "tax", Text = "Lower the tax to " + (tax - 2) + "%", ByKey = by.Key, ByName = by.Name,
                    Target = (tax - 2).ToString(), Day = NpcWorldStore.Today(), Why = "the town purse is full",
                };
                NpcCouncil.RuleNow(t, ts, motion, new System.Random(300 + i));
                LearnedSkill s = NpcSkills.Best(l, "speak");
                if (motion.Yes > motion.No) r[0]++;
                if (s != null && s.Uses == 1) r[1]++;
                if (Mem(by, "my words carried it")) r[2]++;
            }
            return r;
        }

        const int TripCount = 40;

        // 34. What a person knows carries them through an expedition, and every expedition teaches them.
        static void Expedition(TownState t, List<NpcProfile> folk, NpcProfile p)
        {
            bool deaths = NpcMindsConfig.Settings.AllowDeaths;
            string job = p.Occupation;
            // Reason: the last check reads this person's book back from the save - it is put back as it was.
            var kept = new List<LearnedSkill>(NpcSkills.Of(NpcSimStore.Life(p)));
            // Reason: the same forty trips are made twice, without and with the skills; a death would end the comparison.
            NpcMindsConfig.Settings.AllowDeaths = false;
            try
            {
                p.Occupation = "labourer";
                int[] a = Trips(t, folk, p, 0), b = Trips(t, folk, p, 100);
                bool learns = a[2] == TripCount && a[3] > 0 && a[3] < TripCount && a[4] == 0;
                bool carries = b[0] < a[0] && b[1] > a[1] && b[4] >= Mathf.Max(a[0] - b[0], b[1] - a[1]) && b[4] <= (a[0] - b[0]) + (b[1] - a[1]);
                Check("what a person knows carries them through an expedition, and every expedition teaches them", learns && carries,
                      p.Name + ", " + TripCount + " trips to Privateer's Hold with no skills: " + a[0] + " came back wounded, " + a[1] + " with loot; \"" + NpcSkillTrail.Delving +
                      "\" practised on " + a[2] + ", a fight on " + a[3] + "; the same trips as a master of fighting and of finding the way: " + b[0] + " wounded, " + b[1] +
                      " with loot, and on " + b[4] + " they know the skill made the difference (" + lastThanks + ")");
            }
            finally
            {
                NpcMindsConfig.Settings.AllowDeaths = deaths;
                p.Occupation = job;
                LifeState l = NoFight(p);
                l.Skills.Clear();
                l.Skills.AddRange(kept);
            }
        }

        static string lastThanks = "";

        /// <summary>The same seeded trips; returns wounded, with loot, trips with explore practice, with a fight, with the memory.</summary>
        static int[] Trips(TownState t, List<NpcProfile> folk, NpcProfile p, int level)
        {
            int[] r = new int[5];
            for (int i = 0; i < TripCount; i++)
            {
                LifeState l = NoFight(p);
                l.Skills.Clear();
                if (level > 0)
                {
                    NpcSkills.Learn(p, l, "Sword work", "fight", "years of it", NpcSkillBook.BasicHow("fight"), level, false, false, "");
                    NpcSkills.Learn(p, l, "Pathfinding", "explore", "years of it", NpcSkillBook.BasicHow("explore"), level, false, false, "");
                }
                // Reason: a memory is kept once; each trip here is looked at by itself.
                p.Memories.RemoveAll(m => m.Contains("Knowing "));
                if (p.MemoryRecords != null)
                    p.MemoryRecords.RemoveAll(m => m != null && m.Text != null && m.Text.Contains("Knowing "));
                p.Skill = 25;
                p.Status = "away";
                p.AwayPlace = "Privateer's Hold";
                p.StatusUntilDay = NpcWorldStore.Today();
                l.TripGoods = 0;
                l.AdventureWith = "";
                int gold = p.Gold;
                NpcExpedition.Resolve(p, t, folk, new System.Random(700 + i), new EventBudget(3));
                LearnedSkill way = NpcSkills.Best(l, "explore"), arms = NpcSkills.Best(l, "fight");
                if (p.Status == "injured") r[0]++;
                else if (p.Gold - gold >= 50) r[1]++;
                if (way != null && way.Uses == 1) r[2]++;
                if (arms != null && arms.Uses == 1) r[3]++;
                string thanks = p.Memories.Find(m => m.Contains("Knowing "));
                if (thanks != null)
                {
                    r[4]++;
                    lastThanks = thanks;
                }
            }
            return r;
        }

        // 33. The council page of the journal lists the town's skilled hands and the know-how written down.
        static void TownPage(TownState t, TownSim ts, NpcProfile hand, NpcProfile plain)
        {
            LifeState hl = NoFight(hand), pl = NoFight(plain);
            LearnedSkill best = NpcSkills.Trade(hand, hl);
            best.Xp = NpcSkillBook.XpFor(70);
            best.Level = best.Peak = 70;
            LearnedSkill low = NpcSkills.Trade(plain, pl);
            low.Xp = NpcSkillBook.XpFor(20);
            low.Level = low.Peak = 20;
            bool wrote = NpcSkillActs.Write(t, ts, hand, hl, best);
            JEntry e = new JEntry();
            NpcSkillShow.Town(e, ts);
            JSection hands = e.Sections.Find(x => x.Title == "Skilled hands"), written = e.Sections.Find(x => x.Title == "Know-how written down");
            bool listed = hands != null && hands.Lines.Exists(x => x.Label == best.Name && x.Text.StartsWith(hand.Name + "  -  expert")) &&
                          !hands.Lines.Exists(x => x.Text.StartsWith(plain.Name + "  -  "));
            bool book = wrote && written != null && written.Lines.Exists(x => x.Label == best.Name && x.Text.StartsWith("By " + hand.Name + ", ") && x.Text.Contains(best.How));
            Check("the council page lists the town's skilled hands and the know-how written down", listed && book,
                  (hands == null ? "no skilled hands listed" : hands.Lines.Count + " skilled hands, first: " + hands.Lines[0].Label + " - " + hands.Lines[0].Text) + "; " + plain.Name +
                  " (novice) is not listed=" + listed + "; " + (written == null ? "nothing written" : written.Lines.Count + " writings, newest: " + written.Lines[0].Label + " - " + written.Lines[0].Text));
        }

        // 32. An apprentice learns the mentor's trade as a skill of their own, in the mentor's way.
        static void Apprentice(TownState t, List<NpcProfile> folk, List<NpcProfile> free)
        {
            NpcProfile mentor = Pick(free, 0);
            NpcProfile youth = free.Find(x => x != mentor && x.Occupation != mentor.Occupation);
            if (youth == null)
            {
                Say("check 'an apprentice learns the mentor's trade': NOT RUN - everyone here follows the same trade");
                return;
            }
            LifeState ml = NoFight(mentor), l = NoFight(youth);
            LearnedSkill theirs = NpcSkills.Trade(mentor, ml);
            const string way = "Do the slow part first and never hurry the finish.";
            theirs.How = way;
            theirs.Xp = NpcSkillBook.XpFor(70);
            theirs.Level = theirs.Peak = 70;
            string trade = mentor.Occupation, was = youth.Occupation;
            l.Skills.RemoveAll(x => x.Id == theirs.Id);
            l.Mentor = mentor.Key + "|0|" + trade;
            int day = NpcWorldStore.Today(), lessons = 0;
            for (; lessons < 30 && !string.IsNullOrEmpty(l.Mentor); lessons++)
                NpcApprentice.TickTeachOnce(t, youth, folk, day + lessons);
            LearnedSkill mine = NpcSkills.Find(l, theirs.Name), teach = NpcSkills.Best(ml, "teach");
            bool taught = mine != null && mine.From == "taught by " + mentor.Name && mine.How == way && mine.Uses == lessons && mine.Level >= 10 && mine.Level < theirs.Level;
            bool theirTrade = youth.Occupation == trade && NpcSkills.Trade(youth, l) == mine && mine != null && mine.Trade;
            Check("an apprentice learns the mentor's trade as a skill of their own, in the mentor's way", taught && theirTrade && teach != null && teach.Uses == lessons,
                  youth.Name + " (" + was + ") had " + lessons + " days under " + mentor.Name + " (" + trade + ", level " + theirs.Level + "): \"" + (mine == null ? "" : mine.Name) + "\" level " +
                  (mine == null ? 0 : mine.Level) + ", " + (mine == null ? "" : mine.From) + ", their way now \"" + (mine == null ? "" : mine.How) + "\"; now a " + youth.Occupation +
                  " by trade=" + theirTrade + "; " + mentor.Name + " practised \"" + (teach == null ? "" : teach.Name) + "\" " + (teach == null ? 0 : teach.Uses) + " times");
        }

        static LifeState NoFight(NpcProfile p)
        {
            LifeState l = Calm(p);
            // Reason: only the trade is kept, so there is room in the book and no fighting skill from earlier checks.
            l.Skills.RemoveAll(x => !x.Trade || x.Domain == "fight");
            l.BulliedBy = "";
            p.StatusUntilDay = -1;
            return l;
        }

        /// <summary>How many of n street fights a won (told by the wins counted in a's skill).</summary>
        static int Brawls(TownState t, NpcProfile a, NpcProfile b, int n, int seed)
        {
            LifeState la = NpcSimStore.Life(a);
            LearnedSkill before = NpcSkills.Best(la, "fight");
            int wins = before == null ? 0 : before.Wins;
            for (int i = 0; i < n; i++)
            {
                a.Status = b.Status = "home";
                a.StatusUntilDay = b.StatusUntilDay = -1;
                NpcBonds.Fight(t, a, b, NpcWorldStore.Today() + i, new System.Random(seed + i));
            }
            a.Status = b.Status = "home";
            a.StatusUntilDay = b.StatusUntilDay = -1;
            NpcSimStore.Life(a).Ailment = NpcSimStore.Life(b).Ailment = "";
            LearnedSkill after = NpcSkills.Best(la, "fight");
            return after == null ? 0 : after.Wins - wins;
        }

        // 28. A street fight is practice for both, and the practised hand wins it.
        static void StreetFight(TownState t, NpcProfile a, NpcProfile b)
        {
            LifeState la = NoFight(a), lb = NoFight(b);
            a.Skill = b.Skill = 30;
            int even = Brawls(t, a, b, 20, 500);
            LearnedSkill sa = NpcSkills.Best(la, "fight"), sb = NpcSkills.Best(lb, "fight");
            bool both = sa != null && sb != null && sa.Uses == 20 && sb.Uses == 20 && sa.Wins + sb.Wins == 20 && sa.Name == NpcSkillFight.Brawling;
            string began = sa == null || sb == null ? "no skill began" : "both began \"" + sa.Name + "\" (" + a.Name + " level " + sa.Level + ", " + b.Name + " level " + sb.Level + ")";
            NoFight(a);
            NoFight(b);
            NpcSkills.Learn(a, la, "Brawling", "fight", "years of it", NpcSkillBook.BasicHow("fight"), 100, false, false, "");
            int skilled = Brawls(t, a, b, 20, 900);
            Check("a street fight is practice for both, and the practised hand wins it", both && even >= 3 && even <= 17 && skilled >= 18,
                  "two equal hands: " + a.Name + " won " + even + " of 20, " + began + "; with " + a.Name + " a master: " + skilled + " of 20");
        }

        // 29. Someone bullied teaches themself to fight, drills, and stands their ground the next time.
        static void StandsGround(TownState t, TownSim ts, NpcProfile v, NpcProfile bully)
        {
            LifeState lv = NoFight(v);
            NoFight(bully);
            v.Gold = 50;
            int day = NpcWorldStore.Today();
            NpcBonds.ShakeDown(t, bully, v, day, new System.Random(3));
            int lost = 50 - v.Gold;
            string name, domain, why;
            bool need = NpcSkillUrge.Need(v, lv, ts, new List<NpcProfile>(), out name, out domain, out why);
            bool wants = lost > 0 && lv.BulliedBy == bully.Name && need && domain == "fight" && why == "being bullied by " + bully.Name;
            bool began = need && NpcSkillActs.Self(t, v, lv, name, domain, why);
            LearnedSkill s = NpcSkills.Best(lv, "fight");
            int drills = 0;
            while (s != null && s.Level < NpcSkillFight.StandLevel && drills < 40 && NpcSkillUse.Use(v, lv, s, ts, folk0, day + drills))
            {
                drills++;
                lv.Energy = 80;
            }
            int gold = v.Gold;
            NpcBonds.ShakeDown(t, bully, v, day + 30, new System.Random(4));
            bool stood = s != null && v.Gold == gold && lv.BulliedBy == "" && Mem(v, bully.Name + " tried to shake me down. I stood my ground") &&
                         Mem(bully, "but they stood their ground") && t.Journal.Exists(j => j.Contains(v.Name + ", who stood their ground"));
            // No reason left to drill: the skill is used when it is needed, not as a chore
            v.Fear = 0;
            bool rests = s != null && !NpcSkillUse.Use(v, lv, s, ts, folk0, day + 31);
            Check("someone bullied teaches themself to fight, drills, and stands their ground the next time", wants && began && stood && rests && drills > 0,
                  bully.Name + " took " + lost + " gold off " + v.Name + "; " + v.Name + " began \"" + (s == null ? "" : s.Name) + "\" (" + (s == null ? "" : s.From) + "), drilled " + drills +
                  " evenings to level " + (s == null ? 0 : s.Level) + "; the next shake-down took " + (gold - v.Gold) + " gold (stood=" + stood + "), drills on without a reason=" + !rests);
        }

        static readonly List<NpcProfile> folk0 = new List<NpcProfile>();

        // 30. Robbers on the road are fought off by a trader or guard who can fight.
        static void OnTheRoad(TownState t, NpcProfile p, NpcProfile guard)
        {
            LifeState l = NoFight(p);
            LifeState lg = NoFight(guard);
            const string where = "Eastwick";
            const int chance = 14;
            bool quiet = !NpcSkillFight.Road(p, null, where, 20, chance);
            bool robbed = NpcSkillFight.Road(p, null, where, 5, chance) && !Mem(p, "I fought them off");
            LearnedSkill mine = NpcSkills.Learn(p, l, "Self-defence", "fight", "teaching themself", NpcSkillBook.BasicHow("fight"), 80, false, false, "");
            int uses = mine.Uses;
            bool fought = !NpcSkillFight.Road(p, null, where, 5, chance) && mine.Uses == uses + 1 && Mem(p, "Robbers set on me on the road to " + where + ". I fought them off.") &&
                          t.Journal.Exists(j => j.Contains("Robbers set on " + p.Name + " on the road to " + where));
            bool tooMany = NpcSkillFight.Road(p, null, where, 2, chance);
            NoFight(p);
            LearnedSkill theirs = NpcSkills.Learn(guard, lg, "Guard work", "fight", "years at it", NpcSkillBook.BasicHow("fight"), 80, false, false, "");
            bool guarded = !NpcSkillFight.Road(p, guard, where, 5, chance) && theirs.Uses == 1 && Mem(guard, "Robbers set on " + p.Name + "'s wares on the road to " + where + ". I fought them off.") &&
                           Mem(p, guard.Name + " fought them off.");
            // The real thing once: a trade trip that ends today comes home through the same rule
            string home = "no town near enough for a trip";
            List<NpcWorldMap.Town> near = NpcWorldMap.Near(t.Region, t.Town, 4);
            bool came = true;
            if (near.Count > 0)
            {
                Calm(p);
                NpcSkills.Learn(p, l, "Self-defence", "fight", "teaching themself", NpcSkillBook.BasicHow("fight"), 100, false, false, "");
                p.Status = NpcTrips.Visiting;
                p.AwayPlace = near[0].Name;
                l.TripKind = "trade";
                l.TripTown = near[0].Name;
                l.TripRegion = near[0].Region;
                l.TripBackDay = NpcProfileStore.CurrentDay();
                l.TripGoods = 0;
                l.Escort = "";
                NpcTrips.Daily();
                string how = Mem(p, "Robbers set on me on the road to " + near[0].Name) ? "robbers came and were fought off"
                           : Mem(p, "Bandits robbed me on the way to " + near[0].Name) ? "robbed all the same" : "a quiet road";
                came = p.Status == "home" && string.IsNullOrEmpty(l.TripKind);
                home = "a real trip to " + near[0].Name + " came home=" + came + " (" + how + ")";
            }
            Check("robbers on the road are fought off by a trader or guard who can fight", quiet && robbed && fought && tooMany && guarded && came,
                  "no robbers=" + quiet + ", an unskilled trader is robbed=" + robbed + ", " + p.Name + " with Self-defence fought them off=" + fought + ", a bigger band still robs=" + tooMany +
                  ", the guard " + guard.Name + " fought them off=" + guarded + "; " + home);
        }

        // 31. The sick go to the better healer; a healer they trust far more is still preferred.
        static void BetterHealer(NpcProfile patient, NpcProfile h1, NpcProfile h2)
        {
            LifeState l1 = Calm(h1), l2 = Calm(h2);
            Calm(patient);
            // Reason: the fights above made enemies of them; here only trust and skill are weighed.
            foreach (NpcProfile x in new[] { patient, h1, h2 })
                x.Relations.RemoveAll(r => r.EndsWith(": " + patient.Name) || r.EndsWith(": " + h1.Name) || r.EndsWith(": " + h2.Name));
            h1.Occupation = h2.Occupation = "herbalist";
            l1.Skills.RemoveAll(x => x.Domain == "heal");
            l2.Skills.RemoveAll(x => x.Domain == "heal");
            foreach (NpcProfile h in new[] { h1, h2 })
            {
                NpcTiesRich.Set(patient, h, 50, 50, 50, 0, 10, 0, "skill test");
                NpcTiesRich.Set(h, patient, 50, 50, 50, 0, 10, 0, "skill test");
            }
            var three = new List<NpcProfile> { patient, h1, h2 };
            int evenly = 0, master = 0, trusted = 0;
            for (int i = 0; i < 20; i++)
                if (NpcHealerPick.Among(patient, three, new System.Random(i)) == h1)
                    evenly++;
            NpcSkills.Learn(h1, l1, "Herb lore", "heal", "years at it", NpcSkillBook.BasicHow("heal"), 90, false, false, "");
            for (int i = 0; i < 20; i++)
                if (NpcHealerPick.Among(patient, three, new System.Random(i)) == h1)
                    master++;
            NpcTiesRich.Set(patient, h2, 95, 95, 95, 0, 60, 20, "skill test");
            NpcTiesRich.Set(h2, patient, 95, 95, 95, 0, 60, 20, "skill test");
            for (int i = 0; i < 20; i++)
                if (NpcHealerPick.Among(patient, three, new System.Random(i)) == h2)
                    trusted++;
            Check("the sick go to the better healer; one they trust far more is still preferred", evenly > 0 && evenly < 20 && master == 20 && trusted == 20,
                  patient.Name + " between two equal healers: " + h1.Name + " " + evenly + " of 20; with " + h1.Name + " a master: " + master + " of 20; with " + h2.Name +
                  " a close friend: " + h2.Name + " " + trusted + " of 20");
        }
    }
}
