// #region agent log
// Test helper: chords only (Ctrl / Alt / Shift). Plain F6, F7, F8 and F9 are the player's own keys.
using System.Collections.Generic;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.Utility;
using UnityEngine;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using FullSerializer;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;
namespace NpcMinds
{
    public static class NpcTestWarp
    {
        public static bool Ambition;
        public static void Tick()
        {
            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            bool alt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
            // Reason: Ctrl+Alt+Shift+F4 is T2.05 food sale in NpcTestKeys - must not steal it as send-abroad.
            if (Input.GetKeyDown(KeyCode.F4) && ctrl && shift && !alt && DaggerfallUI.UIManager.TopWindow == DaggerfallUI.Instance.DaggerfallHUD)
            {
                // Ctrl+Shift+F4: one free resident leaves for the nearest real town of ANOTHER region (the move itself is real).
                PlayerGPS gps = GameManager.Instance.PlayerGPS;
                TownState t = NpcWorldStore.Town(gps.CurrentRegionName, gps.CurrentLocation.Name);
                TownSim ts = NpcSimStore.Town(t.Region, t.Town);
                List<NpcProfile> folk = NpcProfileStore.AllInTown(t.Region, t.Town);
                NpcProfile who = folk.Find(x => NpcMigration.CanLeave(x, ts));
                NpcWorldMap.Town to = NpcWorldMap.Near(t.Region, t.Town, 400, 400).Find(x => x.Region != t.Region);
                if (who != null && to != null)
                {
                    NpcMigration.Go(who, t, to, "they want to see more of the world", NpcProfileStore.CurrentDay(), folk);
                    NpcHud.Say("Test: " + who.Name + " leaves for " + NpcWorldMap.Label(to, t.Region), 4f);
                }
                NpcHandover.Dbg("H106", "test send abroad", "{\"who\":" + NpcHandover.Q(who != null ? who.Name : "") + ",\"to\":" + NpcHandover.Q(to != null ? to.Name + "/" + to.Region : "") + "}");
                return;
            }
            if (Input.GetKeyDown(KeyCode.F7) && ctrl && !shift && (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt)) &&
                DaggerfallUI.UIManager.TopWindow == DaggerfallUI.Instance.DaggerfallHUD)
            {
                NpcTestWarpActs.RewardTest();
                return;
            }
            if (Input.GetKeyDown(KeyCode.F7) && ctrl && DaggerfallUI.UIManager.TopWindow == DaggerfallUI.Instance.DaggerfallHUD)
            {
                // Ctrl+F7: bring test (T1.09); Ctrl+Shift+F7: the nearest walker, backed, tries for their dream now (T1.25).
                if (shift)
                {
                    // Ctrl+Alt+Shift+F7: a dreamer of revenge on a rival (one who has a rival or enemy first).
                    // Reason: reuse Tick()'s alt - a nested bool alt is CS136 under C# 5.
                    NpcProfile p = alt ? null : NpcTestWarpActs.Nearest();
                    if (p == null)
                        foreach (NpcProfile q in NpcProfileStore.AllInTown(GameManager.Instance.PlayerGPS.CurrentRegionName, GameManager.Instance.PlayerGPS.CurrentLocation.Name))
                        {
                            if (string.IsNullOrEmpty(q.Goal) || !NpcAgentTick.CanBegin(q) || (alt && !q.Goal.ToLowerInvariant().Contains("rival")))
                                continue;
                            int score = q.GoalProgress + (alt && NpcLife.HasTarget(q) ? 1000 : 0);
                            int best = p == null ? -1 : p.GoalProgress + (alt && NpcLife.HasTarget(p) ? 1000 : 0);
                            if (score > best)
                                p = q;
                        }
                    string tried = p != null ? NpcLife.TryNow(p, NpcWorldStore.Town(p.Region, p.Town), true) : "";
                    NpcHud.Say("Test dream: " + (p != null ? p.Name + " (" + p.Goal + ") " + tried : "nobody near"), 5f);
                    NpcHandover.Dbg("H170", "test dream", "{\"npc\":" + NpcHandover.Q(p != null ? p.Name : "") + ",\"tried\":" + NpcHandover.Q(tried) + "}");
                }
                else
                    NpcTestWarpActs.BringTest();
                return;
            }
            // Reason: !shift so Ctrl+Shift+F4 stays send-abroad; !alt so Ctrl+Alt+Shift+F4 reaches food sale.
            // Reason: T5.14/T5.15 - Ctrl+Alt+F4 officials + customs (ctrl+F4 without alt stays send-abroad).
            if (Input.GetKeyDown(KeyCode.F4) && ctrl && alt && !shift && DaggerfallUI.UIManager.TopWindow == DaggerfallUI.Instance.DaggerfallHUD)
            {
                PlayerGPS gpsO = GameManager.Instance.PlayerGPS;
                TownState tO = NpcWorldStore.Town(gpsO.CurrentRegionName, gpsO.CurrentLocation.Name);
                TownSim tsO = NpcSimStore.Town(tO.Region, tO.Town);
                var folkO = NpcProfileStore.AllInTown(tO.Region, tO.Town);
                int dayO = NpcWorldStore.Today();
                NpcHud.Say("Test official: " + NpcOfficial.TestOfficial(tO, tsO, folkO, dayO) +
                           " | customs: " + NpcCustoms.TestCustoms(tO, tsO, dayO) +
                           " | politics: " + NpcOfficial.TestPolitics(tO, tsO, folkO, dayO), 12f);
                return;
            }
            if (Input.GetKeyDown(KeyCode.F4) && ctrl && !shift && !alt && DaggerfallUI.UIManager.TopWindow == DaggerfallUI.Instance.DaggerfallHUD)
            {
                // Ctrl+F4: the daily dice for "someone wants to build" always pass (the other rules still apply).
                Ambition = !Ambition;
                NpcHud.Say("Test: building ambition " + (Ambition ? "forced" : "normal"), 3f);
                NpcHandover.Dbg("H103", "test ambition", "{\"on\":" + NpcHandover.B(Ambition) + "}");
                return;
            }
            // Reason: TopWindow is often null on the plain HUD - requiring == DaggerfallHUD blocked the chord.
            var topTw = DaggerfallUI.UIManager.TopWindow;
            bool onHudTw = topTw == null || topTw == DaggerfallUI.Instance.DaggerfallHUD || topTw is DaggerfallHUD;
            if (Input.GetKeyDown(KeyCode.F12) && ctrl && shift && (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt)) &&
                onHudTw)
            {
                // Reason: living-society regression chord lives in NpcSocietyChord (500-line cap).
                NpcHud.Say(NpcSocietyChord.Run(), 18f);
                return;
            }
            if (Input.GetKeyDown(KeyCode.F12) && ctrl && DaggerfallUI.UIManager.TopWindow == DaggerfallUI.Instance.DaggerfallHUD)
            {
                NpcTestWarpActs.FightTest(Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift),
                          Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt));
                return;
            }
            if (Input.GetKeyDown(KeyCode.F12) && shift && DaggerfallUI.UIManager.TopWindow == DaggerfallUI.Instance.DaggerfallHUD)
            {
                NpcTestWarpActs.NeedTest();
                return;
            }
            // Reason: plain F12 is the player's key (it frees the pointer for the HUD); only F12 with Ctrl or Shift is a test.
            if (Input.GetKeyDown(KeyCode.F8) && ctrl && DaggerfallUI.UIManager.TopWindow == DaggerfallUI.Instance.DaggerfallHUD)
            {
                // Reason: Ctrl+Alt+Shift+F8 was kill-near; peer-loan verify (T5.03) needs a free chord - kill stays Ctrl+Shift+F8.
                if (alt && shift)
                {
                    PlayerGPS gps = GameManager.Instance.PlayerGPS;
                    TownState t = NpcWorldStore.Town(gps.CurrentRegionName, gps.CurrentLocation.Name);
                    var folk = NpcProfileStore.AllInTown(t.Region, t.Town);
                    NpcHud.Say("Test peer loan: " + NpcPeerLoan.TestDue(t, folk, NpcWorldStore.Today()), 8f);
                    return;
                }
                // Ctrl+F8 captive; +Shift fill foes; +Alt dungeon.
                if (alt) NpcTestWarpActs.GoDungeon();
                else NpcTestWarpActs.CaptiveTest(shift);
                return;
            }
            // Reason: Windows closes Alt+F4; F5=CharacterSheet, F6=Inventory, F9=QuickSave, F11=QuickLoad.
            // Reason: plain F8 used to warp into a building and could fire with PrintScreen. It is gone.
            // Reason: day-skip is Ctrl+Alt(+Shift)+End so vanilla never steals the key.
            if (Input.GetKeyDown(KeyCode.End) && ctrl && alt &&
                DaggerfallUI.UIManager.TopWindow == DaggerfallUI.Instance.DaggerfallHUD)
            {
                int days = shift ? 5 : 1;
                DaggerfallUnity.Instance.WorldTime.Now.RaiseTime(days * 86400);
                GameManager.Instance.PlayerEntity.SetFatigue(GameManager.Instance.PlayerEntity.MaxFatigue);
                NpcHandover.Dbg("H108", "test skip days", "{\"days\":" + days + "}");
                NpcHud.Say("Skip " + days + "d" + (!shift ? (": " + NpcWorldSim.TestRemote(NpcWorldStore.Today())) : ""), 8f);
                return;
            }
            // Reason: F1 gathering/dispute; F2 justice/petition; F3 orgs/apprentice (F7 already used by T1.14).
            if (Input.GetKeyDown(KeyCode.F1) && ctrl && alt && DaggerfallUI.UIManager.TopWindow == DaggerfallUI.Instance.DaggerfallHUD)
            {
                PlayerGPS gps1 = GameManager.Instance.PlayerGPS;
                TownState t1 = NpcWorldStore.Town(gps1.CurrentRegionName, gps1.CurrentLocation.Name);
                TownSim ts1 = NpcSimStore.Town(t1.Region, t1.Town);
                var folk1 = NpcProfileStore.AllInTown(t1.Region, t1.Town);
                if (shift)
                    NpcHud.Say("Test dispute: " + NpcDispute.TestMediate(t1, folk1, NpcWorldStore.Today()), 8f);
                else
                    NpcHud.Say("Test gathering: " + NpcGathering.TestWedding(t1, ts1, folk1, NpcWorldStore.Today()), 8f);
                return;
            }
            if (Input.GetKeyDown(KeyCode.F2) && ctrl && alt && DaggerfallUI.UIManager.TopWindow == DaggerfallUI.Instance.DaggerfallHUD)
            {
                PlayerGPS gps2 = GameManager.Instance.PlayerGPS;
                TownState t2 = NpcWorldStore.Town(gps2.CurrentRegionName, gps2.CurrentLocation.Name);
                TownSim ts2 = NpcSimStore.Town(t2.Region, t2.Town);
                var folk2 = NpcProfileStore.AllInTown(t2.Region, t2.Town);
                if (shift)
                    NpcHud.Say("Test justice: " + NpcJustice.TestCase(t2, ts2, folk2, NpcWorldStore.Today()), 8f);
                else
                    NpcHud.Say("Test petition: " + NpcCollective.TestPetition(t2, ts2, folk2, NpcWorldStore.Today()), 8f);
                return;
            }
            if (Input.GetKeyDown(KeyCode.F3) && ctrl && alt && DaggerfallUI.UIManager.TopWindow == DaggerfallUI.Instance.DaggerfallHUD)
            {
                PlayerGPS gps3 = GameManager.Instance.PlayerGPS;
                TownState t3 = NpcWorldStore.Town(gps3.CurrentRegionName, gps3.CurrentLocation.Name);
                var folk3 = NpcProfileStore.AllInTown(t3.Region, t3.Town);
                // Reason: T6.02 - Shift+F3 was apprentice (verified); trade market needs this free chord.
                if (shift)
                    NpcHud.Say("Test trade market: " + NpcTradeRoute.TestShortageImport(), 8f);
                else
                {
                    TownSim ts3 = NpcSimStore.Town(t3.Region, t3.Town);
                    NpcHud.Say("Test orgs: " + NpcInstitution.TestSync(t3, ts3, folk3, NpcWorldStore.Today()), 8f);
                }
                return;
            }
            // Reason: T5.12/T5.13 - Ctrl+Alt+F6 maintain; Ctrl+Alt+Shift+F6 fire (plain F6 still warps).
            if (Input.GetKeyDown(KeyCode.F6) && ctrl && alt && DaggerfallUI.UIManager.TopWindow == DaggerfallUI.Instance.DaggerfallHUD)
            {
                PlayerGPS gps6 = GameManager.Instance.PlayerGPS;
                TownState t6 = NpcWorldStore.Town(gps6.CurrentRegionName, gps6.CurrentLocation.Name);
                TownSim ts6 = NpcSimStore.Town(t6.Region, t6.Town);
                var folk6 = NpcProfileStore.AllInTown(t6.Region, t6.Town);
                if (shift)
                    NpcHud.Say("Test fire: " + NpcFire.TestFire(t6, ts6, folk6, NpcWorldStore.Today()), 8f);
                else
                    NpcHud.Say("Test maintain: " + NpcMaintain.TestMaintain(t6, ts6, folk6, NpcWorldStore.Today()), 8f);
                return;
            }
            if (Input.GetKeyDown(KeyCode.F9) && ctrl && alt && DaggerfallUI.UIManager.TopWindow == DaggerfallUI.Instance.DaggerfallHUD)
            {
                PlayerGPS gps9 = GameManager.Instance.PlayerGPS;
                TownState t9 = NpcWorldStore.Town(gps9.CurrentRegionName, gps9.CurrentLocation.Name);
                var folk9 = NpcProfileStore.AllInTown(t9.Region, t9.Town);
                if (shift)
                    NpcHud.Say("Test ailment: " + NpcAilment.TestHurt(t9, folk9, NpcWorldStore.Today()), 8f);
                else
                    NpcHud.Say("Test contagion: " + NpcContagion.TestSpread(t9, folk9, NpcWorldStore.Today()), 8f);
                return;
            }
            // Reason: plain F6 is Inventory, plain F7 stepped the clock, plain F9 is QuickSave.
            // Those warps wrote "Test warp: no walkers nearby." into the message box during play. They are gone.
            if (NpcTestVisit.Tick(ctrl, alt) || NpcTestKeys.Tick(ctrl))
                return;
        }
    }
}
