// NPC Minds - the hours of the day in the town the player is in. Every game hour each resident gets hungrier and
// more tired while awake and rests while asleep; at mealtimes the hungry really eat (their own food, or bought at
// the market - which costs coin and empties the stalls), and what they are doing and why always follows their
// routine, their body and the town (working, at the tavern, asleep, out at the feast, going hungry). Only the town
// the player stands in is lived hour by hour, and at most one day is caught up; elsewhere whole days are summed up.
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game;
using System;
using System.IO;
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
    public static class NpcDayLife
    {
        const int MaxCatchUpHours = 24, HungerPerHour = 4, TiredPerHour = 4, RestPerHour = 10, EatAt = 40;
        static int lastHour = -1;
        static string lastTown = "";

        public static void Tick()
        {
            if (!NpcEconomy.On)
                return;
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            if (gps == null || !gps.CurrentLocation.Loaded || GameManager.IsGamePaused)
                return;
            int now = NpcProfileStore.CurrentMinute();
            int hourIndex = now / 60;
            string town = gps.CurrentLocation.Name;
            if (hourIndex == lastHour && town == lastTown)
                return;
            lastHour = hourIndex;
            lastTown = town;
            string region = gps.CurrentRegionName;
            List<NpcProfile> folk = NpcProfileStore.AllInTown(region, town);
            if (folk.Count == 0)
                return;
            TownSim ts = NpcSimStore.Town(region, town);
            NpcEconomy.Setup(ts, folk.Count);
            int meals = 0, hungry = 0;
            foreach (NpcProfile p in folk)
            {
                if (!SocietySim.CanAct(p) && !(p.Occupation == "child" && p.Status == "home"))
                    continue;
                LifeState l = NpcSimStore.Life(p);
                int from = l.LastHourMinute < 0 ? hourIndex - 1 : Mathf.Max(l.LastHourMinute / 60, hourIndex - MaxCatchUpHours);
                for (int h = from + 1; h <= hourIndex; h++)
                {
                    bool ate;
                    Hour(p, l, ts, h % 24, out ate);
                    if (ate) meals++;
                }
                l.LastHourMinute = now;
                if (l.Hunger >= 70) hungry++;
            }
            // Reason: keep-improve-68 - town hall sitting 07-18: seat council, hear citizens, rule proposals.
            TownState townState = NpcWorldStore.Town(region, town);
            NpcHallSession.TickTown(townState, ts, folk, hourIndex % 24);
            // Reason: OT-F1/F2 - autonomous chats advance; nearby may overhear or join.
            int hourNow = hourIndex % 24;
            NpcConverse.TickHour(townState, ts, folk, hourNow);
            NpcOverhear.Tick(townState, ts, folk, new System.Random(unchecked(NpcWorldStore.Today() * 17 + hourNow)));
            NpcSimStore.MarkDirty();
            // #region agent log
            int keptIn = 0;
            foreach (NpcProfile p in folk)
                if (NpcRoutine.KeptIn(p, NpcRoutine.Usual(p, hourIndex % 24))) keptIn++;
            int kl = NpcStreetViolence.KillingsLately(region, town), maxC = 0;
            foreach (NpcProfile p in folk) maxC = Mathf.Max(maxC, NpcSimStore.Life(p).Caution);
            TownState tj = NpcWorldStore.Town(region, town);
            if (keptIn > 0 || (town == "Gothway Garden" && hourIndex % 6 == 0))
                NpcHandover.Dbg("H136", "kept indoors", "{\"town\":" + NpcHandover.Q(town) + ",\"hour\":" + (hourIndex % 24) + ",\"keptIn\":" + keptIn + ",\"killings\":" + kl + ",\"journal\":" + (tj == null ? -1 : tj.Journal.Count) + ",\"maxCaution\":" + maxC + ",\"safe\":" + NpcPublicWorks.SafeStreets(NpcSimStore.Town(region, town)) + "}");
            // #endregion
            // #region agent log
            int guards = 0, gAsleep = 0, gMin = 100, gSum = 0, kids = 0, kMax = 0;
            foreach (NpcProfile p in folk)
            {
                LifeState gl = NpcSimStore.Life(p);
                if (p.Occupation == "guard" && p.Status == "home") { guards++; gSum += gl.Energy; gMin = Mathf.Min(gMin, gl.Energy); if (gl.Doing == "asleep") gAsleep++; }
                if (p.Occupation == "child" && p.Status == "home") { kids++; kMax = Mathf.Max(kMax, gl.Hunger); }
            }
            NpcHandover.Dbg("H179", "guards and kids", "{\"town\":" + NpcHandover.Q(town) + ",\"hour\":" + (hourIndex % 24) + ",\"guards\":" + guards + ",\"asleep\":" + gAsleep +
                            ",\"minEnergy\":" + (guards == 0 ? -1 : gMin) + ",\"avgEnergy\":" + (guards == 0 ? -1 : gSum / guards) + ",\"kids\":" + kids + ",\"maxKidHunger\":" + kMax + "}");
            NpcHandover.Dbg("H107", "town hour", "{\"town\":" + NpcHandover.Q(town) + ",\"hour\":" + (hourIndex % 24) + ",\"people\":" + folk.Count +
                            ",\"meals\":" + meals + ",\"hungry\":" + hungry + ",\"food\":" + ts.FoodStock + ",\"purse\":" + ts.Purse + "}");
            // #endregion
        }

        /// <summary>One hour of one person's day: body, meal and what they are doing (with why).</summary>
        static void Hour(NpcProfile p, LifeState l, TownSim ts, int hour, out bool ate)
        {
            ate = false;
            string where = NpcRoutine.Where(p, hour);
            bool asleep = where == NpcRoutine.Asleep || (l.Energy < 10 && where == NpcRoutine.Home);
            if (asleep)
            {
                // Reason: a bed at home or the inn restores fully; sleeping rough leaves them worn.
                if (NpcHomes.IsHomeless(p) && l.Home != "inn" && l.Home != "rough")
                    NpcHomes.SleepWhere(p, l, ts);
                int rest = l.Home == "rough" ? RestPerHour / 2 : RestPerHour;
                l.Energy = Mathf.Min(100, l.Energy + rest);
                l.Hunger = Mathf.Min(100, l.Hunger + 1);
                NpcWater.Hour(p, l, ts, true);
                NpcSchedule.Apply(p, l, ts, hour);
                return;
            }
            // Reason: lodging is chosen each night; by day they are looking for a house again if still homeless.
            if (l.Home == "inn" || l.Home == "rough")
                l.Home = NpcHomes.IsHomeless(p) ? NpcHomes.Homeless : "";
            l.Energy = Mathf.Max(0, l.Energy - TiredPerHour);
            l.Hunger = Mathf.Min(100, l.Hunger + HungerPerHour);
            // Reason: T2.09 — thirst before leisure; a water hour skips meal/schedule when they drink or fetch.
            if (NpcWater.Hour(p, l, ts, false))
                return;
            bool mealtime = hour == 7 || hour == 12 || hour == 19;
            if ((mealtime && l.Hunger >= EatAt) || l.Hunger >= 85)
            {
                // Reason: OT-G2 — eat owned goods first; market meals only when stock is gone.
                ate = NpcItemUse.EatGoods(p) || NpcEconomy.Eat(p, l, ts, true);
                return;
            }
            // Reason: schedule Activity+Place+Doing come from one Apply so the daily path matches this hour.
            NpcSchedule.Apply(p, l, ts, hour);
        }

        public static void Reset()
        {
            lastHour = -1;
            lastTown = "";
        }

        /// <summary>F-energy-remote: offscreen day of waking wear + overnight rest (DayLife hours only).</summary>
        public static void DayEnergy(List<NpcProfile> folk)
        {
            if (folk == null)
                return;
            foreach (NpcProfile p in folk)
            {
                if (p == null)
                    continue;
                if (!SocietySim.CanAct(p) && !(p.Occupation == "child" && p.Status == "home"))
                    continue;
                LifeState l = NpcSimStore.Life(p);
                // Reason: 16 waking hours × TiredPerHour, then 8 hours home rest (rough already capped elsewhere).
                l.Energy = Mathf.Max(0, l.Energy - TiredPerHour * 16);
                if (l.Home != "rough")
                    l.Energy = Mathf.Min(100, l.Energy + RestPerHour * 8);
            }
        }

        /// <summary>Force a remote adult through DayEnergy wear; prove Energy drops when high.</summary>
        public static int HealEnergyTowns(string hereR, string hereT)
        {
            int n = 0, worn = 0;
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
                NpcProfile p = folk.Find(x => x != null && SocietySim.CanAct(x) && x.Occupation != "child");
                if (p == null)
                    continue;
                n++;
                LifeState l = NpcSimStore.Life(p);
                // Reason: rough skips overnight RestPerHour so waking wear is visible in the heal.
                l.Home = "rough";
                l.Energy = 90;
                int before = l.Energy;
                DayEnergy(new List<NpcProfile> { p });
                if (l.Energy < before)
                {
                    worn++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " energy=" + l.Energy;
                }
            }
            if (worn > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "energy_remote_test.txt"),
                    "towns=" + n + " worn=" + worn + " sample=" + sample + " ok=" + (worn > 0));
            }
            catch { }
            return worn;
        }

        /// <summary>F-hunger-remote: offscreen waking hunger rise (meals still run in Economy.Day).</summary>
        public static void DayHunger(List<NpcProfile> folk)
        {
            if (folk == null)
                return;
            foreach (NpcProfile p in folk)
            {
                if (p == null)
                    continue;
                if (!SocietySim.CanAct(p) && !(p.Occupation == "child" && p.Status == "home"))
                    continue;
                LifeState l = NpcSimStore.Life(p);
                int before = l.Hunger;
                // Reason: 16 waking hours × HungerPerHour; sleep hunger is small vs meals that follow.
                l.Hunger = Mathf.Min(100, l.Hunger + HungerPerHour * 16);
                // Reason: F-person-kin — crossing starve threshold must wake kin Feel/Need, not only injury Strike.
                if (before < 90 && l.Hunger >= 90)
                    NpcPersonKin.OnDistress(p);
            }
        }

        /// <summary>Force a remote adult through DayHunger; prove Hunger rises when low.</summary>
        public static int HealHungerTowns(string hereR, string hereT)
        {
            int n = 0, hungered = 0;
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
                NpcProfile p = folk.Find(x => x != null && SocietySim.CanAct(x) && x.Occupation != "child");
                if (p == null)
                    continue;
                n++;
                LifeState l = NpcSimStore.Life(p);
                l.Hunger = 10;
                int before = l.Hunger;
                DayHunger(new List<NpcProfile> { p });
                if (l.Hunger > before)
                {
                    hungered++;
                    if (sample.Length == 0)
                        sample = ots.Town + " " + p.Name + " hunger=" + l.Hunger;
                }
            }
            if (hungered > 0)
            {
                NpcSimStore.MarkDirty();
                NpcProfileStore.Save();
            }
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "hunger_remote_test.txt"),
                    "towns=" + n + " hungered=" + hungered + " sample=" + sample + " ok=" + (hungered > 0));
            }
            catch { }
            return hungered;
        }
    }
}
