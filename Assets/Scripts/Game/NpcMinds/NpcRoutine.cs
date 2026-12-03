// NPC Minds - daily routines: where a person would be at this hour (work, the tavern, the temple, home
// asleep), so they talk like it, and known townsfolk who spend their evenings in the tavern are found there.
using System.Collections.Generic;
using System.IO;
using System.Text;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcRoutine
    {
        public const string Work = "work", Tavern = "tavern", Temple = "temple", Home = "home", Asleep = "asleep", Festival = "festival";
        const int TavernRegularOpinion = 0;

        public static int Hour()
        {
            return DaggerfallUnity.Instance.WorldTime.Now.Hour;
        }

        /// <summary>Where this person is at the given hour: their routine, unless fear of the streets keeps them home.</summary>
        public static string Where(NpcProfile p, int hour)
        {
            string usual = Usual(p, hour);
            // Reason: F-where-hour - KeptIn used live Hour(), so StampNow/Apply at hour 21 ignored warn/kill gates.
            return KeptInAt(p, usual, hour) ? Home : usual;
        }

        /// <summary>
        /// Reason: after a killing in the streets the town carried on as if nothing happened. For a day the wary
        /// (caution 60+) skip the tavern and the feast, and the very wary (75+) leave outdoor work undone - the guard,
        /// the tavern staff and the temple keep their posts. F-warn-indoors: StaysHome lessons also skip night tavern.
        /// </summary>
        public static bool KeptIn(NpcProfile p, string usual)
        {
            return KeptInAt(p, usual, Hour());
        }

        /// <summary>Same as KeptIn with an explicit hour (heal/tests and schedule stamps).</summary>
        public static bool KeptInAt(NpcProfile p, string usual, int hour)
        {
            string job = p.Occupation ?? "";
            if (usual == Home || usual == Asleep || usual == Temple || job == "guard" || job == "innkeeper" || job == "cook")
                return false;
            LifeState life = NpcSimStore.Life(p);
            // Reason: F-warn-indoors - HeedWarning lesson must change evening leisure, not only trade trips.
            if (NpcStreetViolence.KillingsLately(p.Region, p.Town) == 0)
            {
                if ((usual == Tavern || usual == Festival) && NpcLessonChoice.StaysHome(life))
                    return hour >= 20 || hour < 6;
                return false;
            }
            int caution = life.Caution - NpcPublicWorks.SafeStreets(NpcSimStore.Town(p.Region, p.Town));
            if (usual == Work)
                return caution >= 75 && (job == "farmer" || job == "fisher" || job == "hunter" || job == "herbalist");
            return caution >= 60;
        }

        /// <summary>Where this person would normally be at the given hour.</summary>
        public static string Usual(NpcProfile p, int hour)
        {
            string job = p.Occupation ?? "";
            // Reason: someone of a house with no shop, hall or employer works at home. They still sleep at night
            // and still go out on a feast or fair day.
            if (NpcTownCensus.KeepsHouse(p))
            {
                if (hour < 6 || hour >= 23)
                    return Asleep;
                if (hour >= 10 && hour < 22 && (NpcLife.HolidayLine().Length > 0 || NpcFestivals.Today(p.Region, p.Town) != null ||
                                                NpcTownFair.Today(p.Region, p.Town) != null))
                    return Festival;
                return Home;
            }
            if (job == "innkeeper" || job == "cook")
                return hour >= 2 && hour < 9 ? Asleep : Tavern;
            // Reason: a guard who was "at work" every hour never slept - energy hit 0 and stayed there. The watch is
            // split: the day watch stands 6-18 and sleeps 22-6, the night watch stands 18-6 and sleeps 8-16.
            if (job == "guard")
            {
                if (NightWatch(p))
                    return hour >= 18 || hour < 6 ? Work : hour >= 8 && hour < 16 ? Asleep : Home;
                return hour >= 6 && hour < 18 ? Work : hour >= 22 || hour < 6 ? Asleep : Home;
            }
            if (hour < 6 || hour >= 23)
                return Asleep;
            if (job == "priest")
                return hour < 20 ? Temple : Home;
            if (job == "child")
                return hour < 20 ? Home : Asleep;
            if ((NpcLife.HolidayLine().Length > 0 || NpcFestivals.Today(p.Region, p.Town) != null ||
                 NpcTownFair.Today(p.Region, p.Town) != null) && hour >= 10 && hour < 22)
                return Festival;
            if (hour >= 8 && hour < 18)
                return Work;
            if (hour >= 18 && hour < 23 && IsRegular(p))
                return Tavern;
            return Home;
        }

        /// <summary>Half the guards keep the night watch; fixed per person so the same guard is out every night.</summary>
        public static bool NightWatch(NpcProfile p)
        {
            return p.Occupation == "guard" && ((p.Key.GetHashCode() >> 3) & 1) == 1;
        }

        /// <summary>Same people go to the tavern every evening: a third of folk, plus every gossip and storyteller.</summary>
        public static bool IsRegular(NpcProfile p)
        {
            string t = (p.Personality ?? "").ToLowerInvariant();
            if (t.Contains("gossip") || t.Contains("boastful") || t.Contains("storyteller") || p.Occupation == "adventurer")
                return true;
            return (p.Key.GetHashCode() & 0x7fffffff) % 3 == 0;
        }

        public static void Describe(StringBuilder sb, NpcProfile p, string meetingPlace)
        {
            int hour = Hour();
            string where = Where(p, hour);
            sb.Append("It is about ").Append(hour).Append(":00. At this hour you would usually be ").Append(Word(where, p))
              .Append(where == Home && KeptInAt(p, Usual(p, hour), hour)
                  ? (NpcStreetViolence.KillingsLately(p.Region, p.Town) > 0
                      ? " - you are keeping indoors because of the killing in the streets"
                      : " - you are keeping indoors after a warning about danger after dark")
                  : "")
              .Append("; you are talking with the player at ").Append(string.IsNullOrEmpty(meetingPlace) ? p.Town : meetingPlace)
              .Append(". Speak like it (tired late at night, busy at work, merry in the tavern).\n");
            PlayerEnterExit pee = GameManager.Instance.PlayerEnterExit;
            if (pee.IsPlayerInsideBuilding && !string.IsNullOrEmpty(pee.BuildingDiscoveryData.displayName))
                sb.Append("You and the player are both INSIDE ").Append(pee.BuildingDiscoveryData.displayName)
                  .Append(" right now - never suggest going there; you are already there.\n");
        }

        static string Word(string where, NpcProfile p)
        {
            switch (where)
            {
                case Work: return "at work (" + (string.IsNullOrEmpty(p.Occupation) ? "your trade" : p.Occupation) + ")";
                case Tavern: return "at the tavern with a drink";
                case Temple: return "at the temple";
                case Asleep: return "asleep in bed";
                case Festival: return "out celebrating the holiday";
                default: return "at home";
            }
        }

        /// <summary>A known, friendly regular of this town who should be sitting in this tavern right now, or null.</summary>
        public static NpcProfile TavernRegular(int building)
        {
            GameManager gm = GameManager.Instance;
            if (building == 0 || gm.PlayerEnterExit.BuildingType != DFLocation.BuildingTypes.Tavern)
                return null;
            int hour = Hour();
            string town = gm.PlayerGPS.CurrentLocation.Name;
            string region = gm.PlayerGPS.CurrentRegionName;
            NpcProfile best = null;
            foreach (NpcProfile p in NpcProfileStore.AllInTown(region, town))
            {
                // Reason: only street folk need a body; house and shop people are already their own static NPC.
                if (!p.Key.Contains("|street|") || !SocietySim.CanAct(p) || p.Protected || p.Disposition < TavernRegularOpinion)
                    continue;
                if (Where(p, hour) != Tavern || NpcProfileStore.Refuses(p))
                    continue;
                if (best == null || p.Disposition > best.Disposition)
                    best = p;
            }
            return best;
        }

        /// <summary>T2.07: after a street killing, wary folk stay home from the tavern; when the scare ages, work resumes.</summary>
        public static string TestInterrupt(TownState t, List<NpcProfile> folk)
        {
            if (t == null || folk == null)
                return "interrupt ok=False need folk";
            NpcProfile wary = folk.Find(x =>
            {
                if (x == null || !SocietySim.CanAct(x) || !IsRegular(x)) return false;
                string j = x.Occupation ?? "";
                return j != "guard" && j != "innkeeper" && j != "cook" && j != "priest" && j != "child";
            });
            NpcProfile guard = folk.Find(x => x != null && SocietySim.CanAct(x) && x.Occupation == "guard");
            if (wary == null)
                return "interrupt ok=False need regular";
            LifeState lw = NpcSimStore.Life(wary);
            int caution0 = lw.Caution;
            // Reason: SafeStreets can subtract a lot; set high so KeptIn still fires after a killing.
            lw.Caution = 95;
            int day = NpcProfileStore.CurrentDay();
            string killLine = day + "|Test Victim was killed in the streets of " + t.Town + " by someone unseen.";
            NpcStreetViolence.ForgetKillingsCache();
            t.Journal.Add(killLine);
            bool kept = KeptInAt(wary, Tavern, 20) && Where(wary, 20) == Home;
            bool guardOk = guard == null || !KeptInAt(guard, Work, 12);
            // Reason: scare older than yesterday no longer counts — routine resumes (Usual place, not stuck Home).
            t.Journal.Remove(killLine);
            t.Journal.Add((day - 3) + "|Test Victim was killed in the streets of " + t.Town + " by someone unseen.");
            NpcStreetViolence.ForgetKillingsCache();
            string usualEve = Usual(wary, 20);
            bool resumed = !KeptInAt(wary, Tavern, 20) && Where(wary, 20) == usualEve && usualEve != Home;
            t.Journal.RemoveAt(t.Journal.Count - 1);
            NpcStreetViolence.ForgetKillingsCache();
            lw.Caution = caution0;
            bool ok = kept && guardOk && resumed;
            string result = "interrupt kept=" + kept + " guardOk=" + guardOk + " resumed=" + resumed + " ok=" + ok;
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "interrupt_test.txt"), result);
            }
            catch { }
            return result;
        }

        /// <summary>F-where-hour: Where(hour) uses that hour's KeptInAt, not live Hour().</summary>
        public static int HealWhereHour(string hereR, string hereT)
        {
            int n = 0, matched = 0;
            string sample = "";
            if (NpcSimStore.State == null || NpcSimStore.State.Towns == null)
                return 0;
            foreach (TownSim ots in NpcSimStore.State.Towns)
            {
                if (ots == null || (ots.Region == hereR && ots.Town == hereT))
                    continue;
                List<NpcProfile> folk = NpcProfileStore.AllInTown(ots.Region, ots.Town);
                if (folk == null)
                    continue;
                NpcProfile p = folk.Find(x => x != null && SocietySim.CanAct(x) && IsRegular(x) &&
                    x.Occupation != "guard" && x.Occupation != "innkeeper" && x.Occupation != "cook" &&
                    x.Occupation != "priest" && x.Occupation != "child");
                if (p == null)
                    continue;
                n++;
                NpcPlanReach.HeedWarning(p, "where-hour heal");
                bool nightHome = Where(p, 21) == Home;
                bool dayOut = Where(p, 14) != Home || Usual(p, 14) == Home;
                if (nightHome && dayOut)
                {
                    matched++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " h21=" + Where(p, 21) + " h14=" + Where(p, 14);
                }
            }
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "where_hour_test.txt"),
                    "towns=" + n + " matched=" + matched + " sample=" + sample + " ok=" + (matched > 0));
            }
            catch { }
            return matched;
        }
    }
}
