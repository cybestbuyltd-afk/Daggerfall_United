// NPC Minds - fire response (T5.13): when fire hits a home, neighbours fight it with work and water;
// damage is real (goods, home project, injuries); after it, the town repairs with timber/coin.
using System.Collections.Generic;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcFire
    {
        const int StartSev = 70, HelpNeed = 3, RepairCost = 40;

        /// <summary>Fire just began: victim loses goods; home project scorched; neighbours hear the cry.</summary>
        public static void OnStart(TownState t, TownSim ts, Crisis c, NpcProfile victim, List<NpcProfile> folk, int day)
        {
            if (t == null || c == null || victim == null)
                return;
            c.Severity = StartSev;
            c.VictimKey = victim.Key ?? "";
            c.Fought = 0;
            if (victim.Goods != null)
                victim.Goods.Clear();
            victim.Gold = Mathf.Max(0, victim.Gold / 2);
            Project home = HomeOf(ts, victim);
            if (home != null && home.Status == "done")
            {
                home.Status = "stalled";
                home.Progress = Mathf.Max(20, home.Progress / 2);
                home.Funds = 0;
                NpcWorldStore.AddEvent(t, victim.Name + "'s " + home.Name + " was scorched by the fire.");
            }
            // Reason: a dry well makes fire worse - maintenance state matters here.
            if (NpcMaintain.Condition(ts, NpcMaintain.Well) < 30)
                c.Severity = Mathf.Min(100, c.Severity + 15);
            if (folk != null)
                foreach (NpcProfile p in folk)
                    if (p != null && p != victim && SocietySim.CanAct(p))
                        NpcProfileStore.AddMemory(p, "Fire! " + victim.Name + "'s home is burning - we must help.");
            NpcHandover.Dbg("H221", "fire start", "{\"victim\":" + NpcHandover.Q(victim.Name) +
                ",\"sev\":" + c.Severity + ",\"well\":" + NpcMaintain.Condition(ts, NpcMaintain.Well) + "}");
        }

        /// <summary>Each day of the fire: residents fight it; some may be hurt; severity falls or spreads.</summary>
        public static void Day(TownState t, TownSim ts, Crisis c, List<NpcProfile> folk, int day, System.Random rng)
        {
            if (t == null || c == null || c.Kind != NpcCrisis.Fire || c.Over || folk == null)
                return;
            if (c.Severity <= 0)
            {
                Quench(t, ts, c, folk, day);
                return;
            }
            int helpers = 0;
            // Reason: F-fire-helper — foreach took list order; Rank prefers Courage/Loyalty/Empathy (+Close).
            List<NpcProfile> ranked = NpcFireHelperPick.Rank(folk, c);
            for (int i = 0; i < ranked.Count; i++)
            {
                NpcProfile p = ranked[i];
                LifeState l = NpcSimStore.Life(p);
                // Reason: brave, loyal or close folk run toward the flames; the cautious hang back.
                int chance = 25 + NpcFireHelperPick.Score(p, c);
                if (rng == null || rng.Next(100) >= chance)
                    continue;
                helpers++;
                c.Fought++;
                c.Severity = Mathf.Max(0, c.Severity - (8 + l.Xp / 10));
                NpcEconomy.Doing(l, "fighting the fire", "at " + (c.Victim.Length > 0 ? c.Victim + "'s home" : "the blaze"));
                NpcProfileStore.AddMemory(p, "I helped fight the fire at " + c.Victim + "'s home.");
                NpcFeelings.Feel(p, 5, 0, 5, 0, 0, "we fought the fire together");
                if (rng.Next(100) < 12)
                {
                    NpcAilment.Strike(p, day, "injury", 1);
                    NpcProfileStore.AddMemory(p, "I was hurt fighting the fire.");
                    NpcHandover.Dbg("H221", "fire injury", "{\"who\":" + NpcHandover.Q(p.Name) + "}");
                }
                if (helpers >= 6 || c.Severity <= 0)
                    break;
            }
            // Reason: a working well lets bucket lines cut the blaze faster.
            if (NpcMaintain.Condition(ts, NpcMaintain.Well) >= 50 && helpers > 0)
                c.Severity = Mathf.Max(0, c.Severity - 5 * helpers / 2);
            if (helpers > 0)
                NpcWorldStore.AddEvent(t, helpers + " townsfolk fought the fire" +
                    (c.Severity <= 0 ? " and put it out." : " (blaze " + c.Severity + ")."));
            NpcHandover.Dbg("H221", "fire day", "{\"helpers\":" + helpers + ",\"sev\":" + c.Severity +
                ",\"fought\":" + c.Fought + "}");
            if (c.Severity <= 0)
                Quench(t, ts, c, folk, day);
            else if (rng != null && rng.Next(100) < 20)
            {
                // Reason: unchecked fire can scorch a nearby service (gate/road), feeding T5.12 repairs.
                string hit = rng.Next(2) == 0 ? NpcMaintain.Gate : NpcMaintain.Road;
                int cond = NpcMaintain.Condition(ts, hit);
                if (cond > 20)
                {
                    // Soft damage via petition-style boost inverse: reopen as lower by rewriting through Boost negative
                    DamageService(ts, hit, 10 + rng.Next(10));
                    NpcWorldStore.AddEvent(t, "The fire scorched " + hit + " near the blaze.");
                }
            }
        }

        /// <summary>Blaze out: victim can rebuild; town may fund repair from purse and timber.</summary>
        public static void Quench(TownState t, TownSim ts, Crisis c, List<NpcProfile> folk, int day)
        {
            if (c == null || c.Over)
                return;
            c.Severity = 0;
            c.Over = true;
            NpcProfile victim = NpcProfileStore.FindByKey(c.VictimKey) ??
                                (folk != null ? folk.Find(p => p != null && p.Name == c.Victim) : null);
            string text;
            if (c.Fought >= HelpNeed)
            {
                text = "The townsfolk put out the fire at " + c.Victim + "'s home" +
                       (victim != null ? " - " + c.Fought + " people fought the flames" : "") + ".";
                if (victim != null)
                {
                    victim.Status = "home";
                    victim.StatusUntilDay = -1;
                    victim.AwayPlace = "";
                    NpcFeelings.Feel(victim, 20, 0, -15, -10, 0, "neighbours saved what they could");
                    NpcProfileStore.AddMemory(victim, "My neighbours fought the fire. I still have a chance to rebuild.");
                    StartRebuild(t, ts, victim, day);
                }
            }
            else
            {
                text = "The fire at " + c.Victim + "'s home burned out - little was saved.";
                if (victim != null)
                {
                    NpcProfileStore.AddMemory(victim, "The fire took almost everything. I must rebuild alone.");
                    StartRebuild(t, ts, victim, day);
                }
            }
            NpcWorldStore.Record(t, text);
            NpcSimStore.Remember(ts, "defence", text);
            NpcHandover.Dbg("H221", "fire quenched", "{\"victim\":" + NpcHandover.Q(c.Victim) +
                ",\"fought\":" + c.Fought + ",\"helped\":" + NpcHandover.B(c.Fought >= HelpNeed) + "}");
        }

        /// <summary>Force a fire, helpers, quench and rebuild for verification (T5.13).</summary>
        public static string TestFire(TownState t, TownSim ts, List<NpcProfile> folk, int day)
        {
            if (t == null || ts == null || folk == null || folk.Count < 3)
                return "need town folk";
            NpcCrisis.EndInTown(t.Region, t.Town);
            NpcProfile victim = folk.Find(p => p != null && SocietySim.CanAct(p) && !p.Protected);
            if (victim == null)
                return "no victim";
            foreach (NpcProfile p in folk)
                if (p != null && SocietySim.CanAct(p))
                {
                    LifeState l = NpcSimStore.Life(p);
                    l.Courage = Mathf.Max(l.Courage, 60);
                    l.Loyalty = Mathf.Max(l.Loyalty, 50);
                }
            ts.Timber = Mathf.Max(ts.Timber, 25);
            ts.Purse = Mathf.Max(ts.Purse, 100);
            NpcMaintain.EnsurePublic(ts);
            var c = new Crisis
            {
                Region = t.Region, Town = t.Town, Kind = NpcCrisis.Fire, StartDay = day, EndDay = day + 4,
                Victim = victim.Name, VictimKey = victim.Key, Severity = StartSev,
            };
            NpcWorldStore.World.Crises.Add(c);
            OnStart(t, ts, c, victim, folk, day);
            var rng = new System.Random(7);
            for (int i = 0; i < 5 && !c.Over; i++)
                Day(t, ts, c, folk, day, rng);
            if (!c.Over)
                Quench(t, ts, c, folk, day);
            Project rebuild = ts.Projects.Find(x => x != null && x.OwnerKey == victim.Key &&
                (x.Status == "building" || x.Status == "stalled") && x.Name.IndexOf("rebuild") >= 0);
            NpcSimStore.MarkDirty();
            return "fought=" + c.Fought + " over=" + c.Over + " sev=" + c.Severity +
                   " rebuild=" + (rebuild != null) + " victim=" + victim.Name;
        }

        static void StartRebuild(TownState t, TownSim ts, NpcProfile victim, int day)
        {
            if (ts == null || victim == null)
                return;
            Project home = HomeOf(ts, victim);
            if (home != null && (home.Status == "stalled" || home.Status == "done"))
            {
                int fund = Mathf.Min(RepairCost, ts.Purse / 2);
                if (fund > 0)
                {
                    ts.Purse -= fund;
                    home.Funds += fund;
                }
                int wood = Mathf.Min(5, ts.Timber);
                ts.Timber -= wood;
                home.Status = "building";
                home.Progress = Mathf.Max(home.Progress, 30 + wood * 5);
                home.Name = home.Name.IndexOf("rebuild") >= 0 ? home.Name : "rebuild of " + home.Name;
                NpcWorldStore.AddEvent(t, "Work began to rebuild " + victim.Name + "'s home after the fire.");
                NpcHandover.Dbg("H221", "fire rebuild", "{\"who\":" + NpcHandover.Q(victim.Name) +
                    ",\"fund\":" + fund + ",\"timber\":" + wood + "}");
                return;
            }
            int cost = RepairCost;
            int fromPurse = Mathf.Min(cost / 2, ts.Purse);
            ts.Purse -= fromPurse;
            int wood2 = Mathf.Min(4, ts.Timber);
            ts.Timber -= wood2;
            var pr = new Project
            {
                Id = NpcSimStore.NextId(), Kind = "house", OwnerKey = victim.Key, OwnerName = victim.Name,
                Name = "rebuild of " + victim.Name.Split(' ')[0] + "'s home",
                Funds = fromPurse + wood2 * 3, Cost = cost, StartDay = day, Status = "building", Progress = 20 + wood2 * 5,
            };
            ts.Projects.Add(pr);
            NpcWorldStore.AddEvent(t, "The town set aside coin and timber to rebuild " + victim.Name + "'s home.");
            NpcHandover.Dbg("H221", "fire rebuild", "{\"who\":" + NpcHandover.Q(victim.Name) +
                ",\"fund\":" + fromPurse + ",\"timber\":" + wood2 + "}");
        }

        static Project HomeOf(TownSim ts, NpcProfile victim)
        {
            if (ts == null || ts.Projects == null || victim == null)
                return null;
            return ts.Projects.Find(x => x != null && x.OwnerKey == victim.Key &&
                (x.Kind == "house" || x.Kind == NpcPublicWorks.TownHouse));
        }

        /// <summary>True when p is spouse/kin/SoftBond of the fire victim (Day + Rank tip).</summary>
        public static bool Close(NpcProfile p, string victimName)
        {
            if (p == null || string.IsNullOrEmpty(victimName))
                return false;
            if (p.Spouse == victimName)
                return true;
            NpcProfile v = NpcProfileStore.FindByName(p.Region, p.Town, victimName);
            if (v != null && NpcFamily.IsKin(p, v))
                return true;
            // Reason: F-fire-close — RelationTo first friend/sweet missed later close rows.
            return NpcClose.SoftBondName(p, victimName);
        }

        static void DamageService(TownSim ts, string kind, int lose)
        {
            int c = NpcMaintain.Condition(ts, kind);
            // Reason: reuse Maintain setter via Boost negative - call public Condition then Force through OnPetition style.
            NpcMaintain.ForceCondition(ts, kind, Mathf.Max(0, c - lose));
        }
    }
}
