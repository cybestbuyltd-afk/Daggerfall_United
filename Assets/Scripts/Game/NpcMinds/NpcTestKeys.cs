// #region agent log
// Debug-session test keys (removed with the instrumentation), split from NpcTestWarp to keep files small:
// Ctrl+Alt+F6 retires a resident (T1.16/T1.17), Ctrl+Alt+Shift+F6 forces a birth with parent/child/sibling roles (T5.02),
// Ctrl+Alt+F3 spends today's gift budget of one resident (T1.18),
// Ctrl+Alt+F2 tells a tale and has another resident cite it (T1.20), Ctrl+Alt+F1 rolls town life 30 times (T1.21),
// Ctrl+Alt+Shift+F1 pins a town event and trims the oldest lines (T1.22),
// Ctrl+Alt+Shift+F2 hides the nearest walker like a fallen rescuer's body (T1.23),
// Ctrl+Alt+Shift+F3 shortage→import→price recovers (T6.02); plain Ctrl+Alt+F3 still gift-cap,

// Ctrl+Alt+F10 settles homes under capacity (T2.01) and workplaces by trade (T2.02). Reason: F5 is CharacterSheet.
using DaggerfallWorkshop.Game;
using UnityEngine;
using System;
using System.Collections.Generic;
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
    public static class NpcTestKeys
    {
        /// <summary>True when a test key was handled this frame.</summary>
        public static bool Tick(bool ctrl)
        {
            bool alt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
            if (!ctrl || !alt)
                return false;
            // Reason: Ctrl+Alt+Shift+F4 forces a market meal so T2.05 can check the seller's gold (F4 alone is TalkMode).
            if (Input.GetKeyDown(KeyCode.F4) && (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)))
            {
                NpcHud.Say("Test food sale: " + NpcEconomy.TestFoodSale(), 8f);
                return true;
            }
            // Reason: Ctrl+Alt+Shift+F10 compares daily StampNow vs hourly Apply (F9 is QuickSave / NpcTestWarp).
            if (Input.GetKeyDown(KeyCode.F10) && (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)))
            {
                NpcHud.Say("Test schedule: " + ScheduleSameTest(), 8f);
                return true;
            }
            if (Input.GetKeyDown(KeyCode.F10))
            {
                NpcHud.Say("Test homes: " + NpcHomes.TestSettle() + " | work: " + NpcWorkplace.TestSettle(), 10f);
                return true;
            }
            if (Input.GetKeyDown(KeyCode.F6) && (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)))
            {
                // Reason: T5.02 - force parent/child/sibling roles without waiting on the rare birth roll.
                NpcHud.Say("Test birth: " + NpcFamily.TestBirth(), 8f);
                return true;
            }
            if (Input.GetKeyDown(KeyCode.F6))
            {
                RetireTest();
                return true;
            }
            if (Input.GetKeyDown(KeyCode.F3) && (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)))
            {
                // Reason: T6.02 - wagon goods reach the destination market and ease a dear price.
                NpcHud.Say("Test trade market: " + NpcTradeRoute.TestShortageImport(), 8f);
                return true;
            }
            if (Input.GetKeyDown(KeyCode.F3))
            {
                CapTest();
                return true;
            }
            if (Input.GetKeyDown(KeyCode.F2) && (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)))
            {
                // T1.23: the nearest walker is hidden like a rescuer's body; it must come back as a stranger once out of sight.
                MobilePersonNPC near = null;
                float best = 15f;
                Vector3 me = GameManager.Instance.PlayerObject.transform.position;
                foreach (GameObject go in DaggerfallWorkshop.ActiveGameObjectDatabase.GetActiveCivilianMobileObjects())
                {
                    MobilePersonNPC m = go != null && go.activeInHierarchy ? go.GetComponent<MobilePersonNPC>() : null;
                    if (m == null || m.IsGuard || m.Motor == null || NpcPartnerBody.IsBody(m))
                        continue;
                    float d = Vector3.Distance(me, m.Motor.transform.position);
                    if (d < best) { best = d; near = m; }
                }
                if (near != null)
                    NpcRescue.TestStranger(near);
                NpcHud.Say("Test rescue body: " + (near != null ? near.NameNPC + " hidden - look away" : "no walker within 15 m"), 6f);
                return true;
            }
            if (Input.GetKeyDown(KeyCode.F2))
            {
                ReportTest();
                return true;
            }
            if (Input.GetKeyDown(KeyCode.F1) && (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)))
            {
                PinTrimTest();
                return true;
            }
            if (Input.GetKeyDown(KeyCode.F1))
            {
                // T1.21: thirty rolls of neighbourly life here, each with its own budget; H182 logs every effect.
                PlayerGPS gps = GameManager.Instance.PlayerGPS;
                TownState t = NpcWorldStore.Town(gps.CurrentRegionName, gps.CurrentLocation.Name);
                var folk = NpcProfileStore.AllInTown(t.Region, t.Town);
                var rng = new System.Random();
                for (int i = 0; i < 30; i++)
                    WorldEvents.Neighbours(t, folk, rng, new EventBudget(1));
                NpcProfileStore.Save();
                NpcWorldStore.Save();
                NpcHud.Say("Test town life: 30 rolls in " + t.Town, 5f);
                return true;
            }
            return false;
        }

        /// <summary>
        /// T1.22: pin the newest town event, trim the three oldest lines the way the store does, rebuild the journal,
        /// and check the pin still finds the same words. The trimmed lines are put back afterwards.
        /// </summary>
        static void PinTrimTest()
        {
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            TownState t = NpcWorldStore.Town(gps.CurrentRegionName, gps.CurrentLocation.Name);
            NpcJournalData.Refresh();
            JEntry pin = NpcJournalData.All.FindLast(e => e.Id.StartsWith("event:" + t.Region + ":" + t.Town + ":"));
            if (pin == null || t.Journal.Count < 5) { NpcHud.Say("Test pin: too few journal lines", 4f); return; }
            NpcWorldStore.World.JournalTracked.Remove(pin.Id);
            NpcWorldStore.World.JournalTracked.Add(pin.Id);
            var removed = t.Journal.GetRange(0, 3);
            NpcProfileStore.TrimList(t.Journal, t.Journal.Count - 3);
            NpcJournalData.Refresh();
            JEntry after = NpcJournalData.Find(pin.Id);
            bool same = after != null && after.Title == pin.Title && NpcJournalData.IsTracked(after);
            t.Journal.InsertRange(0, removed);
            NpcWorldStore.World.JournalTracked.Remove(pin.Id);
            NpcJournalData.Refresh();
            NpcHud.Say("Test pin: after trimming the pin " + (same ? "still shows the same event" : "CHANGED"), 8f);
            NpcHandover.Dbg("H184", "pin trim test", "{\"id\":" + NpcHandover.Q(pin.Id) + ",\"before\":" + NpcHandover.Q(pin.Title) +
                            ",\"after\":" + NpcHandover.Q(after != null ? after.Title : "") + ",\"same\":" + NpcHandover.B(same) + "}");
        }

        /// <summary>T1.20: A tells that B was poisoned (kept as a report); C then cites it - it must not stand as fact.</summary>
        static void ReportTest()
        {
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            var folk = NpcProfileStore.AllInTown(gps.CurrentRegionName, gps.CurrentLocation.Name)
                .FindAll(x => SocietySim.CanAct(x) && !x.Protected && !x.Memories.Exists(m => m.ToLowerInvariant().Contains("poison")));
            if (folk.Count < 3) { NpcHud.Say("Test report: too few people", 4f); return; }
            NpcProfile a = folk[0], b = folk[1], c = folk[2];
            string s = b.Name + " was poisoned at the well";
            bool told = NpcTruth.Recorded(a, s, true);
            bool cited = NpcTruth.Recorded(c, s, false);
            NpcHud.Say("Test report: " + a.Name + " told it (" + told + "); " + c.Name + " citing it stands: " + cited, 8f);
            NpcHandover.Dbg("H181", "test report", "{\"teller\":" + NpcHandover.Q(a.Name) + ",\"about\":" + NpcHandover.Q(b.Name) + ",\"citer\":" + NpcHandover.Q(c.Name) +
                            ",\"told\":" + NpcHandover.B(told) + ",\"cited\":" + NpcHandover.B(cited) + ",\"memory\":" + NpcHandover.Q(b.Memories.Count > 0 ? b.Memories[b.Memories.Count - 1] : "") + "}");
        }

        static NpcProfile Resident()
        {
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            return NpcProfileStore.AllInTown(gps.CurrentRegionName, gps.CurrentLocation.Name)
                .Find(x => !x.Protected && x.Occupation != "child" && string.IsNullOrEmpty(x.Bond) && !NpcPlan.IsMember(x.Key));
        }

        /// <summary>T2.03: StampNow then re-Apply the same hour; Activity+Place must match.</summary>
        static string ScheduleSameTest()
        {
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            var folk = NpcProfileStore.AllInTown(gps.CurrentRegionName, gps.CurrentLocation.Name);
            NpcProfile p = folk.Find(x => SocietySim.CanAct(x) && x.Occupation != "child");
            if (p == null)
                return "nobody";
            int hour = NpcRoutine.Hour();
            TownSim ts = NpcSimStore.Town(p.Region, p.Town);
            NpcSchedule.StampNow(folk);
            LifeState stamped = NpcSimStore.Life(p);
            string act = stamped.Activity, place = stamped.Place, doing = stamped.Doing;
            var probe = new LifeState { Energy = stamped.Energy, Home = stamped.Home };
            NpcSchedule.Apply(p, probe, ts, hour);
            bool same = NpcSchedule.Same(stamped, probe);
            NpcHandover.Dbg("H191", "schedule same test", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"hour\":" + hour +
                            ",\"activity\":" + NpcHandover.Q(act) + ",\"place\":" + NpcHandover.Q(place) +
                            ",\"doing\":" + NpcHandover.Q(doing) + ",\"same\":" + NpcHandover.B(same) + "}");
            // Reason: T2.04 needs a street worker with WorkKey so PathGoal is "work" (cooks schedule as tavern).
            NpcProfile cook = folk.Find(x => SocietySim.CanAct(x) && x.WorkKey != 0 &&
                                             (x.Occupation == "cook" || x.Occupation == "innkeeper" || x.Occupation == "merchant"));
            string walk = cook == null ? "no-work-key" : cook.Name + " PathGoal=" + NpcSchedule.PathGoal(cook) +
                         " WorkKey=" + cook.WorkKey;
            return p.Name + " @" + hour + " " + act + " / " + place + " same=" + same + " | " + walk;
        }

        /// <summary>Asks for 10 gold of the first resident's daily gift budget (25); what was spent must follow the save.</summary>
        static void CapTest()
        {
            NpcProfile p = Resident();
            if (p == null) { NpcHud.Say("Test cap: nobody", 4f); return; }
            string key = "gift|" + p.Region + "|" + p.Town + "|" + p.Name;
            int before = NpcDailyCap.Spent(key);
            int got = NpcDailyCap.Take(p, "gift", 10, 25, true);
            NpcHud.Say("Test cap: " + p.Name + " gift budget used " + before + " -> " + NpcDailyCap.Spent(key) + " (got " + got + " of 10)", 6f);
            NpcHandover.Dbg("H177", "test cap", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"before\":" + before + ",\"got\":" + got +
                            ",\"after\":" + NpcDailyCap.Spent(key) + ",\"day\":" + NpcProfileStore.CurrentDay() + "}");
        }

        /// <summary>A resident with a seat, a loan, a deed and a marked body is archived; the key's next owner starts fresh.</summary>
        static void RetireTest()
        {
            NpcProfile p = Resident();
            if (p == null) { NpcHud.Say("Test retire: nobody", 4f); return; }
            string key = p.Key;
            TownSim ts = NpcSimStore.Town(p.Region, p.Town);
            NpcSimStore.Life(p).Xp = 777;
            if (!ts.Council.Contains(key)) ts.Council.Add(key);
            ts.Loans.Add(new Loan { BorrowerKey = key, BorrowerName = p.Name, For = "a key move test", Principal = 1, Owed = 1, PerWeek = 1 });
            var plan = new ActivePlan { OwnerKey = key, OwnerName = p.Name, Region = p.Region, Town = p.Town, Own = true, Source = "test", Goal = "test the key move" };
            NpcHabits.State.OwnDeeds.Add(plan);
            NpcLedger.Started(plan);
            p.Status = "away";
            NpcProfileStore.Retire(p);
            var fresh = new NpcProfile { Key = key, Name = p.Name, Region = p.Region, Town = p.Town };
            int xp = NpcSimStore.Life(fresh).Xp;
            bool seat = ts.Council.Contains(key);
            int loans = ts.Loans.FindAll(x => x.BorrowerKey == key).Count, deeds = NpcHabits.State.OwnDeeds.FindAll(x => x.OwnerKey == key).Count;
            int events = NpcLedger.Of(key, 50).Count, keptXp = NpcSimStore.Life(p).Xp;
            ts.Loans.RemoveAll(x => x.For == "a key move test");
            // T1.17: the newcomer joins the store and someone opens a shop - loading the save made before must undo both.
            NpcProfileStore.All().Add(fresh);
            NpcProfile shop = NpcProfileStore.AllInTown(p.Region, p.Town).Find(x => !x.HasShop && x != fresh);
            if (shop != null) { shop.HasShop = true; shop.ShopName = "Test shop of " + shop.Name; }
            NpcProfileStore.Save();
            NpcHud.Say("Test retire: " + p.Name + " newcomer xp " + xp + " seat " + seat + " loans " + loans + " deeds " + deeds + " events " + events + "; archived xp " + keptXp, 8f);
            NpcHandover.Dbg("H176", "test retire", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"newXp\":" + xp + ",\"seat\":" + NpcHandover.B(seat) + ",\"loans\":" + loans +
                            ",\"deeds\":" + deeds + ",\"events\":" + events + ",\"archivedXp\":" + keptXp + ",\"archivedKey\":" + NpcHandover.Q(p.Key) + ",\"shop\":" + NpcHandover.Q(shop != null ? shop.Name : "") + "}");
        }
    }
}
// #endregion
