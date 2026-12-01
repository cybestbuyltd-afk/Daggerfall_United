// NPC Minds - towns live on while the player is away. Once a game day, every town where the player knows people works,
// eats, trades, builds, votes, keeps its feasts, sends and receives travellers and sees its adventurers, prisoners
// and wounded come back when their days are up - summed up a day at a time (the
// town the player stands in is lived hour by hour by NpcDayLife instead). Bounded: a few towns per day, at most a week
// caught up each; remainder is queued and never silently skipped (T8.02).
using System.Collections.Generic;
using System.IO;
using DaggerfallWorkshop.Game;
using UnityEngine;
using System;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using FullSerializer;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static class NpcWorldSim
    {
        // Reason: T8.07 - defaults; live caps come from NpcLimits (config).
        const int MaxTowns = 12, MaxCatchUp = 7;
        static int TownCap { get { return NpcLimits.OffscreenTowns > 0 ? NpcLimits.OffscreenTowns : MaxTowns; } }
        static int CatchCap { get { return NpcLimits.CatchUpDays > 0 ? NpcLimits.CatchUpDays : MaxCatchUp; } }

        /// <summary>
        /// Reason: T2.08 - offscreen towns must run the same society day core as the player town (status release,
        /// needs, children aging/births), not a thinner crisis/economy stub.
        /// </summary>
        public static void SocietyDay(TownState t, List<NpcProfile> folk, int day, System.Random rng, EventBudget budget)
        {
            if (t == null || folk == null)
                return;
            foreach (NpcProfile p in folk.ToArray())
            {
                string was = p.Status;
                SocietySim.EndTerm(p, t, folk, day, rng, budget);
                if (p.Status != was)
                    NpcHandover.Dbg("H180", "remote term ended", "{\"town\":" + NpcHandover.Q(t.Town) + ",\"day\":" + day + ",\"npc\":" + NpcHandover.Q(p.Name) + ",\"was\":" + NpcHandover.Q(was) + ",\"now\":" + NpcHandover.Q(p.Status) + "}");
            }
            // Reason: F-homes-soft - no BuildingDirectory offscreen; SoftMark blank HomeKey adults.
            NpcHomes.SoftMark(folk);
            // Reason: F-news-heed - regional "stranger warned" news must change behaviour offscreen too.
            TownTalkNews.HeedDay(t, folk, day);
            // Reason: F-sleep-remote - homeless remotes never picked inn/rough (DayLife only).
            TownSim tsSleep = NpcSimStore.Town(t.Region, t.Town);
            foreach (NpcProfile hp in folk)
            {
                if (hp == null || !NpcHomes.IsHomeless(hp))
                    continue;
                LifeState hl = NpcSimStore.Life(hp);
                string bed = NpcHomes.SleepWhere(hp, hl, tsSleep);
                if (hl.Home == "rough")
                    hl.Energy = Mathf.Min(hl.Energy, 55);
                else if (hl.Home == "inn")
                    hl.Energy = Mathf.Max(hl.Energy, 70);
                if (!string.IsNullOrEmpty(bed))
                    NpcEconomy.Doing(hl, bed, "homeless overnight");
            }
            // Reason: F-water/energy/hunger - body hours lived only in DayLife.
            NpcWater.Day(folk, tsSleep);
            NpcDayLife.DayEnergy(folk);
            NpcDayLife.DayHunger(folk);
            // Reason: F-work-remote - workplaces never settled offscreen.
            int workB, workO, workM;
            NpcWorkplace.Settle(t, folk, out workB, out workO, out workM);
            // Reason: F-schedule-remote - daily Activity/Place stamp lived only in SocietySim.
            NpcSchedule.StampNow(folk);
            // Reason: F-converse-remote - autonomous chats lived only in player-town hourly life.
            TownSim tsChat = NpcSimStore.Town(t.Region, t.Town);
            int hour = NpcRoutine.Hour();
            // Reason: F-hearlearn-remote - DayLife overhears each hour; batch Converse then one Overhear
            // left listeners on chats that had already Ended, so no |talk|learn| from eavesdropping.
            for (int h = 0; h < 6; h++)
            {
                NpcConverse.TickHour(t, tsChat, folk, (hour + h * 3) % 24);
                NpcOverhear.Tick(t, tsChat, folk, rng);
            }
            // Reason: F-hall-remote - council sitting/petitions lived only in player-town DayLife.
            int[] sitHrs = { 8, 10, 12, 14, 16 };
            for (int si = 0; si < sitHrs.Length; si++)
                NpcHallSession.TickTown(t, tsChat, folk, sitHrs[si]);
            // Reason: F-step-remote - craft/stall/expedition lived only in SocietySim.StepResident.
            foreach (NpcProfile p in folk)
                SocietySim.StepResident(p, t, folk, day, rng, budget);
            NpcCrisis.Day(t, folk, day, rng);
            // Reason: F-neighbour-remote - pair/solo neighbour life lived only in SocietySim.
            WorldEvents.Neighbours(t, folk, rng, budget);
            // Reason: F-drama-remote - fights/theft/witch trials lived only in SocietySim.
            SocietyDrama.Day(t, folk, day, rng, budget);
            // Reason: F-witness-remote - open crime witnesses only reported in SocietySim.
            NpcWitness.Day(t, folk, day, rng);
            // Reason: F-romance-remote - bonded partner kidnaps lived only in SocietySim.
            NpcRomance.Day(t, folk, day, rng);
            // Reason: F-captives-remote - long-held kidnappings only escaped in SocietySim.
            NpcCaptives.Day(t, folk, day, rng);
            NpcAilment.Day(t, folk, day, rng);
            // Reason: F-contagion-remote - illness spread lived only in SocietySim; remotes never infected kin.
            NpcContagion.Day(t, folk, day, rng);
            NpcNeeds.Day(t, folk, day, rng);
            // Reason: F-craft-remote - remotes had done guildhalls but never enrolled or drilled (SocietySim-only).
            TownSim ts = NpcSimStore.Town(t.Region, t.Town);
            NpcGuildLife.EnrollHall(ts, folk);
            // Reason: F-guild-task-remote - guild assignments/GoAlone lived only in SocietySim.
            NpcGuildLife.Day(t, folk, day, rng);
            NpcGuildTrain.Day(t, folk, day, rng);
            NpcCraftBook.Day(t, folk, day, rng); NpcSkillUrge.Day(t, folk, day, rng);
            NpcApprentice.Day(t, folk, day, rng);
            NpcEconomy.Day(t, folk, day, rng);
            NpcBonds.Day(t, folk, day, rng, budget);
            // Reason: F-spouse-remote - Courtship lived only in SocietySim; remotes never married.
            SocietySim.CourtDay(t, folk, rng, budget);
            NpcFamilyLife.Day(t, folk, day, rng);
            // Reason: births, birthdays and coming of age were player-town only; children froze while away.
            NpcFamily.Day(t, folk, day, rng, budget);
            // Reason: F-child-remote - kin/temple lessons were SocietySim-only; remotes never taught children.
            NpcChildLearn.Day(t, folk, day, rng);
            NpcChildInst.Day(t, folk, day, rng);
            NpcFeelings.Day(t, folk, day, rng, budget);
            // Reason: F-agent-remote - fear/anger/need habit deeds lived only in player-town AgentTick.
            NpcAgentTick.DayTown(t.Region, t.Town);
            // Reason: F-ambition-remote - aim→plan lived only in SocietySim; remotes never started own deeds.
            NpcAmbition.Day(t, folk, day, rng);
            // Reason: F-life-remote - GoalProgress/setbacks lived only in SocietySim; remotes never advanced dreams.
            NpcLife.Day(t, folk, day, rng, budget);
            // Reason: F-events-remote - town happenings + memory fade were SocietySim-only.
            NpcTownEvents.Day(t, folk, day, rng);
            NpcMemoryFade.Day(folk, day);
            NpcHandover.Dbg("H225", "remote society day", "{\"town\":" + NpcHandover.Q(t.Town) + ",\"day\":" + day + ",\"folk\":" + folk.Count + "}");
        }

        /// <summary>Force one remote town through a society day for verification (T6.01).</summary>
        public static string TestRemote(int today)
        {
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            string hereR = gps != null ? gps.CurrentRegionName : "";
            string hereT = gps != null && gps.CurrentLocation.Loaded ? gps.CurrentLocation.Name : "";
            foreach (NpcProfile p in NpcProfileStore.All())
            {
                if (p == null || string.IsNullOrEmpty(p.Town) || (p.Region == hereR && p.Town == hereT))
                    continue;
                var folk = NpcProfileStore.AllInTown(p.Region, p.Town);
                if (folk == null || folk.Count < 2)
                    continue;
                TownState t = NpcWorldStore.Town(p.Region, p.Town);
                TownSim ts = NpcSimStore.Town(t.Region, t.Town);
                if (ts.LastDay >= today)
                    ts.LastDay = today - 1;
                var rng = NpcDeterminism.Seed(today, t.Town);
                NpcWorldStore.SimDay = today;
                try
                {
                    SocietyDay(t, folk, today, rng, new EventBudget(3));
                }
                finally { NpcWorldStore.SimDay = -1; }
                NpcSimStore.MarkDirty();
                return "town=" + t.Town + " folk=" + folk.Count + " purse=" + ts.Purse + " last=" + ts.LastDay;
            }
            return "no remote town known";
        }

        /// <summary>T2.08: one offscreen day releases a term, clears a stale need, ages a child and feeds them.</summary>
        public static string TestOffscreen(int today)
        {
            string result = "offscreen ok=False";
            try
            {
                PlayerGPS gps = GameManager.Instance.PlayerGPS;
                string hereR = gps != null ? gps.CurrentRegionName : "";
                string hereT = gps != null && gps.CurrentLocation.Loaded ? gps.CurrentLocation.Name : "";
                TownState t = null;
                TownSim ts = null;
                List<NpcProfile> folk = null;
                foreach (NpcProfile p in NpcProfileStore.All())
                {
                    if (p == null || string.IsNullOrEmpty(p.Town) || (p.Region == hereR && p.Town == hereT))
                        continue;
                    var list = NpcProfileStore.AllInTown(p.Region, p.Town);
                    if (list == null || list.Count < 3)
                        continue;
                    folk = list;
                    t = NpcWorldStore.Town(p.Region, p.Town);
                    ts = NpcSimStore.Town(t.Region, t.Town);
                    break;
                }
                if (t == null || ts == null || folk == null)
                    result = "offscreen ok=False need remote";
                else
                {
                NpcProfile child = folk.Find(x => x != null && x.Occupation == "child" && x.Status == "home");
                if (child == null)
                {
                    // Reason: many known remote towns have no child yet; mint one so age/feed checks stay real.
                    var target = new NpcTarget
                    {
                        Key = t.Region + "|" + t.Town + "|born|Offscreen Testchild",
                        Name = "Offscreen Testchild", Race = "Breton", Gender = "Female",
                        Role = "Child", Town = t.Town, Region = t.Region, Place = t.Town
                    };
                    child = NpcProfileStore.GetOrCreate(target);
                    child.Occupation = "child";
                    child.Status = "home";
                    child.Protected = true;
                    child.Age = 5;
                    child.AgeDay = today - 360;
                    if (!folk.Contains(child)) folk.Add(child);
                }
                NpcProfile jailed = folk.Find(x => x != null && x != child && x.Status == "home" && x.Occupation != "child" && SocietySim.CanAct(x));
                NpcProfile needy = folk.Find(x => x != null && x != jailed && x != child && x.Status == "home" && x.Occupation != "child");
                if (jailed == null || needy == null)
                    result = "offscreen ok=False need folk town=" + t.Town;
                else
                {
                string jStatus = jailed.Status;
                int jUntil = jailed.StatusUntilDay;
                jailed.Status = "jailed";
                jailed.StatusUntilDay = today;
                string nKind = needy.NeedKind, nFoe = needy.NeedFoe, nText = needy.NeedText, nQuest = needy.NeedQuest;
                int nDay = needy.NeedDay;
                needy.NeedKind = "clear_house";
                needy.NeedFoe = "Giant_rat";
                needy.NeedText = "test rats for offscreen day";
                needy.NeedQuest = "";
                needy.NeedDay = today - 25;
                if (child.Age < 0) child.Age = 5;
                int cAge = child.Age, cAgeDay = child.AgeDay;
                child.AgeDay = today - 360;
                LifeState cl = NpcSimStore.Life(child);
                int hunger0 = cl.Hunger;
                cl.Hunger = 90;
                cl.Food = 2;
                cl.LastHourMinute = today * 1440 - 3000;
                if (ts.LastDay >= today)
                    ts.LastDay = today - 1;
                var rng = NpcDeterminism.Seed(today, t.Town);
                NpcWorldStore.SimDay = today;
                try { SocietyDay(t, folk, today, rng, new EventBudget(5)); }
                finally { NpcWorldStore.SimDay = -1; }
                bool released = jailed.Status == "home";
                bool needOk = !NpcNeeds.Has(needy);
                bool aged = child.Age > cAge;
                bool fed = cl.Hunger < 90;
                bool ok = released && needOk && aged && fed;
                jailed.Status = jStatus;
                jailed.StatusUntilDay = jUntil;
                needy.NeedKind = nKind; needy.NeedFoe = nFoe; needy.NeedText = nText; needy.NeedQuest = nQuest; needy.NeedDay = nDay;
                child.Age = cAge; child.AgeDay = cAgeDay; cl.Hunger = hunger0;
                result = "offscreen released=" + released + " need=" + needOk + " aged=" + aged + " fed=" + fed +
                    " town=" + t.Town + " ok=" + ok;
                }
                }
            }
            catch (System.Exception ex)
            {
                result = "offscreen ok=False err=" + (ex.Message ?? "ex");
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "offscreen_test.txt"), result);
            }
            catch { }
            return result;
        }

        public static void Daily(int today)
        {
            if (!NpcEconomy.On)
                return;
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            string hereRegion = gps != null ? gps.CurrentRegionName : "", hereTown = gps != null && gps.CurrentLocation.Loaded ? gps.CurrentLocation.Name : "";
            var towns = new Dictionary<string, List<NpcProfile>>();
            foreach (NpcProfile p in NpcProfileStore.All())
            {
                if (p.Key.Contains("|past") || string.IsNullOrEmpty(p.Town) || (p.Region == hereRegion && p.Town == hereTown))
                    continue;
                string key = p.Region + "|" + p.Town;
                List<NpcProfile> folk;
                if (!towns.TryGetValue(key, out folk))
                    towns[key] = folk = new List<NpcProfile>();
                folk.Add(p);
            }
            // Reason: Midtown emptied after the fire; stalled rebuilds must still get Maintain/Property days.
            if (NpcSimStore.State != null && NpcSimStore.State.Towns != null)
            {
                foreach (TownSim orphan in NpcSimStore.State.Towns)
                {
                    if (orphan == null || string.IsNullOrEmpty(orphan.Region) || string.IsNullOrEmpty(orphan.Town))
                        continue;
                    if (orphan.Region == hereRegion && orphan.Town == hereTown)
                        continue;
                    string key = orphan.Region + "|" + orphan.Town;
                    if (towns.ContainsKey(key))
                        continue;
                    // Reason: Stokdale Agryn farm stall sat at permit while catch-up only prioritized building/stalled.
                    if (!NeedsCatchUp(orphan, today))
                        continue;
                    towns[key] = NpcProfileStore.AllInTown(orphan.Region, orphan.Town) ?? new List<NpcProfile>();
                }
            }
            WorldState w = NpcWorldStore.World;
            if (w.SimQueue == null)
                w.SimQueue = new List<string>();
            // Reason: T8.02 - towns that waited last day stay at the front of the queue.
            var order = new List<string>();
            foreach (string k in w.SimQueue)
                if (towns.ContainsKey(k) && !order.Contains(k))
                    order.Add(k);
            foreach (string k in towns.Keys)
                if (!order.Contains(k))
                    order.Add(k);
            // Reason: idle works at 0% never invite if the town sits behind the 12-town cap (Tunton/Eastwick).
            var buildingFirst = new List<string>();
            var rest = new List<string>();
            foreach (string k in order)
            {
                string[] parts = k.Split('|');
                TownSim check = parts.Length >= 2 ? NpcSimStore.Town(parts[0], parts[1]) : null;
                if (NeedsCatchUp(check, today))
                    buildingFirst.Add(k);
                else
                    rest.Add(k);
            }
            order.Clear();
            order.AddRange(buildingFirst);
            order.AddRange(rest);
            w.SimQueue.Clear();
            int done = 0, queued = 0, daysDone = 0;
            foreach (string key in order)
            {
                List<NpcProfile> folk = towns[key];
                string[] rk = key.Split('|');
                if (rk.Length < 2)
                    continue;
                TownState t = folk != null && folk.Count > 0
                    ? NpcWorldStore.Town(folk[0].Region, folk[0].Town)
                    : NpcWorldStore.Town(rk[0], rk[1]);
                TownSim ts = NpcSimStore.Town(t.Region, t.Town);
                if (folk == null)
                    folk = new List<NpcProfile>();
                int from = ts.LastDay < 0 ? today : ts.LastDay + 1;
                if (from > today)
                    continue;
                if (done >= TownCap)
                {
                    w.SimQueue.Add(key);
                    queued++;
                    continue;
                }
                // Reason: never jump over days - process at most CatchCap, leave the rest for the next Daily.
                int until = System.Math.Min(today, from + CatchCap - 1);
                var rng = NpcDeterminism.Seed(today, t.Town);
                for (int day = from; day <= until; day++)
                {
                    NpcWorldStore.SimDay = day;
                    try { SocietyDay(t, folk, day, rng, new EventBudget(3)); }
                    finally { NpcWorldStore.SimDay = -1; }
                    daysDone++;
                }
                if (until < today)
                {
                    w.SimQueue.Add(key);
                    queued++;
                }
                done++;
            }
            if (done > 0 || queued > 0)
            {
                NpcProfileStore.MarkDirty(); // Reason: catch-up must not dump Profiles every batch.
                NpcWorldStore.MarkDirty();
                // Reason: Economy/Maintain MarkDirty mid catch-up; without a Sim flush Midtown stalls never stick.
                NpcSimStore.SaveIfDirty();
            }
            NpcHandover.Dbg("H246", "catch-up", "{\"known\":" + towns.Count + ",\"lived\":" + done +
                ",\"queued\":" + queued + ",\"days\":" + daysDone + ",\"day\":" + today + "}");
            NpcHandover.Dbg("H110", "remote towns lived", "{\"known\":" + towns.Count + ",\"lived\":" + done + ",\"day\":" + today + "}");
        }

        /// <summary>T8.02: a long gap is lived in MaxCatchUp batches; leftover stays queued, not skipped.</summary>
        public static string TestCatchUp(int today)
        {
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            string hereR = gps != null ? gps.CurrentRegionName : "";
            string hereT = gps != null && gps.CurrentLocation.Loaded ? gps.CurrentLocation.Name : "";
            TownSim pick = null;
            TownState tPick = null;
            List<NpcProfile> folk = null;
            foreach (NpcProfile p in NpcProfileStore.All())
            {
                if (p == null || string.IsNullOrEmpty(p.Town) || (p.Region == hereR && p.Town == hereT))
                    continue;
                folk = NpcProfileStore.AllInTown(p.Region, p.Town);
                if (folk == null || folk.Count < 2)
                    continue;
                tPick = NpcWorldStore.Town(p.Region, p.Town);
                pick = NpcSimStore.Town(tPick.Region, tPick.Town);
                break;
            }
            if (pick == null || tPick == null)
                return "no remote town";
            int gap = CatchCap + 5;
            pick.LastDay = today - gap;
            WorldState w = NpcWorldStore.World;
            if (w.SimQueue == null) w.SimQueue = new List<string>();
            w.SimQueue.Clear();
            int before = pick.LastDay;
            Daily(today);
            int advanced = pick.LastDay - before;
            bool batched = advanced > 0 && advanced <= CatchCap;
            bool remainder = pick.LastDay < today;
            bool queued = w.SimQueue != null && w.SimQueue.Contains(tPick.Region + "|" + tPick.Town);
            // Second Daily should continue without skipping.
            int mid = pick.LastDay;
            Daily(today);
            bool continued = pick.LastDay > mid || pick.LastDay >= today;
            bool ok = batched && remainder && queued && continued;
            NpcHandover.Dbg("H246", "catch-up test", "{\"batched\":" + NpcHandover.B(batched) +
                ",\"remainder\":" + NpcHandover.B(remainder) + ",\"queued\":" + NpcHandover.B(queued) +
                ",\"continued\":" + NpcHandover.B(continued) + ",\"advanced\":" + advanced +
                ",\"ok\":" + NpcHandover.B(ok) + "}");
            return "batched=" + batched + " remainder=" + remainder + " queued=" + queued +
                   " continued=" + continued + " advanced=" + advanced + " ok=" + ok;
        }

        /// <summary>T8.03: a 30-day gap catches up coherently; a second pass does not duplicate the last day.</summary>
        public static string TestMonth(int today)
        {
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            string hereR = gps != null ? gps.CurrentRegionName : "";
            string hereT = gps != null && gps.CurrentLocation.Loaded ? gps.CurrentLocation.Name : "";
            TownSim pick = null;
            TownState tPick = null;
            List<NpcProfile> folk = null;
            foreach (NpcProfile p in NpcProfileStore.All())
            {
                if (p == null || string.IsNullOrEmpty(p.Town) || (p.Region == hereR && p.Town == hereT))
                    continue;
                folk = NpcProfileStore.AllInTown(p.Region, p.Town);
                if (folk == null || folk.Count < 2)
                    continue;
                tPick = NpcWorldStore.Town(p.Region, p.Town);
                pick = NpcSimStore.Town(tPick.Region, tPick.Town);
                break;
            }
            if (pick == null || tPick == null || folk == null)
                return "no remote town";
            WorldState w = NpcWorldStore.World;
            if (w.SimQueue == null) w.SimQueue = new List<string>();
            w.SimQueue.Clear();
            pick.LastDay = today - 30;
            int folk0 = folk.Count;
            int hist0 = pick.History != null ? pick.History.Count : 0;
            int calls = 0;
            while (pick.LastDay < today && calls < 8)
            {
                Daily(today);
                calls++;
            }
            bool caught = pick.LastDay >= today;
            bool purseOk = pick.Purse >= 0;
            bool folkOk = NpcProfileStore.AllInTown(tPick.Region, tPick.Town).Count >= System.Math.Max(1, folk0 / 2);
            int last = pick.LastDay;
            int hist1 = pick.History != null ? pick.History.Count : 0;
            Daily(today);
            bool noDupDay = pick.LastDay == last;
            // Reason: a second Daily on a fully caught-up town must not rewrite the same LastDay society.
            bool stable = noDupDay && (pick.History == null || pick.History.Count <= hist1 + 2);
            bool ok = caught && purseOk && folkOk && stable && calls >= 4;
            NpcHandover.Dbg("H247", "month jump", "{\"caught\":" + NpcHandover.B(caught) +
                ",\"purseOk\":" + NpcHandover.B(purseOk) + ",\"folkOk\":" + NpcHandover.B(folkOk) +
                ",\"stable\":" + NpcHandover.B(stable) + ",\"calls\":" + calls +
                ",\"hist\":" + hist0 + "->" + hist1 + ",\"ok\":" + NpcHandover.B(ok) + "}");
            string result = "caught=" + caught + " purseOk=" + purseOk + " folkOk=" + folkOk +
                            " stable=" + stable + " calls=" + calls + " ok=" + ok;
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "month_test.txt"), result);
            }
            catch { }
            return result;
        }

        /// <summary>Towns with live builds or overdue SaveFor jump the offscreen queue ahead of idle ones.</summary>
        static bool NeedsCatchUp(TownSim ts, int today)
        {
            if (ts == null)
                return false;
            if (ts.Projects != null && ts.Projects.Exists(x =>
                x != null && ((x.Status == "building" && x.Progress < 100) || x.Status == "stalled" ||
                              x.Status == "permit")))
                return true;
            // Reason: Arkhope/Chesterwich SaveFor stalled behind the 12-town cap when only overdue (>10d) jumped
            // the queue — young saving (Saved=13, age 2) lagged while world ran ahead. Any live saving counts.
            if (ts.Motions != null && ts.Motions.Exists(m =>
                m != null && m.Status == "saving"))
                return true;
            // Reason: Chesterwich guildhall #779 Status=open sat at LastDay=481 while world hit 512 — open never
            // jumped the offscreen queue, so the vote/SaveFor never ran.
            if (ts.Motions != null && ts.Motions.Exists(m =>
                m != null && m.Kind == "works" && m.Status == "open" && today - m.Day >= 1))
                return true;
            return false;
        }
    }
}
