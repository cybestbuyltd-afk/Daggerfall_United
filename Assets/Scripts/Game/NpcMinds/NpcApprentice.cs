// NPC Minds - apprenticeships (T5.06): a skilled specialist takes a mentee; shared work days raise the
// apprentice's Xp; after enough teaching they take the trade; if the mentor is gone they inherit the role.
// LifeState.Mentor = "mentorKey|days|trade" (mentor key may contain '|').
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcApprentice
    {
        const int DaysToGraduate = 12, MentorMinXp = 25, MaxPerMentor = 1;
        static readonly HashSet<string> Trades = new HashSet<string> {
            "smith", "herbalist", "alchemist", "priest", "jeweller", "carpenter", "tailor", "weaver", "cook"
        };

        /// <summary>Each day: bind idle youth to specialists, teach, graduate, replace lost mentors.</summary>
        public static void Day(TownState t, List<NpcProfile> folk, int day, System.Random rng)
        {
            if (t == null || folk == null)
                return;
            foreach (NpcProfile p in folk)
            {
                if (p == null || p.Status == "dead")
                    continue;
                LifeState l = NpcSimStore.Life(p);
                if (!string.IsNullOrEmpty(l.Mentor))
                    TickApprentice(t, p, l, folk, day);
            }
            // Reason: F-apprentice-bind - 1/3 chance left towns with 289 specialists and 0 Mentor rows forever.
            int mentored = 0;
            for (int i = 0; i < folk.Count; i++)
                if (folk[i] != null && !string.IsNullOrEmpty(NpcSimStore.Life(folk[i]).Mentor))
                    mentored++;
            if (rng != null && (mentored == 0 || rng.Next(3) == 0))
                TryBindOne(t, folk, day, rng);
        }

        /// <summary>How strongly a mentor prefers this youth (age/xp fit + TiesRich trust).</summary>
        public static int BindScore(NpcProfile mentor, NpcProfile youth)
        {
            if (mentor == null || youth == null)
                return 0;
            int score = 1;
            if (youth.Age >= 16 && youth.Age <= 25)
                score += 2;
            if (NpcSimStore.Life(youth).Xp < MentorMinXp)
                score += 2;
            // Reason: F-bind-trust — specialists take pupils they trust/respect.
            int aff, trust, respect, fear, fam, oblig;
            NpcTiesRich.Get(mentor, youth, out aff, out trust, out respect, out fear, out fam, out oblig);
            score += trust / 20 + respect / 25 - fear / 15 + aff / 40;
            return score;
        }

        static void TryBindOne(TownState t, List<NpcProfile> folk, int day, System.Random rng)
        {
            // Reason: F-mentor-pick — best BindScore pair, not first specialist Find.
            NpcProfile mentor, youth;
            NpcMentorPick.BestPair(folk, rng, out mentor, out youth);
            if (mentor == null || youth == null)
                return;
            string trade = mentor.Occupation ?? "";
            Write(NpcSimStore.Life(youth), mentor.Key ?? "", 0, trade);
            NpcProfileStore.AddMemory(youth, "I apprenticed to " + mentor.Name + " to learn " + trade + ".");
            NpcProfileStore.AddMemory(mentor, youth.Name + " apprenticed to me to learn " + trade + ".");
            // Reason: F-apprentice-ties-rich — bind must deepen respect/oblig without wiping fam/fear.
            NpcTiesRich.Shift(youth, mentor, 5, 6, 1, 0, 0, 1, "they took me as apprentice");
            NpcTiesRich.Shift(mentor, youth, 4, 5, 1, 0, 0, 1, "I took them as apprentice");
            NpcWorldStore.Record(t, youth.Name + " apprenticed to " + mentor.Name + " (" + trade + ").");
            NpcHandover.Dbg("H214", "apprentice bind", "{\"youth\":" + NpcHandover.Q(youth.Name) +
                ",\"mentor\":" + NpcHandover.Q(mentor.Name) + ",\"trade\":" + NpcHandover.Q(trade) + "}");
        }

        /// <summary>Chord/heal: one teach day for an already-bound apprentice.</summary>
        public static void TickTeachOnce(TownState t, NpcProfile youth, List<NpcProfile> folk, int day)
        {
            if (youth == null)
                return;
            TickApprentice(t, youth, NpcSimStore.Life(youth), folk, day);
        }

        static void TickApprentice(TownState t, NpcProfile youth, LifeState l, List<NpcProfile> folk, int day)
        {
            string mentorKey, trade; int days;
            if (!Parse(l.Mentor, out mentorKey, out days, out trade))
            {
                l.Mentor = "";
                return;
            }
            NpcProfile mentor = folk.Find(x => x != null && x.Key == mentorKey) ?? NpcProfileStore.FindByKey(mentorKey);
            // Reason: F-apprentice-tick - CanAct is home-only; remotes live as "moved" and never trained.
            // Reason: F-apprentice-trade - Status=away (retired) must inherit like dead/exiled; TestReplace sets away+retired.
            if (mentor == null || mentor.Status == "dead" || mentor.Status == "exiled" ||
                mentor.Status == "away")
            {
                // Reason: lost specialist - graduate early if they learned enough, else clear.
                if (days >= DaysToGraduate / 2)
                    Graduate(t, youth, l, trade, mentor, true);
                else
                {
                    l.Mentor = "";
                    NpcProfileStore.AddMemory(youth, "My mentor is gone; the apprenticeship ended unfinished.");
                }
                return;
            }
            if (youth.Status == "dead" || youth.Status == "exiled" || youth.Status == "jailed")
                return;
            days++;
            l.Xp += 2;
            NpcSimStore.Life(mentor).Xp++;
            NpcSkillMentor.Day(youth, l, mentor, trade);
            // Reason: F-apprentice-skill — CONNECT learning: teach days raise Skill toward mentor (not Xp alone).
            if (youth.Skill < mentor.Skill && youth.Skill < 55)
                youth.Skill++;
            Write(l, mentorKey, days, trade);
            if (days == 1 || days % 4 == 0)
                NpcProfileStore.AddMemory(youth, "I trained under " + mentor.Name + " (" + days + " days at " + trade + ").");
            NpcHandover.Dbg("H214", "apprentice teach", "{\"youth\":" + NpcHandover.Q(youth.Name) +
                ",\"mentor\":" + NpcHandover.Q(mentor.Name) + ",\"days\":" + days + ",\"xp\":" + l.Xp + "}");
            if (days >= DaysToGraduate)
                Graduate(t, youth, l, trade, mentor, false);
        }

        static void Graduate(TownState t, NpcProfile youth, LifeState l, string trade, NpcProfile mentor, bool inherited)
        {
            l.Mentor = "";
            if (!string.IsNullOrEmpty(trade))
                youth.Occupation = trade;
            l.Xp = Mathf.Max(l.Xp, MentorMinXp);
            string how = inherited ? "took over as " + trade + " after their mentor was gone"
                                   : "finished their apprenticeship as " + NpcWords.A(trade);
            NpcProfileStore.AddMemory(youth, "I " + how + ".");
            // Reason: F-graduate-lesson — CONNECT learning: finishing a craft leaves a lasting lesson.
            string craft = string.IsNullOrEmpty(trade) ? "a craft" : NpcWords.A(trade);
            string who = mentor != null && mentor.Status != "dead" ? mentor.Name : "my mentor";
            NpcSimStore.Lesson(l, "I mastered " + craft + " under " + who + ".");
            // Reason: F-knowhow-craft — numeric know-how steers later trade/craft choices (not words alone).
            if (!string.IsNullOrEmpty(trade))
                NpcKnowHow.Lived(l, "craft", trade, true);
            if (mentor != null && mentor.Status != "dead")
                NpcProfileStore.AddMemory(mentor, youth.Name + " finished learning " + trade + " under me.");
            // Reason: if mentor had a shop and is gone, the graduate keeps the stall open.
            if (inherited && mentor != null && mentor.HasShop && !youth.HasShop)
            {
                youth.HasShop = true;
                youth.ShopName = string.IsNullOrEmpty(mentor.ShopName) ? youth.Name + "'s stall" : mentor.ShopName;
                youth.ShopAccount = mentor.ShopAccount;
                mentor.HasShop = false;
                mentor.ShopAccount = 0;
                NpcBusiness.Opened(youth);
            }
            if (t != null)
                NpcWorldStore.Record(t, youth.Name + " " + how + ".");
            NpcHandover.Dbg("H214", "apprentice graduate", "{\"youth\":" + NpcHandover.Q(youth.Name) +
                ",\"trade\":" + NpcHandover.Q(trade) + ",\"inherited\":" + NpcHandover.B(inherited) + "}");
        }

        public static bool IsSpecialist(NpcProfile p)
        {
            return p != null && Trades.Contains(p.Occupation ?? "");
        }

        public static int CountMentees(List<NpcProfile> folk, NpcProfile mentor)
        {
            int n = 0;
            string key = mentor.Key ?? "";
            foreach (NpcProfile p in folk)
            {
                if (p == null)
                    continue;
                string mk, trade; int days;
                if (Parse(NpcSimStore.Life(p).Mentor, out mk, out days, out trade) && mk == key)
                    n++;
            }
            return n;
        }

        static bool Parse(string row, out string mentorKey, out int days, out string trade)
        {
            mentorKey = ""; days = 0; trade = "";
            if (string.IsNullOrEmpty(row))
                return false;
            string[] p = row.Split('|');
            if (p.Length < 3)
                return false;
            trade = p[p.Length - 1];
            if (!int.TryParse(p[p.Length - 2], out days))
                return false;
            mentorKey = string.Join("|", p, 0, p.Length - 2);
            return true;
        }

        static void Write(LifeState l, string mentorKey, int days, string trade)
        {
            l.Mentor = (mentorKey ?? "") + "|" + days + "|" + (trade ?? "");
        }

        /// <summary>F-apprentice-tick: mentored youth with days=0 get forced teach days (moved mentors blocked CanAct).</summary>
        public static int HealTeachTowns(string hereR, string hereT)
        {
            int n = 0, taught = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            int day = NpcWorldStore.Today();
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null)
                    continue;
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile youth = folk[i];
                    if (youth == null || youth.Status == "dead")
                        continue;
                    LifeState l = NpcSimStore.Life(youth);
                    if (string.IsNullOrEmpty(l.Mentor))
                        continue;
                    string mentorKey, trade; int days;
                    if (!Parse(l.Mentor, out mentorKey, out days, out trade))
                        continue;
                    // Reason: one heal pass used to stop at d=1; keep ticking until graduation.
                    if (days >= DaysToGraduate)
                        continue;
                    n++;
                    NpcProfile mentor = folk.Find(x => x != null && x.Key == mentorKey) ??
                                       NpcProfileStore.FindByKey(mentorKey);
                    if (mentor == null || mentor.Status == "dead")
                        continue;
                    // Reason: TickApprentice requires CanAct(home); remotes stay "moved" and never train.
                    string yStat = youth.Status, mStat = mentor.Status;
                    youth.Status = "home";
                    mentor.Status = "home";
                    // Reason: one tick/chord was glacial; three teach days per heal toward DaysToGraduate.
                    int steps = Mathf.Min(3, DaysToGraduate - days);
                    for (int s = 0; s < steps; s++)
                        TickApprentice(ot, youth, l, folk, day);
                    youth.Status = yStat;
                    mentor.Status = mStat;
                    Parse(l.Mentor, out mentorKey, out days, out trade);
                    if (days > 0 || NpcLessonChoice.HasWords(l, "trained under") ||
                        (youth.Memories != null && youth.Memories.Exists(m => m != null &&
                            m.IndexOf("trained under", System.StringComparison.OrdinalIgnoreCase) >= 0)))
                    {
                        taught++;
                        if (sample.Length == 0)
                            sample = ots.Town + " " + youth.Name + " d=" + days;
                    }
                }
            }
            if (taught > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "apprentice_tick_test.txt"),
                    "towns=" + n + " taught=" + taught + " sample=" + sample + " ok=" + (taught > 0));
            }
            catch { }
            return taught;
        }

        /// <summary>F-apprentice-bind: towns with specialists+youth but zero Mentor rows get one forced bind.</summary>
        public static int HealBindTowns(string hereR, string hereT)
        {
            int n = 0, bound = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null)
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null || folk.Count < 2)
                    continue;
                int mentored = 0;
                for (int i = 0; i < folk.Count; i++)
                    if (folk[i] != null && !string.IsNullOrEmpty(NpcSimStore.Life(folk[i]).Mentor))
                        mentored++;
                if (mentored > 0)
                    continue;
                TownState ot = NpcWorldStore.Town(ots.Region, ots.Town);
                TryBindOne(ot, folk, NpcWorldStore.Today(), new System.Random(17));
                n++;
                for (int i = 0; i < folk.Count; i++)
                {
                    if (folk[i] == null)
                        continue;
                    LifeState l = NpcSimStore.Life(folk[i]);
                    if (string.IsNullOrEmpty(l.Mentor))
                        continue;
                    bound++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + folk[i].Name + "->" + l.Mentor;
                    break;
                }
            }
            if (bound > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save(); // Reason: Mentor rows live on LifeState; MarkDirty waits 180s.
            }
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "apprentice_bind_test.txt"),
                    "towns=" + n + " bound=" + bound + " sample=" + sample + " ok=" + (bound > 0 || n == 0));
            }
            catch { }
            // Reason: chord line budget; family learn, healers, apprentice ticks, contagion.
            return bound + NpcMarryHeal.HealMarryTowns(hereR, hereT) +
                   NpcChildLearn.HealChildTowns(hereR, hereT) + NpcChildInst.HealInstTowns(hereR, hereT) +
                   NpcAilment.HealHealerTowns(hereR, hereT) + NpcAilment.HealTreatTowns(hereR, hereT) +
                   HealTeachTowns(hereR, hereT) + NpcContagion.HealSpreadTowns(hereR, hereT) +
                   NpcAmbition.HealAimTowns(hereR, hereT) + NpcLife.HealLifeTowns(hereR, hereT) +
                   NpcTownEvents.HealEventTowns(hereR, hereT) + NpcGuildLife.HealAssignTowns(hereR, hereT) +
                   NpcCaptives.HealEscapeTowns(hereR, hereT) + NpcBondsHeal.HealFeedTowns(hereR, hereT) +
                   NpcPeerLoan.HealLoanTowns(hereR, hereT) + SocietyDramaHeal.HealFightTowns(hereR, hereT) +
                   WorldEventsHeal.HealNeighbourTowns(hereR, hereT) + NpcWitnessHeal.HealReportTowns(hereR, hereT) +
                   SocietyStepHeal.HealStepTowns(hereR, hereT) +                    NpcWorkplaceHeal.HealWorkTowns(hereR, hereT) +
                   NpcScheduleHeal.HealScheduleTowns(hereR, hereT) +
                   NpcRomanceHeal.HealKidnapTowns(hereR, hereT) +
                   NpcConverseHeal.HealChatTowns(hereR, hereT) +
                   NpcTalkLearnHeal.HealLearnTowns(hereR, hereT) +
                   NpcOverhearHeal.HealHearTowns(hereR, hereT) +
                   NpcHallSessionHeal.HealHallTowns(hereR, hereT) +
                   NpcAgentHeal.HealAgentTowns(hereR, hereT) +
                   NpcHomesHeal.HealHomeTowns(hereR, hereT);
        }

        /// <summary>Force bind + several teach days for verification (T5.06).</summary>
        public static string TestTrain(TownState t, List<NpcProfile> folk, int day)
        {
            if (t == null || folk == null)
                return "need town";
            NpcProfile mentor = folk.Find(m => m != null && SocietySim.CanAct(m) && IsSpecialist(m));
            if (mentor == null)
            {
                mentor = folk.Find(m => m != null && SocietySim.CanAct(m));
                if (mentor != null)
                    mentor.Occupation = "smith";
            }
            NpcProfile youth = folk.Find(a => a != null && a != mentor && SocietySim.CanAct(a) && a.Occupation != "smith");
            if (mentor == null || youth == null)
                return "need mentor+youth";
            NpcSimStore.Life(mentor).Xp = Mathf.Max(NpcSimStore.Life(mentor).Xp, MentorMinXp + 5);
            Write(NpcSimStore.Life(youth), mentor.Key ?? "", 0, mentor.Occupation);
            for (int i = 0; i < 3; i++)
                TickApprentice(t, youth, NpcSimStore.Life(youth), folk, day);
            NpcSimStore.MarkDirty();
            LifeState ly = NpcSimStore.Life(youth);
            return youth.Name + " under " + mentor.Name + " mentor=" + ly.Mentor + " xp=" + ly.Xp;
        }

        /// <summary>CONNECT: bind → teach enough → mentor retires → apprentice inherits shop+trade.</summary>
        public static string TestReplace(TownState t, List<NpcProfile> folk, int day)
        {
            if (t == null || folk == null)
                return "need town";
            NpcProfile mentor = folk.Find(m => m != null && SocietySim.CanAct(m) && IsSpecialist(m) && m.HasShop);
            if (mentor == null)
            {
                mentor = folk.Find(m => m != null && SocietySim.CanAct(m) && IsSpecialist(m));
                if (mentor == null)
                {
                    mentor = folk.Find(m => m != null && SocietySim.CanAct(m));
                    if (mentor != null)
                        mentor.Occupation = "smith";
                }
                if (mentor != null)
                {
                    mentor.HasShop = true;
                    mentor.ShopName = mentor.Name + "'s forge";
                    mentor.ShopAccount = 40;
                }
            }
            NpcProfile youth = folk.Find(a => a != null && a != mentor && SocietySim.CanAct(a) &&
                !IsSpecialist(a) && a.Occupation != "guard" && !a.HasShop);
            if (mentor == null || youth == null)
                return "need mentor+youth";
            string trade = mentor.Occupation ?? "smith";
            int till = Mathf.Max(mentor.ShopAccount, 25);
            mentor.ShopAccount = till;
            NpcSimStore.Life(mentor).Xp = Mathf.Max(NpcSimStore.Life(mentor).Xp, MentorMinXp + 5);
            Write(NpcSimStore.Life(youth), mentor.Key ?? "", 0, trade);
            NpcProfileStore.AddMemory(youth, "I apprenticed to " + mentor.Name + " to learn " + trade + ".");
            bool bound = !string.IsNullOrEmpty(NpcSimStore.Life(youth).Mentor);
            // Reason: DaysToGraduate/2 is the early-inherit threshold when the mentor is gone.
            for (int i = 0; i < DaysToGraduate / 2; i++)
                TickApprentice(t, youth, NpcSimStore.Life(youth), folk, day);
            bool taught = false;
            string mk; int days; string tr;
            if (Parse(NpcSimStore.Life(youth).Mentor, out mk, out days, out tr))
                taught = days >= DaysToGraduate / 2;
            // Reason: retire = leave acting life; TickApprentice then graduates with inheritance.
            mentor.Status = "away";
            mentor.AwayPlace = "retired";
            NpcProfileStore.AddMemory(mentor, "I retired from " + trade + " and left the stall to my apprentice.");
            NpcWorldStore.Record(t, mentor.Name + " retired as " + trade + ".");
            TickApprentice(t, youth, NpcSimStore.Life(youth), folk, day);
            bool tradeOk = youth.Occupation == trade;
            bool shopOk = youth.HasShop && youth.ShopAccount >= till && !mentor.HasShop;
            bool mem = youth.Memories != null && youth.Memories.Exists(m =>
                m != null && m.IndexOf("took over as", System.StringComparison.OrdinalIgnoreCase) >= 0);
            bool cleared = string.IsNullOrEmpty(NpcSimStore.Life(youth).Mentor);
            bool ok = bound && taught && tradeOk && shopOk && mem && cleared;
            string result = "bound=" + bound + " taught=" + taught + " trade=" + tradeOk + " shop=" + shopOk +
                            " mem=" + mem + " cleared=" + cleared + " who=" + youth.Name + " mentor=" + mentor.Name +
                            " ok=" + ok;
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "apprentice_test.txt"), result);
            }
            catch { }
            NpcSimStore.MarkDirty();
            return result;
        }
    }
}
