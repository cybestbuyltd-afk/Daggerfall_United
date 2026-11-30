// NPC Minds - F-person-cycle / D18: no-LLM Perceive→Appraise→Choose→Act→Reflect for ordinary offscreen.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcPersonCycle
    {
        /// <summary>One ordinary remote decision this day (AgentTick still handles high-stakes).</summary>
        public static int DayTown(string region, string town)
        {
            List<NpcProfile> folk = NpcProfileStore.AllInTown(region, town);
            if (folk == null || folk.Count < 2)
                return 0;
            NpcProfile actor = null;
            NpcProfile cue = null;
            string perceive = "";
            // Reason: kin-care Need beats personal starve so an open plea is not starved-out by list order.
            for (int i = 0; i < folk.Count && actor == null; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || p.Status == "dead" || p.Occupation == "child")
                    continue;
                if (NpcPlan.Of(p.Key) != null)
                    continue;
                if (!NpcNeeds.Has(p) || p.NeedCause == null || !p.NeedCause.StartsWith(NpcPersonKin.CausePrefix))
                    continue;
                actor = p;
                perceive = "kin_need";
                string hk = p.NeedCause.Substring(NpcPersonKin.CausePrefix.Length);
                for (int j = 0; j < folk.Count; j++)
                    if (folk[j] != null && folk[j].Key == hk)
                    {
                        cue = folk[j];
                        break;
                    }
            }
            for (int i = 0; i < folk.Count && actor == null; i++)
            {
                NpcProfile p = folk[i];
                if (p == null || p.Status == "dead" || p.Occupation == "child")
                    continue;
                if (NpcPlan.Of(p.Key) != null)
                    continue;
                if (NpcSimStore.Life(p).Hunger >= 85)
                {
                    actor = p;
                    perceive = "starve";
                }
            }
            if (actor == null)
            {
                for (int i = 0; i < folk.Count; i++)
                {
                    NpcProfile hurt = folk[i];
                    if (hurt == null || !NpcPersonKin.IsDistressed(hurt))
                        continue;
                    for (int j = 0; j < folk.Count; j++)
                    {
                        NpcProfile kin = folk[j];
                        if (kin == null || kin == hurt || !NpcFamily.IsKin(kin, hurt))
                            continue;
                        if (NpcPlan.Of(kin.Key) != null)
                            continue;
                        actor = kin;
                        cue = hurt;
                        perceive = "kin_seen";
                        break;
                    }
                    if (actor != null)
                        break;
                }
            }
            if (actor == null)
                return 0;
            return Run(actor, cue, perceive);
        }

        /// <summary>Perceive→Appraise→Choose→Act→Reflect; returns 1 when a deed landed.</summary>
        public static int Run(NpcProfile actor, NpcProfile cue, string perceive)
        {
            if (actor == null || string.IsNullOrEmpty(perceive))
                return 0;
            NpcSelfImage.Ensure(actor);
            string stance = NpcSelfImage.ChooseKinStance(actor);
            bool care = cue != null && NpcTiesRich.WouldCare(actor, cue);
            // Appraise + Choose (no LLM).
            string act = "reflect";
            if (perceive == "starve")
                act = "seek_food";
            else if (perceive == "kin_need" || perceive == "kin_seen")
            {
                // Reason: CONNECT §23 — an open help vow about this kin forces a care attempt.
                if (cue != null && NpcVow.HasOpenAbout(actor, cue, "help"))
                    act = "ask_help";
                // Reason: Fix.md growth — a prior successful tend habit steers care over private watch.
                else if (NpcHabits.HasCycleWin(actor, "tend injured"))
                    act = "ask_help";
                // Reason: D18 Relationships — heavy obligation overrides Private keep_watch.
                else if (cue != null && NpcTiesRich.DutyBound(actor, cue))
                    act = "ask_help";
                // Reason: D18 Relationships — deep respect forces a care attempt under Private.
                else if (cue != null && NpcTiesRich.RespectBound(actor, cue))
                    act = "ask_help";
                // Reason: D18 Relationships — close family bond forces care under Private.
                else if (cue != null && NpcTiesRich.FamBound(actor, cue))
                    act = "ask_help";
                // Reason: D18 Relationships — high trust forces a care attempt under Private.
                else if (cue != null && NpcTiesRich.TrustBound(actor, cue))
                    act = "ask_help";
                // Reason: D18 Relationships — strong affinity forces care under Private.
                else if (cue != null && NpcTiesRich.AffBound(actor, cue))
                    act = "ask_help";
                // Reason: D18 Relationships — high fear blocks open care even when SelfImage would ask.
                else if (cue != null && NpcTiesRich.FearBound(actor, cue))
                    act = "keep_watch";
                else if (stance == "keep_private" || (cue != null && !care && stance != "ask_help"))
                    act = "keep_watch";
                else if (stance == "ask_help")
                    act = "ask_help";
                else
                    act = "seek_advice";
            }
            // Act
            LifeState l = NpcSimStore.Life(actor);
            if (act == "seek_food")
            {
                // Reason: CONNECT — seeking food must change Hunger via owned goods, market, or personal Food.
                TownSim ts = NpcSimStore.Town(actor.Region, actor.Town);
                bool ate = NpcItemUse.EatGoods(actor) ||
                           (ts != null && NpcEconomy.Eat(actor, l, ts, true));
                if (!ate && l.Food > 0)
                {
                    l.Food--;
                    l.Hunger = Mathf.Max(0, l.Hunger - 40);
                    ate = true;
                }
                    if (ate)
                {
                    act = "found_food";
                    l.Doing = "ate after seeking food";
                    l.Why = "person cycle hunger";
                    NpcFeelings.Feel(actor, 8, -3, -2, -8, 0, "found something to eat");
                    // Reason: CONNECT §31 — foraging/market seek teaches bounded Skill.
                    if (actor.Skill < 50)
                        actor.Skill++;
                    NpcSelfImage.FromDeed(actor, "found_food");
                    NpcMemory.Note(actor, "I found food when I was hungry.", "cycle", 85, "", actor.Town);
                }
                else
                {
                    l.Doing = "seeking food";
                    l.Why = "hungry — person cycle";
                    NpcFeelings.Feel(actor, 0, 5, 10, 5, 0, "going hungry");
                }
            }
            else if (act == "ask_help")
            {
                // Reason: CONNECT §20 — tend wounds with a potion, or share a meal when kin is hungry.
                if (cue != null)
                {
                    LifeState home = NpcSimStore.Life(actor);
                    LifeState hurtL = NpcSimStore.Life(cue);
                    if (cue.Status == "injured" && NpcInventory.Count(actor, "potion") > 0)
                    {
                        // Reason: carer administers their potion — patient Goods full must not block tend.
                        if (cue.Goods == null) cue.Goods = new List<string>();
                        while (cue.Goods.Count >= NpcInventory.MaxUnits)
                            cue.Goods.RemoveAt(0);
                        if (NpcInventory.Take(actor, "potion", 1) > 0)
                        {
                            NpcInventory.Add(cue, "potion", 1);
                            if (NpcItemUse.Medicate(cue))
                            {
                                act = "tended_kin";
                                l.Doing = "tending injured kin";
                                l.Why = "person cycle care";
                                NpcFeelings.Feel(actor, 12, -2, -2, -6, 0, "tended my kin");
                                NpcFeelings.Feel(cue, 18, -8, -8, -12, 0, actor.Name + " tended my wounds");
                                // Reason: real care must deepen Ties — affinity/trust/fam/oblig from the deed.
                                NpcTiesRich.Shift(actor, cue, 5, 5, 0, 0, 3, 2, "tended kin");
                                // Reason: T5.01 — gratitude toward helper outruns the carer's mild goodwill.
                                NpcTiesRich.Shift(cue, actor, 8, 10, 12, 0, 4, 8, "tended my wounds");
                                // Reason: T5.01 / Bonds feed — real care also lands a friend Relations row for dialogue.
                                // Reason: F-family-friend — SoftBond sees any friend row, not RelationTo first.
                                if (!NpcClose.Friend(cue, actor))
                                    NpcProfileStore.SetRelation(cue, "friend", actor.Name);
                                // Reason: CONNECT §31 — learning from doing; tend teaches bounded Skill.
                                if (actor.Skill < 60)
                                    actor.Skill++;
                                NpcMemory.Note(actor, "I tended " + cue.Name + "'s wounds.", "cycle", 85, "", actor.Town);
                                if (NpcNeeds.Has(actor) && actor.NeedKind == "care")
                                    NpcNeeds.Clear(actor);
                                NpcSelfImage.FromDeed(actor, "tended_kin");
                                NpcVow.Keep(actor, cue, "help");
                                // Reason: CONNECT §245 — real care revises the mistaken "beyond help" belief.
                                SocietyDrama.SetBelief(actor, "beyond_help", cue.Name, 0);
                                SocietyDrama.SetBelief(actor, "can_recover", cue.Name, 70, "cycle");
                                // Reason: CONNECT growth — a real tend becomes a reusable care habit.
                                // Reason: defer habit disk write — DayTown/chord may tend many folk; SaveIfDirty later.
                                NpcHabits.FromCycle(actor, "kin injured", "tend injured kin", true, true);
                                NpcMemory.Note(actor, "I chose to tended_kin (" + perceive + ").", "cycle", 80, "", actor.Town);
                                NpcProfileStore.MarkDirty();
                                NpcSimStore.MarkDirty();
                                return 1;
                            }
                            NpcInventory.Add(actor, "potion", 1);
                            NpcInventory.Take(cue, "potion", 1);
                        }
                    }
                    if (home.Food > 0 && hurtL.Hunger >= 70)
                    {
                        home.Food--;
                        hurtL.Hunger = Mathf.Max(0, hurtL.Hunger - 40);
                        act = "shared_food";
                        l.Doing = "sharing food with kin";
                        l.Why = "person cycle care";
                        NpcFeelings.Feel(actor, 10, -2, -2, -4, 0, "fed my kin");
                        NpcFeelings.Feel(cue, 15, -5, -5, -10, 0, actor.Name + " shared food with me");
                        // Reason: feeding kin is care — deepen Ties the same way tend does.
                        NpcTiesRich.Shift(actor, cue, 4, 4, 0, 0, 2, 2, "shared food");
                        // Reason: T5.01 — fed kin's gratitude (respect/trust) toward the feeder.
                        NpcTiesRich.Shift(cue, actor, 6, 8, 10, 0, 3, 6, "fed me");
                        // Reason: F-family-friend — SoftBond sees any friend row, not RelationTo first.
                        if (!NpcClose.Friend(cue, actor))
                            NpcProfileStore.SetRelation(cue, "friend", actor.Name);
                        NpcMemory.Note(actor, "I shared food with " + cue.Name + ".", "cycle", 85, "", actor.Town);
                        if (NpcNeeds.Has(actor) && actor.NeedKind == "care")
                            NpcNeeds.Clear(actor);
                        NpcSelfImage.FromDeed(actor, "shared_food");
                        NpcVow.Keep(actor, cue, "help");
                        NpcHabits.FromCycle(actor, "kin hungry", "share food with kin", true, true);
                        NpcMemory.Note(actor, "I chose to shared_food (" + perceive + ").", "cycle", 80, "", actor.Town);
                        NpcProfileStore.MarkDirty();
                        NpcSimStore.MarkDirty();
                        return 1;
                    }
                }
                l.Doing = "asking help for kin";
                l.Why = "person cycle " + stance;
                if (!NpcNeeds.Has(actor) && cue != null)
                {
                    NpcNeeds.Set(actor, "care", "",
                        "My kin " + cue.Name + " is badly hurt and cannot manage alone.");
                    NpcQuestClaim.Bind(actor, NpcPersonKin.CausePrefix + cue.Key);
                }
                // Reason: CONNECT §23 — ask_help is a vow to help kin, kept when tend/share lands.
                if (cue != null)
                    NpcVow.Make(actor, "help " + cue.Name + " who is in trouble", cue, 3);
                NpcFeelings.Feel(actor, 0, 4, 4, 8, 0, "seeking help for kin");
            }
            else if (act == "seek_advice")
            {
                // Reason: CONNECT — seeking advice must name a real townsfolk and leave memory, not hollow Doing.
                NpcProfile counsel = null;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(actor.Region, actor.Town);
                if (folk != null)
                {
                    for (int i = 0; i < folk.Count; i++)
                    {
                        NpcProfile c = folk[i];
                        if (c == null || c == actor || c == cue || c.Status == "dead" || c.Occupation == "child")
                            continue;
                        if (!SocietySim.CanAct(c))
                            continue;
                        counsel = c;
                        break;
                    }
                }
                if (counsel != null)
                {
                    act = "got_advice";
                    string about = cue != null ? cue.Name : "my kin";
                    l.Doing = "seeking advice about kin from " + counsel.Name;
                    l.Why = "person cycle " + stance;
                    NpcMemory.Note(actor, "I asked " + counsel.Name + " what to do about " + about + ".",
                        "cycle", 85, "", actor.Town);
                    NpcMemory.Note(counsel, actor.Name + " asked me for advice about " + about + ".",
                        "cycle", 80, "", counsel.Town);
                    // Reason: asking counsel raises respect/trust toward the adviser from a real talk.
                    NpcTiesRich.Shift(actor, counsel, 3, 4, 5, 0, 4, 0, "got advice");
                    // Reason: CONNECT §31 — learn from mentors; advice bumps Skill once when low.
                    if (actor.Skill < 55)
                        actor.Skill++;
                    NpcSelfImage.FromDeed(actor, "got_advice");
                    NpcFeelings.Feel(actor, 4, -2, -2, -4, 0, "counsel about kin");
                    if (l.Lessons == null) l.Lessons = new List<string>();
                    string lesson = NpcWorldStore.Today() + "|Asked " + counsel.Name + " about kin trouble.";
                    if (!l.Lessons.Exists(x => x != null && x.IndexOf("|Asked " + counsel.Name) >= 0))
                        l.Lessons.Add(lesson);
                }
                else
                {
                    l.Doing = "seeking advice about kin";
                    l.Why = "person cycle " + stance;
                    NpcFeelings.Feel(actor, 0, 2, 4, 6, 0, "weighing kin trouble");
                }
            }
            else
            {
                // Reason: CONNECT — private watch must mark Caution + memory, not hollow Doing alone.
                act = "kept_watch";
                string about = cue != null ? cue.Name : "my kin";
                l.Doing = "watching over " + about + " privately";
                l.Why = "person cycle " + stance;
                int c0 = l.Caution;
                if (l.Caution < 90)
                    l.Caution = Mathf.Min(100, l.Caution + 8);
                NpcMemory.Note(actor, "I kept watch over " + about + " without asking others.",
                    "cycle", 85, "", actor.Town);
                NpcFeelings.Feel(actor, 0, 2, 6, 4, 0, "keeping kin trouble private");
                if (l.Lessons == null) l.Lessons = new List<string>();
                string lesson = NpcWorldStore.Today() + "|Kept private watch over kin.";
                if (!l.Lessons.Exists(x => x != null && x.IndexOf("|Kept private watch") >= 0))
                    l.Lessons.Add(lesson);
                if (l.Caution <= c0)
                    l.Caution = Mathf.Min(100, c0 + 1);
                NpcSelfImage.FromDeed(actor, "kept_watch");
            }
            // Reflect
            NpcMemory.Note(actor, "I chose to " + act + " (" + perceive + ").", "cycle", 80, "", actor.Town);
            NpcProfileStore.MarkDirty();
            NpcSimStore.MarkDirty();
            return 1;
        }
    }
}
