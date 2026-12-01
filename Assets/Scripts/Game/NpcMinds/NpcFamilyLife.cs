// NPC Minds - OT-A3: families behave as families. Shared meals, greetings/concerns, household talk about
// real work and memories, and materialising the current schedule when the player enters a home (no invented scene).
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using DaggerfallWorkshop.Game;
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
    public static class NpcFamilyLife
    {
        const int MealFill = 35, MaxHomesPerDay = 6;
        static int lastEnterKey;
        static int lastEnterMinute = -1;

        /// <summary>One day of household life for every shared HomeKey with kin (player town + offscreen).</summary>
        public static void Day(TownState t, List<NpcProfile> folk, int day, System.Random rng)
        {
            if (t == null || folk == null || rng == null)
                return;
            var homes = new Dictionary<int, List<NpcProfile>>();
            foreach (NpcProfile p in folk)
            {
                if (p == null || p.HomeKey == 0 || p.Status == "dead" || p.Status == "exiled")
                    continue;
                List<NpcProfile> list;
                if (!homes.TryGetValue(p.HomeKey, out list))
                    homes[p.HomeKey] = list = new List<NpcProfile>();
                list.Add(p);
            }
            int did = 0;
            foreach (var kv in homes)
            {
                if (did >= MaxHomesPerDay)
                    break;
                if (HouseDay(t, kv.Value, day, rng))
                    did++;
            }
        }

        static bool HouseDay(TownState t, List<NpcProfile> house, int day, System.Random rng)
        {
            var kinPairs = new List<NpcProfile[]>();
            for (int i = 0; i < house.Count; i++)
            {
                for (int j = i + 1; j < house.Count; j++)
                {
                    if (!NpcFamily.IsKin(house[i], house[j]))
                        continue;
                    kinPairs.Add(new NpcProfile[] { house[i], house[j] });
                }
            }
            if (kinPairs.Count == 0)
                return false;
            NpcProfile[] pair = kinPairs[rng.Next(kinPairs.Count)];
            NpcProfile a = pair[0], b = pair[1];
            LifeState la = NpcSimStore.Life(a), lb = NpcSimStore.Life(b);
            if (la.LastBondDay == day || lb.LastBondDay == day)
                return false;
            // Reason: care first — sick kin get greeting/concern before a casual meal.
            if (Care(t, a, la, b, lb, day) || Care(t, b, lb, a, la, day))
                return true;
            if (SharedMeal(t, a, la, b, lb, day))
                return true;
            if (TalkWork(t, a, la, b, lb, day, rng))
                return true;
            Greet(t, a, la, b, lb, day);
            return true;
        }

        /// <summary>F-family-ties-rich heal: one home Care when sick has an ailment.</summary>
        public static bool HealCareOnce(TownState t, NpcProfile carer, NpcProfile sick, int day)
        {
            if (carer == null || sick == null)
                return false;
            return Care(t, carer, NpcSimStore.Life(carer), sick, NpcSimStore.Life(sick), day);
        }

        static bool Care(TownState t, NpcProfile carer, LifeState lc, NpcProfile sick, LifeState ls, int day)
        {
            if (string.IsNullOrEmpty(ls.Ailment) || !SocietySim.CanAct(carer))
                return false;
            lc.LastBondDay = day;
            ls.LastBondDay = day;
            string text = carer.Name + " looked after " + sick.Name + " at home.";
            NpcWorldStore.Record(t, text);
            NpcProfileStore.AddMemory(carer, "I looked after " + sick.Name + " at home while they recovered.");
            NpcProfileStore.AddMemory(sick, carer.Name + " looked after me at home.");
            // Reason: F-family-ties-rich — home care must deepen fam without wiping respect/oblig.
            NpcTiesRich.Shift(sick, carer, 5, 4, 0, 0, 1, 0, "they cared for me at home");
            NpcTiesRich.Shift(carer, sick, 3, 2, 0, 0, 1, 0, "I cared for them at home");
            NpcFeelings.Feel(sick, 2, 0, -2, 0, 0, carer.Name + " cared for me");
            NpcSimStore.MarkDirty();
            return true;
        }

        static bool SharedMeal(TownState t, NpcProfile a, LifeState la, NpcProfile b, LifeState lb, int day)
        {
            // Reason: need a real meal in the larder; coin-only is NpcBonds.Feed emergency, not a family table.
            NpcProfile host = la.Food >= 1 ? a : (lb.Food >= 1 ? b : null);
            if (host == null)
                return false;
            LifeState lh = host == a ? la : lb;
            lh.Food--;
            la.Hunger = Mathf.Max(0, la.Hunger - MealFill);
            lb.Hunger = Mathf.Max(0, lb.Hunger - MealFill);
            la.LastBondDay = day;
            lb.LastBondDay = day;
            string text = a.Name + " and " + b.Name + " shared a family meal at home.";
            NpcWorldStore.Record(t, text);
            NpcProfileStore.AddMemory(a, "We shared a family meal at home with " + b.Name + ".");
            NpcProfileStore.AddMemory(b, "We shared a family meal at home with " + a.Name + ".");
            NpcTiesRich.Shift(a, b, 4, 3, 0, 0, 1, 0, "family meal");
            NpcTiesRich.Shift(b, a, 4, 3, 0, 0, 1, 0, "family meal");
            NpcFeelings.Feel(a, 2, 0, 0, 0, 0, "family meal with " + b.Name);
            NpcFeelings.Feel(b, 2, 0, 0, 0, 0, "family meal with " + a.Name);
            NpcSimStore.MarkDirty();
            return true;
        }

        static bool TalkWork(TownState t, NpcProfile a, LifeState la, NpcProfile b, LifeState lb, int day, System.Random rng)
        {
            string topic = WorkTopic(a, rng) ?? WorkTopic(b, rng);
            if (topic == null)
                return false;
            la.LastBondDay = day;
            lb.LastBondDay = day;
            string text = a.Name + " and " + b.Name + " talked at home about " + topic + ".";
            NpcWorldStore.Record(t, text);
            NpcProfileStore.AddMemory(a, "At home I talked with " + b.Name + " about " + topic + ".");
            NpcProfileStore.AddMemory(b, "At home I talked with " + a.Name + " about " + topic + ".");
            NpcTiesRich.Shift(a, b, 2, 2, 0, 0, 1, 0, "home talk");
            NpcTiesRich.Shift(b, a, 2, 2, 0, 0, 1, 0, "home talk");
            NpcSimStore.MarkDirty();
            return true;
        }

        static string WorkTopic(NpcProfile p, System.Random rng)
        {
            if (p == null)
                return null;
            if (!string.IsNullOrEmpty(p.Occupation) && p.Occupation != "child")
                return "their work as " + p.Occupation;
            var own = p.Memories.FindAll(m => m != null && m.StartsWith("My work:"));
            if (own.Count > 0)
                return own[rng.Next(own.Count)];
            if (!string.IsNullOrEmpty(p.Goal))
                return "plans: " + p.Goal;
            return null;
        }

        static void Greet(TownState t, NpcProfile a, LifeState la, NpcProfile b, LifeState lb, int day)
        {
            la.LastBondDay = day;
            lb.LastBondDay = day;
            string text = a.Name + " and " + b.Name + " greeted each other at home.";
            NpcWorldStore.Record(t, text);
            NpcProfileStore.AddMemory(a, "I greeted " + b.Name + " at home.");
            NpcProfileStore.AddMemory(b, "I greeted " + a.Name + " at home.");
            NpcTiesRich.Shift(a, b, 1, 1, 0, 0, 1, 0, "home greeting");
            NpcTiesRich.Shift(b, a, 1, 1, 0, 0, 1, 0, "home greeting");
            NpcSimStore.MarkDirty();
        }

        /// <summary>True when schedule says this person belongs at this home right now (not at work inventing a scene).</summary>
        public static bool OughtToBeHome(NpcProfile p)
        {
            if (p == null || p.Status != "home")
                return false;
            LifeState l = NpcSimStore.Life(p);
            string act = l.Activity ?? "";
            if (string.IsNullOrEmpty(act))
                act = NpcRoutine.Usual(p, NpcRoutine.Hour());
            if (act == NpcRoutine.Home || act == NpcRoutine.Asleep)
                return true;
            // Reason: OT-F home chats mark Activity talking with Place home — still a real household situation.
            if (act == "talking" && (l.Place == NpcConverse.Home || l.Place == "home"))
                return true;
            return false;
        }

        /// <summary>On enter: sync Doing from the schedule for residents who should be home; never invent a new meal/chat.</summary>
        public static void Tick()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.PlayerEnterExit == null || !gm.PlayerEnterExit.IsPlayerInsideBuilding)
            {
                lastEnterKey = 0;
                return;
            }
            int key = gm.PlayerEnterExit.BuildingDiscoveryData.buildingKey;
            int minute = NpcProfileStore.CurrentMinute();
            if (key == 0 || (key == lastEnterKey && minute == lastEnterMinute))
                return;
            lastEnterKey = key;
            lastEnterMinute = minute;
            Materialise(key);
        }

        static void Materialise(int homeKey)
        {
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            if (gps == null || !gps.CurrentLocation.Loaded)
                return;
            TownSim ts = NpcSimStore.Town(gps.CurrentRegionName, gps.CurrentLocation.Name);
            List<NpcProfile> folk = NpcProfileStore.AllInTown(gps.CurrentRegionName, gps.CurrentLocation.Name);
            // Reason: the hall door is this site's own key; seat the council on that key before anyone is shown.
            Project site = NpcSiteDoors.SiteOf(homeKey);
            if (site != null && site.Kind == NpcWorksPick.Hall)
                NpcHallSession.Present(ts, folk);
            int hour = NpcRoutine.Hour();
            int homeNow = 0, skipped = 0;
            foreach (NpcProfile p in folk)
            {
                if (p == null || !NpcSiteDoors.LivesHere(p, homeKey) || p.Status == "dead" || p.Status == "exiled")
                    continue;
                // Reason: truth — only people whose schedule says home stand here; work and errands stay out.
                if (!OughtToBeHome(p))
                {
                    skipped++;
                    continue;
                }
                // Reason: re-apply schedule so enter shows the ongoing hour, not a reset invented family tableau.
                NpcSchedule.Apply(p, NpcSimStore.Life(p), ts, hour);
                homeNow++;
            }
            NpcSimStore.MarkDirty();
            NpcHandover.Dbg("H260", "family materialise", "{\"key\":" + homeKey + ",\"homeNow\":" + homeNow +
                ",\"skippedWork\":" + skipped + ",\"hour\":" + hour + "}");
        }

        /// <summary>Acceptance: shared meal + care + talk + materialise filter + no invent on enter.</summary>
        public static string Test(TownState t, TownSim ts, List<NpcProfile> folk)
        {
            if (t == null || folk == null)
                return "familyLife ok=False need folk";
            int day = NpcWorldStore.Today();
            var rng = new System.Random(unchecked(day * 91 + t.Town.GetHashCode()));
            NpcProfile a = null, b = null;
            foreach (NpcProfile p in folk)
            {
                if (p == null || p.HomeKey == 0 || !SocietySim.CanAct(p) || p.Occupation == "child")
                    continue;
                foreach (NpcProfile q in folk)
                {
                    if (q == null || q == p || !NpcHouseholds.SameRoof(p, q) || !NpcFamily.IsKin(p, q))
                        continue;
                    if (!SocietySim.CanAct(q) && q.Occupation != "child")
                        continue;
                    a = p; b = q; break;
                }
                if (a != null) break;
            }
            // Reason: acceptance must run even when the town has no kin pair yet — seed one household link for the test only.
            if (a == null)
            {
                var adults = folk.FindAll(x => x != null && SocietySim.CanAct(x) && x.Occupation != "child" && x.HomeKey != 0);
                if (adults.Count >= 2)
                {
                    a = adults[0];
                    b = adults.Find(x => x != a && x.HomeKey == a.HomeKey) ?? adults[1];
                    b.HomeKey = a.HomeKey;
                    NpcProfileStore.SetRelation(a, "family", b.Name);
                    NpcProfileStore.SetRelation(b, "family", a.Name);
                }
            }
            bool meal = false, care = false, talk = false, mat = false, noInvent = false;
            if (a != null && b != null)
            {
                LifeState la = NpcSimStore.Life(a), lb = NpcSimStore.Life(b);
                la.LastBondDay = day - 1;
                lb.LastBondDay = day - 1;
                la.Food = Mathf.Max(la.Food, 2);
                lb.Food = Mathf.Max(lb.Food, 1);
                int food0 = la.Food + lb.Food;
                meal = SharedMeal(t, a, la, b, lb, day) && (la.Food + lb.Food) < food0;
                // Reason: SharedMeal marks LastBondDay; free them again for care/talk checks.
                la.LastBondDay = day - 1;
                lb.LastBondDay = day - 1;
                lb.Ailment = a.Key + "|illness|2|" + (day + 3) + "|0|0";
                care = Care(t, a, la, b, lb, day);
                la.LastBondDay = day - 1;
                lb.LastBondDay = day - 1;
                if (string.IsNullOrEmpty(a.Occupation)) a.Occupation = "merchant";
                talk = TalkWork(t, a, la, b, lb, day, rng);
                // Reason: materialise — person at work must not OughtToBeHome; person at home must.
                la.Activity = NpcRoutine.Work;
                bool workSkip = !OughtToBeHome(a);
                la.Activity = NpcRoutine.Home;
                bool homeOk = OughtToBeHome(a);
                mat = workSkip && homeOk;
                int beforeMem = a.Memories.Count;
                Materialise(a.HomeKey);
                // Reason: enter must not invent a new family meal memory beyond schedule Apply.
                string last = a.Memories.Count > 0 ? a.Memories[a.Memories.Count - 1] : "";
                noInvent = a.Memories.Count == beforeMem || last.IndexOf("shared a family meal") < 0;
            }
            bool ok = a != null && meal && care && talk && mat && noInvent;
            string result = "familyLife meal=" + meal + " care=" + care + " talk=" + talk +
                            " mat=" + mat + " noInvent=" + noInvent + " ok=" + ok;
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "family_life_test.txt"), result);
            }
            catch { }
            return result;
        }
    }
}
