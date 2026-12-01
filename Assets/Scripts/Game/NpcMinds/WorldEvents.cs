// NPC Minds - watches what the player does in the world (crimes, kills, finished quests) so NPCs
// can hear about it, and adds neighbourly friendships/rivalries to the daily society simulation
using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Questing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using FullSerializer;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static class WorldEvents
    {
        static PlayerEntity hookedPlayer;
        static string lastKillName, lastKillDeed;
        static string lastKillPlace;
        static int lastKillCount;
        const float KillRange = 25f;            // bow range; farther kills were someone else's
        static bool hooked;

        public static void Hook()
        {
            if (hooked)
                return;
            hooked = true;
            EnemyDeath.OnEnemyDeath += OnEnemyDeath;
            QuestMachine.OnQuestEnded += OnQuestEnded;
            PlayerEnterExit.OnTransitionDungeonInterior += args =>
            {
                PlayerGPS gps = GameManager.Instance.PlayerGPS;
                if (gps != null && gps.CurrentLocation.Loaded)
                    NpcStoryLog.Add("travel", gps.CurrentLocation.Name, "You went down into the dungeon " + gps.CurrentLocation.Name + ".");
            };
        }

        /// <summary>Called every frame: PlayerEntity can be replaced on new game/load, so re-hook the crime event.</summary>
        public static void Tick()
        {
            if (!GameManager.HasInstance)
                return;
            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            if (pe == hookedPlayer)
                return;
            if (hookedPlayer != null)
                hookedPlayer.OnCrimeUpdate -= OnCrime;
            hookedPlayer = pe;
            if (pe != null)
                pe.OnCrimeUpdate += OnCrime;
        }

        static string PlaceName()
        {
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            if (gps == null)
                return "the wilds";
            if (gps.CurrentLocation.Loaded)
                return gps.CurrentLocation.Name;
            return "the wilds of " + gps.CurrentRegionName;
        }

        static TownState CurrentTown()
        {
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            if (gps == null || !gps.CurrentLocation.Loaded)
                return null;
            return NpcWorldStore.Town(gps.CurrentRegionName, gps.CurrentLocation.Name);
        }

        static void OnEnemyDeath(object sender, EventArgs e)
        {
            try
            {
                var death = sender as EnemyDeath;
                if (death == null)
                    return;
                NpcStreetViolence.OnDeath(death);
                var behaviour = death.GetComponent<DaggerfallEntityBehaviour>();
                if (behaviour == null || behaviour.Entity == null)
                    return;
                var enemy = behaviour.Entity as EnemyEntity;
                if (enemy == null || enemy.Team == MobileTeams.PlayerAlly)
                    return;
                // Reason: a foe that fell far from the player (to the watch, a helper, another monster) is not the player's kill.
                GameObject player = GameManager.Instance.PlayerObject;
                if (player != null && Vector3.Distance(player.transform.position, death.transform.position) > KillRange)
                    return;

                NpcCompanion.OnKill();
                string name = string.IsNullOrEmpty(enemy.Name) ? "a foe" : enemy.Name;
                NpcSenses.RecordKill(name);
                NpcSurroundings.OnKill(name);
                string place = PlaceName();
                // Reason: merge repeated kills so the deed log stays readable for the AI.
                if (name == lastKillName && place == lastKillPlace)
                {
                    lastKillCount++;
                    string merged = "slew " + lastKillCount + " " + name + " near " + place;
                    NpcWorldStore.ReplaceLastDeed(lastKillDeed, merged);
                    lastKillDeed = merged;
                }
                else
                {
                    lastKillName = name;
                    lastKillPlace = place;
                    lastKillCount = 1;
                    lastKillDeed = "slew a " + name + " near " + place;
                    NpcWorldStore.AddDeed(lastKillDeed);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("NPC Minds enemy death hook: " + ex.Message);
            }
        }

        static bool modCharge;

        /// <summary>
        /// A charge the mod itself brings (the watch called, a brawl death, a plan gone wrong). The caller records what really
        /// happened, so no onlooker "saw a crime" and no gossip says the stranger committed one.
        /// </summary>
        public static void Charge(PlayerEntity.Crimes crime)
        {
            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            modCharge = true;
            try { pe.CrimeCommitted = crime; }
            finally { modCharge = false; }
        }

        static void OnCrime(PlayerEntity.Crimes crime)
        {
            if (crime == PlayerEntity.Crimes.None || modCharge)
                return;
            string crimeName = crime.ToString().Replace('_', ' ').ToLowerInvariant();
            NpcWorldStore.AddDeed("was accused of " + crimeName + " in " + PlaceName());
            int hit = crime == PlayerEntity.Crimes.Murder || crime == PlayerEntity.Crimes.High_Treason ? -25 : -8;
            NpcWorldStore.AddGossip(CurrentTown(), "Word is the stranger committed " + crimeName + " here.", hit);
            NpcWitness.OnCrime(crime);
            lastKillName = null;
            NpcWorldStore.MarkDirty();
        }

        /// <summary>
        /// Background / microquest noise from other mods. Reason: Creator spawners and Random Little Quest
        /// short tasks end constantly and must not fill the player's lasting QuestsFailed record (audit R8).
        /// </summary>
        public static bool IsBackgroundQuest(string title, string questName)
        {
            return HasCreator(title) || HasCreator(questName) || IsMicroQuestNoise(title) ||
                   IsMicroQuestNoise(questName) || IsGameScript(title, questName);
        }

        // Reason: a new game began with the deed "abandoned or failed the task 'Tutorial'" and one failed quest on
        // the stranger's record - the game's own start-up scripts ("_TUTOR__", "_BRISIEN") end by themselves.
        static bool IsGameScript(string title, string questName)
        {
            return (!string.IsNullOrEmpty(questName) && questName[0] == '_') ||
                   (!string.IsNullOrEmpty(title) && title.IndexOf("the task 'Tutorial'", StringComparison.Ordinal) >= 0);
        }

        static bool HasCreator(string s)
        {
            return !string.IsNullOrEmpty(s) &&
                   s.IndexOf("Creator", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        static bool IsMicroQuestNoise(string s)
        {
            if (string.IsNullOrEmpty(s))
                return false;
            // Reason: RLQ and Locational micro-tasks are not the lasting deeds towns judge the stranger by.
            return s.IndexOf("Random Little Quest", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   s.IndexOf("Locational Events", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   s.IndexOf("Locational Rats", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>H256: Creator ends are ignored; failure count stays near real abandon deeds.</summary>
        public static string TestQuestRecord()
        {
            WorldState w = NpcWorldStore.World;
            if (w == null)
                return "no world";
            bool skip = IsBackgroundQuest("Random Little Quests Creator", "RLQCreator") &&
                        IsBackgroundQuest("Random Little Quest Test Strength", "") &&
                        !IsBackgroundQuest("Rats in the cellar", "NPCM0010");
            int noise = 0;
            if (w.Deeds != null)
                foreach (string d in w.Deeds)
                    if (d != null && IsBackgroundQuest(d, null) &&
                        (d.IndexOf("abandoned or failed the task", StringComparison.Ordinal) >= 0 ||
                         d.IndexOf("completed the task", StringComparison.Ordinal) >= 0))
                        noise++;
            bool ok = skip && noise == 0 && w.QuestsFailed <= w.QuestsDone + 8;
            NpcHandover.Dbg("H256", "quest record test", "{\"skip\":" + NpcHandover.B(skip) +
                ",\"failed\":" + w.QuestsFailed + ",\"done\":" + w.QuestsDone +
                ",\"noise\":" + noise + ",\"ok\":" + NpcHandover.B(ok) + "}");
            return "skip=" + skip + " failed=" + w.QuestsFailed + " done=" + w.QuestsDone +
                   " noise=" + noise + " ok=" + ok;
        }

        static void OnQuestEnded(Quest quest)
        {
            if (quest == null)
                return;
            try
            {
                string title = string.IsNullOrEmpty(quest.DisplayName) ? quest.QuestName : quest.DisplayName;
                if (IsBackgroundQuest(title, quest.QuestName))
                    return;
                bool success = quest.QuestSuccess;
                if (success) NpcWorldStore.World.QuestsDone++;
                else NpcWorldStore.World.QuestsFailed++;
                NpcWorldStore.AddDeed((success ? "completed the task '" : "abandoned or failed the task '") + title + "'");
                lastKillName = null;

                NpcPlan.OnQuestEnded(quest.QuestName, success);
                NpcCrisis.OnQuestEnded(quest.QuestName, success);
                NpcRival.OnQuestEnded(quest.QuestName, success);
                QuestGiverLink link = NpcWorldStore.FindQuest(quest.QuestName);
                if (link != null)
                {
                    NpcProfile giver = NpcProfileStore.FindByKey(link.NpcKey);
                    if (giver != null)
                    {
                        NpcProfileStore.AddMemory(giver, success
                            ? "The player finished the job I gave them: " + link.Title + "."
                            : "The player failed the job I gave them: " + link.Title + ".");
                        giver.Disposition = Mathf.Clamp(giver.Disposition + (success ? 15 : -10), -100, 100);
                        NpcSaga.OnQuestEnded(giver, link.Title, success);
                        NpcJobs.Ended(giver);
                        if (!NpcNeeds.Ended(giver, quest.QuestName, success, link.Title))
                            NpcWorldStore.Record(NpcWorldStore.Town(giver.Region, giver.Town), (success ? "The stranger finished " : "The stranger failed ") +
                                                 giver.Name + "'s job: " + link.Title + ".");
                        NpcWorldStore.AddGossip(NpcWorldStore.Town(giver.Region, giver.Town),
                            giver.Name + (success ? " praises the stranger who solved '" : " complains the stranger let them down on '") + link.Title + "'.",
                            success ? 4 : -3);
                        NpcProfileStore.MarkDirty();
                    }
                }
                NpcWorldStore.MarkDirty();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("NPC Minds quest end hook: " + ex.Message);
            }
        }

        // Reason (T1.21): each line is told as fact, so each one really does what it says - the relation it names,
        // gold that moves ({2} = amount), a sickness that keeps them in. "Helped through a hard illness" (nobody was
        // ill) and "got news from distant family" (nothing came) had no effect and were removed.
        static readonly string[] PairEvents =
        {
            "{0} and {1} were seen arguing loudly in the street.|rival",
            "{0} and {1} have become good friends.|friend",
            "{0} came to blows with {1} at the tavern.|enemy",
            "{0} lent {1} {2} gold.|lend",
            "{0} and {1} made peace after an old quarrel.|peace",
            "{0} accused {1} of cheating at dice.|rival",
        };

        static readonly string[] SoloEvents =
        {
            "{0} fell ill and is staying in bed for a few days.|ill", "{0} lost {2} gold in a bad trade.|loss",
            "{0} had a stroke of luck at the market and made {2} gold.|luck", "{0} was robbed of {2} gold on the road.|robbed",
            "{0} has been working late every night.|late",
        };

        /// <summary>One day of neighbourly life: friendships and rivalries that later drive fights and courtship.</summary>
        public static void Neighbours(TownState t, List<NpcProfile> folk, System.Random rng, EventBudget budget)
        {
            if (!NpcMindsConfig.Settings.LifeBetweenVisits || folk.Count == 0 || rng.NextDouble() > 0.35)
                return;
            NpcProfile a = folk[rng.Next(folk.Count)];
            if (!SocietySim.CanAct(a) || !budget.Take())
                return;
            if (folk.Count >= 2 && rng.NextDouble() < 0.7)
            {
                NpcProfile b = folk[rng.Next(folk.Count)];
                if (b == a || !SocietySim.CanAct(b) || a.Spouse == b.Name)
                    return;
                string[] parts = PairEvents[rng.Next(PairEvents.Length)].Split('|');
                int gold = 0;
                if (!PairEffect(parts[1], a, b, rng, out gold))
                    return;
                string text = string.Format(parts[0], a.Name, b.Name, gold);
                NpcWorldStore.AddEvent(t, text);
                NpcProfileStore.AddMemory(a, "Town life: " + text);
                NpcProfileStore.AddMemory(b, "Town life: " + text);
                Logged(parts[1], a, b, gold);
            }
            else
            {
                string[] parts = SoloEvents[rng.Next(SoloEvents.Length)].Split('|');
                int gold = 0;
                if (!SoloEffect(parts[1], a, rng, out gold))
                    return;
                string text = string.Format(parts[0], a.Name, "", gold);
                NpcWorldStore.AddEvent(t, text);
                NpcProfileStore.AddMemory(a, "Town life: " + text);
                Logged(parts[1], a, null, gold);
            }
        }

        /// <summary>Makes a pair event true; false when it cannot be (no coin to lend, no quarrel to end).</summary>
        static bool PairEffect(string kind, NpcProfile a, NpcProfile b, System.Random rng, out int gold)
        {
            gold = 0;
            switch (kind)
            {
                case "lend":
                    gold = Mathf.Min(a.Gold / 3, 10 + rng.Next(21));
                    if (gold < 5)
                        return false;
                    a.Gold -= gold;
                    b.Gold += gold;
                    // Reason: the borrower owes the lender - "debtor" on both sides made the lender owe too.
                    NpcProfileStore.SetRelation(b, "debtor", a.Name);
                    ShiftPair("lend", a, b);
                    return true;
                case "peace":
                    string quarrel = ": " + b.Name;
                    if (!a.Relations.Exists(r => (r.StartsWith("rival") || r.StartsWith("enemy")) && r.EndsWith(quarrel)))
                        return false;
                    kind = "friend";
                    break;
            }
            NpcProfileStore.SetRelation(a, kind, b.Name);
            NpcProfileStore.SetRelation(b, kind, a.Name);
            // Reason: F-neighbour-ties — pair labels alone left TiesRich flat (court/fight use rich dims).
            ShiftPair(kind, a, b);
            return true;
        }

        /// <summary>F-neighbour-ties: friend/rival/lend/peace deepen TiesRich both ways.</summary>
        static void ShiftPair(string kind, NpcProfile a, NpcProfile b)
        {
            if (kind == "friend" || kind == "peace")
            {
                NpcTiesRich.Shift(a, b, 8, 6, 2, 0, 0, 1, "neighbour friend");
                NpcTiesRich.Shift(b, a, 8, 6, 2, 0, 0, 1, "neighbour friend");
            }
            else if (kind == "rival")
            {
                NpcTiesRich.Shift(a, b, -8, -6, 0, 8, 0, 0, "neighbour rival");
                NpcTiesRich.Shift(b, a, -8, -6, 0, 8, 0, 0, "neighbour rival");
            }
            else if (kind == "lend")
            {
                NpcTiesRich.Shift(b, a, 4, 8, 1, 0, 0, 6, "they lent me coin");
                NpcTiesRich.Shift(a, b, 2, 3, 1, 0, 0, 2, "I lent them coin");
            }
        }

        /// <summary>F-neighbour-ties heal: run PairEffect for a chosen kind.</summary>
        public static bool ApplyNeighbour(string kind, NpcProfile a, NpcProfile b, System.Random rng)
        {
            int gold;
            return PairEffect(kind, a, b, rng ?? new System.Random(1), out gold);
        }

        /// <summary>Makes a solo event true: the sickness keeps them in, the gold really comes or goes, late work tires.</summary>
        static bool SoloEffect(string kind, NpcProfile a, System.Random rng, out int gold)
        {
            gold = 0;
            LifeState l = NpcSimStore.Life(a);
            switch (kind)
            {
                case "ill":
                    a.Status = "injured";
                    a.StatusUntilDay = NpcWorldStore.Today() + 2 + rng.Next(2);
                    return true;
                case "loss":
                case "robbed":
                    gold = Mathf.Min(a.Gold / (kind == "loss" ? 3 : 2), (kind == "loss" ? 10 : 15) + rng.Next(21));
                    if (gold < 3)
                        return false;
                    a.Gold -= gold;
                    if (kind == "robbed")
                        NpcFeelings.Feel(a, 0, 15, 15, 5, 0, "I was robbed on the road");
                    return true;
                case "luck":
                    gold = NpcEconomy.Pay(a.Region, a.Town, 10 + rng.Next(21));
                    if (gold <= 0)
                        return false;
                    a.Gold += gold;
                    return true;
                default:
                    l.Xp += 2;
                    // Reason: D21 - working late is practice at the trade like any day's work.
                    NpcSkills.Practice(a, l);
                    l.Energy = Mathf.Max(0, l.Energy - 15);
                    return true;
            }
        }

        static void Logged(string kind, NpcProfile a, NpcProfile b, int gold)
        {
            // #region agent log
            NpcHandover.Dbg("H182", "town life effect", "{\"kind\":" + NpcHandover.Q(kind) + ",\"a\":" + NpcHandover.Q(a.Name) + ",\"b\":" + NpcHandover.Q(b != null ? b.Name : "") +
                            ",\"gold\":" + gold + ",\"aGold\":" + a.Gold + ",\"status\":" + NpcHandover.Q(a.Status) + ",\"until\":" + a.StatusUntilDay + "}");
            // #endregion
        }
    }
}