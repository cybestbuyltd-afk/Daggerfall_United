// NPC Minds - skill checks, part 7: classes at the guild hall (L14), the player's council record (L15).
// Run inside NpcChordSandbox.
using System;
using System.Collections.Generic;

namespace NpcMinds
{
    public static partial class NpcSkillTest
    {
        // 43. The record that stands for the player on the council rolls is no townsperson: the town lists leave it
        // out, and a life an old save made up for it is stripped - what the player did at the hall stays.
        static void StandIn(TownState t, TownSim ts, NpcProfile friend)
        {
            string key = NpcPlayerCouncil.PlayerKey(t.Region, t.Town);
            NpcProfile p = NpcPlayerCouncil.AsProfile(t, ts);
            LifeState l = NpcSimStore.Life(p);
            string before = NpcPlayerStandIn.Lived(p);
            bool hidden = !NpcProfileStore.AllInTown(t.Region, t.Town).Contains(p) && !NpcProfileStore.InTown(t.Region, t.Town, "", 100000).Contains(p) &&
                          NpcProfileStore.FindByName(t.Region, t.Town, p.Name) != p && NpcProfileStore.FindByKey(key) == p;
            // As an old save had it
            const string life = "I gave up my dream to earn a place in a guild. It was never meant to be.", hall = "I put before the council: a lamp for the market square.";
            p.Personality = "melancholy dreamer";
            p.Goal = "earn a place in a guild";
            p.Secret = "hides a relic in their cellar";
            p.HomeKey = 66056;
            p.HomeName = "Somebody's house";
            p.WorkPlace = "the road near " + t.Town;
            p.Story = "I met the stranger again.";
            p.Chat.Add("Player: how are you ?");
            p.TimesMet = 1;
            p.Gold = 4988;
            p.Memories.Add(life);
            p.Memories.Add(hall);
            l.Mentor = friend.Key + "|3|alchemist";
            l.Doing = "looking for work worth a sword";
            l.Activity = "work";
            l.DriveAim = "earn a name as a trusted watchman";
            NpcSkills.Learn(p, l, "Alchemy", "craft", "training under " + friend.Name, NpcSkillBook.BasicHow("craft"), 30, false, false, "");
            l.Lessons.Add("499|office|platform|pave dirt roads");
            l.Lessons.Add("499|work|it pays to rise early");
            friend.Relations.Add("friend: " + p.Name);
            string made = NpcPlayerStandIn.Lived(p);
            int put = NpcPlayerStandIn.AfterLoad();
            string after = NpcPlayerStandIn.Lived(p);
            bool clean = after.Length == 0 && string.IsNullOrEmpty(p.Personality) && p.HomeKey == 0 && p.Gold == 0 && p.Chat.Count == 0 && l.Mentor == "" &&
                         NpcSkills.Of(l).Count == 0 && !p.Memories.Contains(life) && p.Memories.Contains(hall) &&
                         l.Lessons.Contains("499|office|platform|pave dirt roads") && !l.Lessons.Contains("499|work|it pays to rise early") &&
                         !friend.Relations.Contains("friend: " + p.Name);
            // A day of the town's learning leaves it alone, and no class counts it as a pupil
            l.LearnUrge = 100;
            int wish = NpcSkillHall.Wish(p, friend, NpcSkills.Trade(friend, NpcSimStore.Life(friend)), ts, NpcProfileStore.AllInTown(t.Region, t.Town));
            ts.SkillDay = -1;
            NpcSkillUrge.Day(t, NpcProfileStore.AllInTown(t.Region, t.Town), NpcWorldStore.Today(), new System.Random(11));
            bool alone = wish == 0 && NpcSkills.Of(l).Count == 0 && l.LearnUrge == 100 && NpcPlayerStandIn.Lived(p).Length == 0;
            p.Memories.Remove(hall);
            l.LearnUrge = 0;
            Check("the player's council record is no townsperson, and a life made up for it is stripped", hidden && made.Length > 0 && put > 0 && clean && alone,
                  "the record of " + p.Name + " is on no town list and found by its key=" + hidden + " (before the check it held: " + (before.Length == 0 ? "nothing made up" : before) +
                  "); given what an old save had - " + made + " - the load sweep put " + put + " things right, left: " + (after.Length == 0 ? "nothing made up" : after) +
                  "; the proposal at the hall is still remembered, the candidacy's platform kept, the made-up friend untied=" + clean +
                  "; a day of the town's learning and a class leave it alone=" + alone);
        }

        // 44. A seated player: nothing is done in their name. No conduct is rolled for them (nothing skimmed, nobody
        // "caught"), and a matter they cast no vote on is decided without them.
        static void SeatTruth(TownState t, TownSim ts, NpcProfile other)
        {
            string key = NpcPlayerCouncil.PlayerKey(t.Region, t.Town);
            NpcProfile p = NpcPlayerCouncil.AsProfile(t, ts);
            LifeState l = NpcSimStore.Life(p);
            if (ts.Council == null) ts.Council = new List<string>();
            if (ts.Motions == null) ts.Motions = new List<CouncilMotion>();
            var council = new List<string>(ts.Council);
            int honesty = l.Honesty, generosity = l.Generosity, purse = ts.Purse, attend = ts.PlayerAttendDay, gold = p.Gold, today = NpcWorldStore.Today();
            var mine = new List<CouncilMotion>();
            try
            {
                // Reason: as unlucky a roll as an old save could hold - by the traits alone this councillor is corrupt.
                l.Honesty = 10;
                l.Generosity = 10;
                string conduct = NpcOfficial.Conduct(p);
                ts.Council.Clear();
                ts.Council.Add(key);
                ts.Purse = 500;
                var paid = new CouncilMotion { Id = NpcSimStore.NextId(), Kind = "works", Text = "check: pay for a well", Cost = 200, Day = today, Status = "passed", ByKey = other.Key, ByName = other.Name };
                int mem0 = p.Memories.Count;
                for (int i = 0; i < 20; i++)
                    NpcOfficial.AfterSpend(t, ts, paid, true);
                bool clean = conduct == NpcOfficial.Honest && ts.Purse == 500 && p.Gold == gold && p.Memories.Count == mem0 &&
                             !t.Journal.Exists(j => j.Contains(p.Name + " was caught taking"));
                // Attending, but no vote cast: the matter is decided by the others
                ts.Council.Add(other.Key);
                ts.PlayerAttendDay = today;
                var quiet = new CouncilMotion { Id = NpcSimStore.NextId(), Kind = "citizen", Text = "check: a matter the player cast no vote on", Day = today, Status = "open", ByKey = other.Key, ByName = other.Name };
                var voted = new CouncilMotion { Id = NpcSimStore.NextId(), Kind = "citizen", Text = "check: a matter the player voted against", Day = today, Status = "open", ByKey = other.Key, ByName = other.Name };
                mine.Add(quiet);
                mine.Add(voted);
                ts.Motions.AddRange(mine);
                NpcCouncil.RuleNow(t, ts, quiet, new System.Random(3));
                string cast = NpcPlayerSeat.CastVote(t, ts, voted.Id, false);
                NpcCouncil.RuleNow(t, ts, voted, new System.Random(3));
                bool abstains = quiet.Yes + quiet.No == 1 && cast == "nay" && voted.Yes + voted.No == 2 && voted.No >= 1;
                // Reason: an old save held "The council agreed: seat-test absent rule" and two more matters of checks that ran
                // on the real town - in the journal, the history, the hall's notices, the rolls and the record's memory.
                int left = NpcPlayerStandIn.TestLines();
                Check("nothing is done in a seated player's name: no rolled conduct, no rolled vote", clean && abstains && left == 0,
                      "with traits that would make a townsperson a corrupt councillor the player's record counts as " + conduct + "; after 20 paid council decisions the purse is untouched (" +
                      ts.Purse + " of 500), nothing was taken or remembered in their name=" + clean + "; attending without a vote the matter was decided " + quiet.Yes + " to " + quiet.No +
                      " by the other councillor alone, with the player's nay it stood " + voted.Yes + " to " + voted.No + "=" + abstains +
                      "; lines of the old council checks left in journals, news, histories, hall notices, council rolls and the record: " + left);
            }
            finally
            {
                l.Honesty = honesty;
                l.Generosity = generosity;
                ts.Purse = purse;
                ts.PlayerAttendDay = attend;
                p.Gold = gold;
                ts.Council.Clear();
                ts.Council.AddRange(council);
                ts.Motions.RemoveAll(m => mine.Contains(m));
            }
        }

        // 42. Where a guild hall stands, whoever wants to learn comes to the class of the hand most people want; the
        // town pays the teacher; nobody is taught past the teacher, a child not past their years; no hall, no class.
        static void HallClasses(TownState t, TownSim ts, List<NpcProfile> free)
        {
            NpcProfile master = Pick(free, 0);
            List<NpcProfile> others = free.FindAll(x => x != master && NpcTiesRich.BallotLean(x, master) >= NpcSkillHall.MinLean);
            if (others.Count < 2)
            {
                Say("check 'classes at the guild hall': NOT RUN - fewer than two people here who would sit in " + master.Name + "'s class");
                return;
            }
            NpcProfile a = others[0], kid = others[1];
            LifeState ml = NpcSimStore.Life(master), al = NpcSimStore.Life(a), kl = NpcSimStore.Life(kid);
            var keptM = new List<LearnedSkill>(NpcSkills.Of(ml));
            var keptA = new List<LearnedSkill>(NpcSkills.Of(al));
            var keptK = new List<LearnedSkill>(NpcSkills.Of(kl));
            string job = kid.Occupation, want = al.WantSkill;
            int age = kid.Age, purse = ts.Purse, gold = master.Gold, goldA = a.Gold, gen = ml.Generosity, urge = al.LearnUrge, held = ts.ClassesHeld;
            List<HallClass> classes = ts.Classes;
            List<Project> halls = ts.Projects.FindAll(x => x.Kind == NpcWorksPick.Guildhall && x.Status == "done");
            Project raised = null;
            const string way = "Read the colour of the iron, and strike while it holds its heat.";
            int today = NpcWorldStore.Today(), classDay = today - today % NpcSkillHall.Every;
            try
            {
                var room = new List<NpcProfile> { master, a, kid };
                ml.Skills.Clear();
                al.Skills.Clear();
                kl.Skills.Clear();
                LearnedSkill smith = NpcSkills.Learn(master, ml, "Smithing", "craft", "years at the trade", way, 70, false, false, "");
                kid.Occupation = "child";
                kid.Age = 10;
                // Reason: with coin for tools there is no need that calls for a craft - only the wish to learn counts.
                a.Gold = 100;
                al.WantSkill = "";
                ts.Classes = new List<HallClass>();
                // Who comes
                al.LearnUrge = 0;
                int idle = NpcSkillHall.Wish(a, master, smith, ts, room);
                al.LearnUrge = 80;
                int keen = NpcSkillHall.Wish(a, master, smith, ts, room);
                al.LearnUrge = 0;
                al.WantSkill = "Smithing";
                int set = NpcSkillHall.Wish(a, master, smith, ts, room);
                al.WantSkill = "";
                al.LearnUrge = 80;
                NpcSkills.Learn(a, al, "Smithing", "craft", "their work", NpcSkillBook.BasicHow("craft"), 65, false, false, "");
                int close = NpcSkillHall.Wish(a, master, smith, ts, room);
                al.Skills.Clear();
                int child = NpcSkillHall.Wish(kid, master, smith, ts, room);
                kid.Age = 4;
                int small = NpcSkillHall.Wish(kid, master, smith, ts, room);
                kid.Age = 10;
                bool comes = idle == 0 && keen > 0 && set > keen && close == 0 && child > 0 && small == 0;
                // No hall, no class; and not on a day between
                foreach (Project h in halls)
                    h.Status = "building";
                ts.Purse = 50;
                NpcSkillHall.Day(t, ts, classDay);
                bool noHall = ts.Classes.Count == 0;
                foreach (Project h in halls)
                    h.Status = "done";
                if (halls.Count == 0)
                {
                    raised = new Project { Id = NpcSimStore.NextId(), Kind = NpcWorksPick.Guildhall, Status = "done", Name = "check guild hall", Cost = 190, Funds = 190, Progress = 100 };
                    ts.Projects.Add(raised);
                }
                NpcSkillHall.Day(t, ts, classDay + 1);
                bool between = ts.Classes.Count == 0;
                // The class: both come, both learn, the town pays three gold and one for each pupil
                int gold0 = master.Gold;
                HallClass c = NpcSkillHall.Hold(t, ts, room, classDay);
                LearnedSkill got = NpcSkills.Find(al, "Smithing"), kids = NpcSkills.Find(kl, "Smithing"), teaching = NpcSkills.Find(ml, "Teaching");
                bool first = c != null && c.Skill == "Smithing" && c.Master == master.Name && c.Pupils.Count == 2 && c.Paid == 5 && ts.Purse == 45 && master.Gold == gold0 + 5 &&
                             got != null && got.From == "taught by " + master.Name + " at the guild hall" && got.How == way && got.Level > 0 && al.LearnUrge == 30 &&
                             kids != null && teaching != null && teaching.Uses == 1 && ts.ClassesHeld == held + 1 && t.Journal.Exists(j => j.EndsWith(NpcSkillHall.Line(c))) &&
                             Mem(a, "I went to " + master.Name + "'s class at the guild hall and began to learn Smithing.") && Mem(master, "I held a class in Smithing at the guild hall.");
                string line = c == null ? "" : NpcSkillHall.Line(c);
                int gotLevel = got == null ? -1 : got.Level;
                // Never past the teacher: ten levels behind they still come, nearer they stay away
                bool behind = false, caught = false, turn = false;
                if (got != null)
                {
                    got.Xp = NpcSkillBook.XpFor(60);
                    got.Level = got.Peak = 60;
                    al.LearnUrge = 80;
                    // Reason: the child is left out here - at 60 the pupil could hold a class for the child themself.
                    HallClass again = NpcSkillHall.Hold(t, ts, new List<NpcProfile> { master, a }, classDay);
                    behind = again != null && again.Master == master.Name && again.Pupils.Contains(a.Name) && got.Level >= 60 && got.Level <= 69;
                    // Taking turns: the teacher of the last class steps back when another can teach and has a pupil.
                    HallClass theirs = NpcSkillHall.Hold(t, ts, room, classDay);
                    turn = theirs != null && theirs.Master == a.Name && theirs.Pupils.Count == 1 && theirs.Pupils[0] == kid.Name;
                    got.Xp = NpcSkillBook.XpFor(61);
                    got.Level = got.Peak = 61;
                    al.LearnUrge = 80;
                    caught = NpcSkillHall.Wish(a, master, smith, ts, room) == 0;
                }
                // A child takes in what their years allow, then the classes end for want of pupils
                ts.Purse = 500;
                int more = 0;
                while (more < 40 && NpcSkillHall.Hold(t, ts, room, classDay) != null)
                    more++;
                bool capped = kids != null && kids.Level == NpcSkillChild.Cap(kid) && more > 0 && more < 40 && ts.Classes.Count <= NpcSkillHall.Keep;
                int kidLevel = kids == null ? -1 : kids.Level;
                // An empty purse: only a generous hand still teaches
                al.Skills.Clear();
                al.LearnUrge = 80;
                ts.Purse = 0;
                ml.Generosity = 0;
                int goldB = master.Gold;
                bool refused = NpcSkillHall.Hold(t, ts, room, classDay) == null && NpcSkills.Find(al, "Smithing") == null;
                ml.Generosity = 80;
                HallClass gift = NpcSkillHall.Hold(t, ts, room, classDay);
                bool unpaid = refused && gift != null && gift.Paid == 0 && ts.Purse == 0 && master.Gold == goldB && NpcSkillHall.Line(gift).EndsWith("Nothing was paid: the town's purse was empty.");
                // The journal's council page and what a person says when asked who could teach
                JEntry e = new JEntry();
                NpcSkillHall.Page(e, ts);
                JSection sec = e.Sections.Find(x => x.Title == "Classes at the guild hall");
                bool page = sec != null && sec.Lines.Count > 0 && sec.Lines[0].Label == "Smithing" && sec.Lines[0].Text.StartsWith(master.Name + " taught " + a.Name + ", ") &&
                            sec.Lines[0].Text.EndsWith("Unpaid.");
                bool said = NpcSkillAsk.Truth(a, "Who is the best smith here?").Contains("the last class was " + master.Name + "'s in Smithing");
                // The real daily call with the whole town: one class on a class day, not a second one
                ts.Classes = new List<HallClass>();
                ts.Purse = 50;
                al.Skills.Clear();
                al.LearnUrge = 80;
                NpcSkillHall.Day(t, ts, classDay);
                int one = ts.Classes.Count;
                string real = one > 0 ? NpcSkillHall.Line(ts.Classes[0]) : "no class";
                NpcSkillHall.Day(t, ts, classDay);
                bool daily = one == 1 && ts.Classes.Count == 1;
                Check("classes at the guild hall: whoever wants to learn comes, the town pays, nobody is taught past the teacher",
                      comes && noHall && between && first && behind && turn && caught && capped && unpaid && page && said && daily,
                      "who comes to " + master.Name + "'s Smithing (70): no wish to learn " + idle + ", a wish " + keen + ", set on it " + set + ", already at 65 " + close +
                      ", a child of ten " + child + ", of four " + small + "; without a hall no class=" + noHall + ", none on a day between=" + between + "; the class: \"" + line +
                      "\" - " + a.Name + " left with Smithing " + gotLevel + " in the teacher's way=" + first + "; at 60 they still come and stay behind the teacher=" + behind +
                      ", then they hold the next class themself for the child (teachers take turns)=" + turn + ", at 61 they stay away=" + caught + "; the child stopped at " + kidLevel + " (the most at ten) after " + more + " more classes=" + capped +
                      "; with an empty purse a tight-fisted teacher holds none and a generous one teaches for nothing=" + unpaid + "; the council page lists it=" + page +
                      ", asked who could teach people speak of it=" + said + "; the town's own class day: \"" + real + "\", held once=" + daily);
            }
            finally
            {
                ml.Skills.Clear();
                ml.Skills.AddRange(keptM);
                al.Skills.Clear();
                al.Skills.AddRange(keptA);
                kl.Skills.Clear();
                kl.Skills.AddRange(keptK);
                kid.Occupation = job;
                kid.Age = age;
                ts.Purse = purse;
                master.Gold = gold;
                a.Gold = goldA;
                ml.Generosity = gen;
                al.LearnUrge = urge;
                al.WantSkill = want;
                ts.Classes = classes;
                ts.ClassesHeld = held;
                foreach (Project h in halls)
                    h.Status = "done";
                if (raised != null)
                    ts.Projects.Remove(raised);
            }
        }
    }
}
