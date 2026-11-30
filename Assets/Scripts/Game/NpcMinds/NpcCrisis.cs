// NPC Minds - when a town is in trouble. Bandits raid it (fight them beside the watch, or the town is sacked),
// plague spreads (the healer needs a cure fetched from a dungeon), a fire takes someone's home, or famine
// doubles the price of food. Everyone talks about it, and what the player does is remembered.
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Utility;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using FullSerializer;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game.Player;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace NpcMinds
{
    public class Crisis
    {
        public string Region = "", Town = "", Kind = "", QuestName = "", Victim = "";
        public string VictimKey = "";            // T5.13 - fire victim identity (name alone can collide)
        public int StartDay, EndDay, Wave;
        public int Severity;                    // T5.13 - blaze left (0 = out)
        public int Fought;                      // T5.13 - residents who fought the fire
        public bool Over;
    }

    public static class NpcCrisis
    {
        public const string Raid = "raid", Plague = "plague", Fire = "fire", Famine = "famine";
        const double StartChance = 0.006;
        const int Waves = 2;
        const float CheckSeconds = 3f;

        static readonly List<GameObject> raiders = new List<GameObject>();
        static float nextCheck;

        static List<Crisis> All { get { return NpcWorldStore.World.Crises; } }

        public static Crisis In(string region, string town)
        {
            return All.Find(c => !c.Over && c.Town == town && c.Region == region);
        }

        /// <summary>One day of town life: a crisis may begin, spread, or run its course.</summary>
        public static void Day(TownState t, List<NpcProfile> folk, int day, System.Random rng)
        {
            Crisis c = In(t.Region, t.Town);
            if (c == null)
            {
                if (folk.Count >= 4 && rng.NextDouble() < StartChance)
                    Begin(t, folk, day, rng);
                return;
            }
            if (c.Kind == Plague)
                foreach (NpcProfile p in folk)
                    if (SocietySim.CanAct(p) && rng.NextDouble() < 0.08)
                    {
                        bool dies = NpcMindsConfig.Settings.AllowDeaths && !p.Protected && rng.NextDouble() < 0.04;
                        if (dies)
                        {
                            p.Status = "dead";
                            p.StatusUntilDay = -1;
                            NpcWorldStore.AddEvent(t, p.Name + " died of the plague.");
                            NpcFeelings.Mourn(p, folk);
                        }
                        else
                        {
                            // Reason: T5.05 - plague seeds a real illness ailment so contagion and care can follow.
                            NpcAilment.Strike(p, day, "illness", 2);
                            NpcWorldStore.AddEvent(t, p.Name + " fell sick with the plague.");
                        }
                    }
            // Reason: T5.13 - residents fight the blaze day by day until quenched or time runs out.
            if (c.Kind == Fire && !c.Over)
                NpcFire.Day(t, NpcSimStore.Town(t.Region, t.Town), c, folk, day, rng);
            if (c.Over)
                return;
            if (day >= c.EndDay)
                RunsOut(t, c, folk, rng);
        }

        /// <summary>Ends any open crisis in this town (tests).</summary>
        public static void EndInTown(string region, string town)
        {
            foreach (Crisis c in All)
                if (c != null && !c.Over && c.Region == region && c.Town == town)
                    c.Over = true;
        }

        /// <summary>Starts this kind of crisis now because someone said it is coming. False when the town already has one.</summary>
        public static bool Start(string region, string town, string kind)
        {
            TownState t = NpcWorldStore.Town(region, town);
            List<NpcProfile> folk = NpcProfileStore.AllInTown(region, town);
            // Reason: raids never start (no fighting inside towns), so nobody may announce one as coming.
            if (t == null || kind == Raid || In(region, town) != null || folk.Count == 0)
                return false;
            Begin(t, folk, NpcWorldStore.Today(), new System.Random(), kind);
            return true;
        }

        static void Begin(TownState t, List<NpcProfile> folk, int day, System.Random rng, string kind = null)
        {
            string[] kinds = { Plague, Fire, Famine };
            if (kind == Raid)
                return;
            var c = new Crisis { Region = t.Region, Town = t.Town, Kind = kind ?? kinds[rng.Next(kinds.Length)], StartDay = day };
            // Reason: only someone living in town now can lose a home; the dead and the gone would come back through "away".
            List<NpcProfile> homes = folk.FindAll(x => SocietySim.CanAct(x) && !x.Protected);
            if (c.Kind == Fire && homes.Count == 0)
                c.Kind = Famine;
            string text;
            switch (c.Kind)
            {
                case Raid:
                    c.EndDay = day + 2;
                    text = "Bandits are gathering outside " + t.Town + " - they mean to raid the town!";
                    break;
                case Plague:
                    c.EndDay = day + 12;
                    text = "Plague has come to " + t.Town + ". The sick fill the temple and the healers are desperate for a cure.";
                    break;
                case Fire:
                    NpcProfile victim = homes[rng.Next(homes.Count)];
                    c.Victim = victim.Name;
                    c.VictimKey = victim.Key;
                    c.EndDay = day + 4;
                    victim.Status = "away";
                    victim.StatusUntilDay = day + 3;
                    victim.AwayPlace = "staying with family after the fire";
                    NpcFeelings.Feel(victim, 0, 0, 20, 45, 0, "my home burned down");
                    NpcProfileStore.AddMemory(victim, "Fire took my home and almost everything I owned.");
                    text = "Fire! " + victim.Name + "'s home is burning - the town must fight it.";
                    NpcFire.OnStart(t, NpcSimStore.Town(t.Region, t.Town), c, victim, folk, day);
                    break;
                default:
                    c.EndDay = day + 12;
                    text = "Famine grips " + t.Town + ": the harvest failed and food costs twice what it did.";
                    break;
            }
            All.Add(c);
            NpcWorldStore.Record(t, text);
            NpcWorldStore.AddNews(t.Region, t.Town, text);
        }

        /// <summary>Nobody stopped it: the crisis leaves its mark.</summary>
        static void RunsOut(TownState t, Crisis c, List<NpcProfile> folk, System.Random rng)
        {
            Clear();
            switch (c.Kind)
            {
                case Raid:
                    foreach (NpcProfile p in folk)
                        if (SocietySim.CanAct(p) && rng.NextDouble() < 0.3)
                        {
                            p.Gold = p.Gold / 3;
                            NpcProfileStore.AddMemory(p, "Bandits sacked the town and took most of what I had.");
                        }
                    NpcWorldStore.Record(t, "Bandits sacked " + t.Town + ". Nobody stood against them.");
                    t.Standing -= 2;
                    break;
                case Plague:
                    NpcWorldStore.Record(t, "The plague in " + t.Town + " finally burned itself out, leaving empty chairs at many tables.");
                    break;
                case Famine:
                    NpcWorldStore.Record(t, "The famine in " + t.Town + " is over - the new harvest came in.");
                    break;
                case Fire:
                    // Reason: T5.13 - Quench marks Over; call before we force the flag.
                    if (!c.Over)
                        NpcFire.Quench(t, NpcSimStore.Town(t.Region, t.Town), c, folk, NpcWorldStore.Today());
                    break;
                default:
                    NpcWorldStore.Record(t, c.Victim + " is rebuilding after the fire.");
                    break;
            }
            c.Over = true;
        }

        /// <summary>During a raid, the bandits attack when the player is in the streets - the watch fights beside them.</summary>
        public static void Tick()
        {
            GameManager gm = GameManager.Instance;
            if (GameManager.IsGamePaused || gm.PlayerObject == null || Time.realtimeSinceStartup < nextCheck)
                return;
            nextCheck = Time.realtimeSinceStartup + CheckSeconds;
            PlayerGPS gps = gm.PlayerGPS;
            Crisis c = gps.CurrentLocation.Loaded ? In(gps.CurrentRegionName, gps.CurrentLocation.Name) : null;
            // Reason: no fighting inside towns - a raid left over in a save ends quietly.
            if (c != null && c.Kind == Raid)
                c.Over = true;
            if (c == null || c.Kind != Raid || c.Over)
            {
                Clear();
                return;
            }
            // Reason: outdoor foes go inactive while the player is in a building; that is not the same as beaten.
            if (gm.PlayerEnterExit.IsPlayerInside || NpcSession.Current != null)
                return;
            raiders.RemoveAll(r => r == null || !r.activeInHierarchy);
            if (raiders.Count > 0)
                return;
            if (c.Wave > 0 && c.Wave >= Waves)
            {
                Repelled(c);
                return;
            }
            if (c.Wave > 0 || !gm.AreEnemiesNearby())
                SpawnWave(c);
        }

        static void SpawnWave(Crisis c)
        {
            int level = GameManager.Instance.PlayerEntity.Level;
            // Reason: raiders count against the same cap as every other mod foe; with no room the wave waits for the next check.
            int count = NpcFoeBalance.Count(MobileTypes.Barbarian, Mathf.Clamp(2 + level / 5 + c.Wave, 2, 6));
            if (count == 0)
                return;
            MobileTypes[] types = { MobileTypes.Rogue, MobileTypes.Barbarian, MobileTypes.Thief, MobileTypes.Archer };
            for (int i = 0; i < count; i++)
                Spawn(types[UnityEngine.Random.Range(0, types.Length)], false);
            for (int i = 0; i < 2; i++)
                Spawn(MobileTypes.Knight, true);
            c.Wave++;
            NpcHud.Say(c.Wave == 1 ? "Raiders! Bandits storm into " + c.Town + " - the watch rushes to meet them!"
                                                : "More bandits pour in - this is the last of them!", 6f);
        }

        static void Spawn(MobileTypes type, bool watch)
        {
            GameObject[] gos = GameObjectHelper.CreateFoeGameObjects(Vector3.zero, type, 1, MobileReactions.Hostile, null, watch);
            if (gos == null || gos.Length == 0)
                return;
            GameObject go = gos[0];
            go.name = watch ? "NpcMinds Watch" : "NpcMinds Raider";
            var serial = go.GetComponent<DaggerfallWorkshop.Game.Serialization.SerializableEnemy>();
            if (serial != null)
                UnityEngine.Object.DestroyImmediate(serial);
            if (watch)
            {
                DaggerfallEntityBehaviour b = go.GetComponent<DaggerfallEntityBehaviour>();
                if (b != null && b.Entity != null)
                    b.Entity.Name = "Watchman " + NpcNames.Fresh(false);
            }
            else
            {
                raiders.Add(go);
                NpcFoeBalance.Track(gos);
            }
            NpcAttackNotice.Ours(gos);
            var spawner = new GameObject("NpcMinds Raid Spawner").AddComponent<FoeSpawner>();
            spawner.LineOfSightCheck = false;
            spawner.MinDistance = watch ? 3f : 8f;
            spawner.MaxDistance = watch ? 8f : 20f;
            spawner.SetFoeGameObjects(gos);
        }

        static void Repelled(Crisis c)
        {
            c.Over = true;
            TownState t = NpcWorldStore.Town(c.Region, c.Town);
            int reward = 60 + 20 * GameManager.Instance.PlayerEntity.Level;
            GameManager.Instance.PlayerEntity.GoldPieces += reward;
            t.Standing += 8;
            foreach (NpcProfile p in NpcProfileStore.AllInTown(c.Region, c.Town))
                if (p.Status != "dead")
                {
                    p.Disposition = Mathf.Clamp(p.Disposition + 8, -100, 100);
                    NpcProfileStore.AddMemory(p, "The stranger fought off the bandits who raided our town.");
                }
            NpcWorldStore.Record(t, "The stranger stood with the watch and drove the raiders out of " + c.Town + "!");
            NpcWorldStore.AddDeed("saved " + c.Town + " from a bandit raid");
            NpcWorldStore.AddNews(c.Region, c.Town, "A stranger saved " + c.Town + " from bandits.");
            NpcHud.Say("The raid is over - " + c.Town + " is saved! The town elders reward you with " + reward + " gold.", 7f);
            NpcProfileStore.MarkDirty();
            NpcWorldStore.MarkDirty();
        }

        /// <summary>During a plague, talking to the town's healer starts the hunt for a cure.</summary>
        public static string OnTalk(NpcProfile p)
        {
            Crisis c = In(p.Region, p.Town);
            bool healer = p.Occupation == "priest" || p.Occupation == "herbalist" || p.Occupation == "alchemist";
            if (c == null || c.Kind != Plague || !healer || c.QuestName.Length > 0 || !NpcMindsConfig.Settings.AllowQuests ||
                QuestForge.CountActive() >= QuestForge.MaxActiveQuests)
                return "";
            QuestForge.LastQuestName = "";
            string title = QuestForge.TryStart(p, new QuestRequest
            {
                Kind = "retrieve", Title = "A Cure for " + c.Town,
                Brief = "The plague is killing us. The herb that cures it grows only in a cursed place - bring it back, I beg you.",
                Success = "The cure! You have saved " + c.Town + ".",
            });
            if (title == null)
                return "";
            c.QuestName = QuestForge.LastQuestName;
            NpcWorldStore.MarkDirty();
            return "(Quest started: " + title + ". Bring back the cure and the plague ends.)";
        }

        public static void OnQuestEnded(string questName, bool success)
        {
            Crisis c = All.Find(x => !x.Over && x.QuestName.Length > 0 && x.QuestName == questName);
            if (c == null)
                return;
            if (!success)
            {
                c.QuestName = "";
                return;
            }
            c.Over = true;
            TownState t = NpcWorldStore.Town(c.Region, c.Town);
            t.Standing += 8;
            foreach (NpcProfile p in NpcProfileStore.AllInTown(c.Region, c.Town))
            {
                if (p.Status == "injured")
                    p.StatusUntilDay = NpcProfileStore.CurrentDay();
                if (p.Status != "dead")
                    NpcProfileStore.AddMemory(p, "The stranger brought the cure that ended the plague.");
            }
            NpcWorldStore.Record(t, "The stranger brought back the cure - the plague in " + c.Town + " is over!");
            NpcWorldStore.AddDeed("ended the plague in " + c.Town);
            NpcWorldStore.MarkDirty();
        }

        /// <summary>Food sellers ask more while their town starves.</summary>
        public static float PriceFactor(NpcProfile p)
        {
            Crisis c = In(p.Region, p.Town);
            if (c == null || c.Kind != Famine)
                return 1f;
            return p.Occupation == "farmer" || p.Occupation == "cook" || p.Occupation == "fisher" || p.Occupation == "hunter" ||
                   p.Occupation == "innkeeper" ? 2f : 1.2f;
        }

        public static void Describe(StringBuilder sb, NpcProfile p)
        {
            Crisis c = In(p.Region, p.Town);
            if (c == null)
                return;
            switch (c.Kind)
            {
                case Raid: sb.Append("DANGER: bandits are about to raid your town. You are frightened and want strong people to help the watch.\n"); break;
                case Plague:
                    sb.Append("PLAGUE is spreading in your town; people are sick and dying, everyone is afraid.");
                    if (p.Occupation == "priest" || p.Occupation == "herbalist" || p.Occupation == "alchemist")
                        sb.Append(" You are a healer: you need someone brave to fetch a rare cure from a dangerous place - beg the player for help.");
                    sb.Append('\n');
                    break;
                case Fire: sb.Append("A fire burned down ").Append(c.Victim).Append("'s home; the town is collecting what it can to help.\n"); break;
                default: sb.Append("FAMINE: food is scarce and costs double; people are hungry and short-tempered.\n"); break;
            }
        }

        public static void Clear()
        {
            foreach (GameObject r in raiders)
                if (r != null)
                    UnityEngine.Object.Destroy(r);
            raiders.Clear();
        }
    }
}
