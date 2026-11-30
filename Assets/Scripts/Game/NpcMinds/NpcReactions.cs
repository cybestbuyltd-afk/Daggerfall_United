// NPC Minds - consequences of a bad conversation: the NPC calls the city watch, a spouse or neighbour
// comes to defend them, they fight the player themselves, or the town rallies to drive the player out.
// Brawls are fights over honour: fighters back off when badly hurt or once the player is beaten.
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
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
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static partial class NpcReactions
    {
        public const string CallGuards = "call_guards";
        public const string Defender = "defender";
        public const string Fight = "fight";
        public const string DriveOut = "drive_out";
        public const string Flee = "flee";

        public static bool IsHostile(string action)
        {
            return action == CallGuards || action == Defender || action == Fight || action == DriveOut;
        }

        public const int GuardsOpinion = -40;
        const int DefenderOpinion = -45, FightOpinion = -60, MobStanding = -40;
        const int BanishDays = 3, MobSize = 3, InjuredDays = 2;
        const float CheckInterval = 0.5f, GiveUpDistance = 70f, YieldHealth = 0.3f, PlayerBeatenHealth = 0.35f, LeaveSeconds = 6f;

        class Brawler
        {
            public GameObject Go;
            public DaggerfallEntity Entity;
            public NpcProfile Profile;        // null for an unnamed townsperson
            public string Name;
            public StaticNPC HiddenStatic;    // shop/house NPC hidden while they fight
            public MobilePersonNPC HiddenWalker;   // street walker hidden while they fight
            public string WalkerName;
            public float LeaveAt = -1f;
            public int LoggedHp = -1; // agent log
        }

        static readonly List<Brawler> brawlers = new List<Brawler>();
        const float BeatenLoss = 0.15f;
        static int brawlStartHealth;
        static string pendingKind;
        static NpcProfile pendingProfile;
        static NpcProfile pendingDefender;
        static NpcTarget pendingTarget;
        static float nextCheck;

        public static bool Pending { get { return pendingProfile != null; } }
        static bool Brawling { get { return brawlers.Count > 0; } }

        /// <summary>
        /// Checks the AI's hostile action against opinion, town standing and settings, falling back to a milder
        /// reaction when needed. It runs once the talk window closes. Returns the line for the talk window, or empty.
        /// Forced (a threat on their life) skips the opinion gates: nobody keeps chatting after "I will kill you".
        /// </summary>
        public static string Plan(NpcProfile p, string action, bool forced = false)
        {
            NpcSession session = NpcSession.Current;
            if (Pending || Brawling || session == null || session.Profile != p || !InTown())
                return "";
            if (!NpcMindsConfig.Settings.AllowHostility)
            {
                if (!forced)
                    return "";
                action = Flee;
            }
            TownState town = NpcWorldStore.Town(p.Region, p.Town);

            // Reason: the model picks the reaction; the code keeps it proportionate.
            if (action == DriveOut && ((!forced && p.Disposition > FightOpinion) || town.Standing > MobStanding))
                action = Fight;
            if (action == Fight && ((!forced && p.Disposition > FightOpinion) || p.Protected || !SocietySim.CanAct(p)))
                action = Defender;
            NpcProfile defender = null;
            if (action == Defender)
            {
                defender = forced || p.Disposition <= DefenderOpinion ? FindDefender(p) : null;
                if (defender == null)
                    action = CallGuards;
            }
            if (action == CallGuards && NpcThreats.GuardsBusy(town))
            {
                if (!forced)
                    return "";
                action = Flee;
            }
            if (action == CallGuards && !forced && p.Disposition > GuardsOpinion)
                return "";

            pendingKind = action;
            pendingProfile = p;
            pendingDefender = defender;
            pendingTarget = session.Target;
            switch (action)
            {
                case DriveOut: return "(" + p.Name + " shouts for the townsfolk to throw you out!)";
                case Fight: return "(" + p.Name + " raises their fists!)";
                case Defender: return "(" + p.Name + " calls out for " + defender.Name + "!)";
                case Flee: return "(" + p.Name + " backs away from you in terror.)";
                default: return "(" + p.Name + " shouts for the city watch!)";
            }
        }

        /// <summary>Called every frame in game state: runs a planned reaction and referees brawls.</summary>
        public static void Tick()
        {
            if (Pending && !TalkWindowBridge.IsOpen)
                Execute();
            if (!Brawling || Time.realtimeSinceStartup < nextCheck || GameManager.IsGamePaused)
                return;
            nextCheck = Time.realtimeSinceStartup + CheckInterval;

            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            // Reason: a player who starts the fight already hurt is beaten only after taking real blows in this one.
            bool beaten = pe.MaxHealth > 0 && pe.CurrentHealth <= pe.MaxHealth * PlayerBeatenHealth &&
                          pe.CurrentHealth <= brawlStartHealth - pe.MaxHealth * BeatenLoss;
            Vector3 player = GameManager.Instance.PlayerObject.transform.position;
            bool changed = false;
            for (int i = brawlers.Count - 1; i >= 0; i--)
            {
                Brawler b = brawlers[i];
                if (b.Go == null)
                {
                    brawlers.RemoveAt(i);
                    continue;
                }
                if (b.LeaveAt > 0f)
                {
                    if (Time.realtimeSinceStartup >= b.LeaveAt)
                    {
                        Remove(b);
                        brawlers.RemoveAt(i);
                    }
                    continue;
                }
                // Reason: the player left the scene (entered a building, travelled) or outran them.
                if (!b.Go.activeInHierarchy || Vector3.Distance(player, b.Go.transform.position) > GiveUpDistance)
                {
                    if (b.Profile != null)
                        NpcProfileStore.AddMemory(b.Profile, "The stranger ran from me before I could finish our fight.");
                    Remove(b);
                    brawlers.RemoveAt(i);
                    changed = true;
                    continue;
                }
                // #region agent log
                if (b.Entity != null && b.Entity.CurrentHealth != b.LoggedHp) { b.LoggedHp = b.Entity.CurrentHealth; LogFoe("H92", "brawler hp", b, false); }
                // #endregion
                bool yielded = b.Entity != null && b.Entity.CurrentHealthPercent <= YieldHealth;
                if (yielded || beaten)
                {
                    Calm(b, yielded);
                    changed = true;
                }
            }
            if (changed)
            {
                NpcProfileStore.MarkDirty();
                NpcWorldStore.MarkDirty();
            }
        }

        /// <summary>Drops fighters and plans before a save is loaded.</summary>
        public static void Reset()
        {
            foreach (Brawler b in brawlers)
                Remove(b);
            brawlers.Clear();
            ClearPending();
        }

        static void Execute()
        {
            string kind = pendingKind;
            NpcProfile p = pendingProfile;
            NpcProfile defender = pendingDefender;
            NpcTarget target = pendingTarget;
            ClearPending();
            if (!InTown())
                return;
            TownState town = NpcWorldStore.Town(p.Region, p.Town);
            // Reason: the person walking beside the player becomes the brawler or runs off; the walking body must go,
            // or they are seen twice.
            if (kind == Fight || kind == Flee || kind == DriveOut)
                NpcPartnerBody.EndOuting(p, null);
            try
            {
                switch (kind)
                {
                    case Fight: StartFight(p, town, target); break;
                    case Defender: StartDefender(p, defender, town, target); break;
                    case DriveOut: StartMob(p, town, target); break;
                    case Flee: NpcThreats.StartFlee(p, town, target); break;
                    default: SummonWatch(p, town); break;
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogError("NPC Minds reaction: " + ex);
            }
            NpcProfileStore.MarkDirty();
            NpcWorldStore.MarkDirty();
        }

        public static void SummonWatch(NpcProfile p, TownState town)
        {
            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            // Reason: DFU has no "disturbing the peace" crime; vagrancy is the lightest charge its court knows.
            if (pe.CrimeCommitted == PlayerEntity.Crimes.None)
                WorldEvents.Charge(PlayerEntity.Crimes.Vagrancy);
            pe.SpawnCityGuards(true);
            town.LastGuardsDay = NpcProfileStore.CurrentDay();
            town.LastGuardsMinute = NpcProfileStore.CurrentMinute();
            NpcProfileStore.AddMemory(p, "I called the city watch on the stranger after they abused me.");
            NpcWorldStore.AddEvent(town, p.Name + " called the city watch on the stranger.");
            NpcWorldStore.AddDeed("was reported to the watch in " + p.Town + " by " + p.Name + ".");
            NpcHud.Say(p.Name + " has called the city watch!");
        }

        static void StartFight(NpcProfile p, TownState town, NpcTarget target)
        {
            Vector3 pos;
            StaticNPC hidden = HideTarget(target, out pos);
            Brawler fighter = Spawn(p, p.Name, NpcCompanion.TypeFor(p), pos, hidden);
            if (fighter == null)
            {
                if (hidden != null)
                    hidden.gameObject.SetActive(true);
                if (target != null && target.Mobile != null)
                    NpcBrawlerLook.RestoreWalker(target.Mobile, target.Mobile.NameNPC, pos);
                SummonWatch(p, town);
                return;
            }
            KeepWalker(fighter, target);
            NpcProfileStore.AddMemory(p, "The stranger insulted me so badly that I fought them.");
            NpcWorldStore.AddEvent(town, p.Name + " came to blows with the stranger.");
            NpcHud.Say(p.Name + " attacks you!");
        }

        static void StartDefender(NpcProfile p, NpcProfile defender, TownState town, NpcTarget target)
        {
            Vector3 pos = NearPlayer(TargetPosition(target), 0);
            if (Spawn(defender, defender.Name, NpcCompanion.TypeFor(defender), pos, null) == null)
            {
                SummonWatch(p, town);
                return;
            }
            bool spouse = p.Spouse == defender.Name;
            defender.Disposition = Mathf.Min(defender.Disposition, -40);
            NpcProfileStore.AddMemory(defender, "I stood up for " + p.Name + " when the stranger abused them.");
            NpcProfileStore.AddMemory(p, defender.Name + " came to defend me from the stranger.");
            NpcWorldStore.AddEvent(town, defender.Name + " stood up for " + p.Name + " against the stranger.");
            NpcHud.Say(defender.Name + (spouse ? ", " + p.Name + "'s spouse," : "") + " comes to defend " + p.Name + "!");
        }

        static void StartMob(NpcProfile p, TownState town, NpcTarget target)
        {
            List<NpcProfile> mob = MobMembers(p);
            Vector3 origin = TargetPosition(target);
            for (int i = 0; i < MobSize; i++)
            {
                NpcProfile m = i < mob.Count ? mob[i] : null;
                StaticNPC hidden = null;
                Vector3 pos = NearPlayer(origin, i);
                if (m == p)
                    hidden = HideTarget(target, out pos);
                Brawler b = Spawn(m, m != null ? m.Name : "Angry townsperson", m != null ? NpcCompanion.TypeFor(m) : MobileTypes.Warrior, pos, hidden);
                if (m == p)
                    KeepWalker(b, target);
                if (m != null)
                {
                    m.Disposition = Mathf.Min(m.Disposition, -50);
                    NpcProfileStore.AddMemory(m, "I helped drive the hated stranger out of " + p.Town + ".");
                }
            }
            town.BanishedUntilDay = NpcProfileStore.CurrentDay() + BanishDays;
            town.Standing = Mathf.Min(town.Standing, -60);
            NpcWorldStore.AddEvent(town, "Led by " + p.Name + ", the townsfolk rose up to drive the stranger out.");
            NpcWorldStore.AddNews(p.Region, p.Town, "The people of " + p.Town + " drove a hated stranger out of town.");
            NpcWorldStore.AddDeed("was chased out of " + p.Town + " by an angry crowd.");
            NpcHud.Say("The townsfolk of " + p.Town + " rise up to drive you out!");
        }

        static Brawler Spawn(NpcProfile p, string name, MobileTypes type, Vector3 pos, StaticNPC hidden)
        {
            GameObject[] spawned = GameObjectHelper.CreateFoeGameObjects(pos + Vector3.up * 0.3f, type, 1, MobileReactions.Hostile, null, false);
            if (spawned == null || spawned.Length == 0)
                return null;
            GameObject go = spawned[0];
            NpcAttackNotice.Ours(spawned);
            go.name = "NpcMinds Brawler";
            NpcBrawlerLook.MatchGender(go, type, p);
            // Reason: keep fighters out of save games; a fight never survives a reload.
            var serial = go.GetComponent<DaggerfallWorkshop.Game.Serialization.SerializableEnemy>();
            if (serial != null)
                UnityEngine.Object.DestroyImmediate(serial);

            if (brawlers.Count == 0)
                brawlStartHealth = GameManager.Instance.PlayerEntity.CurrentHealth;
            var b = new Brawler { Go = go, Profile = p, Name = name, HiddenStatic = hidden };
            DaggerfallEntityBehaviour behaviour = go.GetComponent<DaggerfallEntityBehaviour>();
            if (behaviour != null && behaviour.Entity != null)
            {
                b.Entity = behaviour.Entity;
                behaviour.Entity.Name = name;
                // Reason: with DFU's enemy infighting on, the city watch cut the brawler down while the player never struck,
                // and the death was told as "killed by the stranger". A street fight is between the brawler and the player only.
                DaggerfallWorkshop.Game.Entity.EnemyEntity foe = behaviour.Entity as DaggerfallWorkshop.Game.Entity.EnemyEntity;
                if (foe != null)
                    foe.SuppressInfighting = true;
                behaviour.Entity.OnDeath += entity => OnBrawlerDeath(b);
            }
            go.SetActive(true);
            CharacterController controller = go.GetComponent<CharacterController>();
            if (controller != null)
                GameObjectHelper.AlignControllerToGround(controller);
            brawlers.Add(b);
            return b;
        }

        /// <summary>The fight is over: the fighter stops attacking and walks off after a few seconds.</summary>
        static void Calm(Brawler b, bool yielded)
        {
            // #region agent log
            LogFoe("H75", "brawl calm", b, yielded);
            // #endregion
            b.LeaveAt = Time.realtimeSinceStartup + LeaveSeconds;
            EnemyMotor motor = b.Go.GetComponent<EnemyMotor>();
            if (motor != null)
                motor.IsHostile = false;
            NpcBrawlerLook.ReleaseAttackers(b.Go);
            NpcProfile p = b.Profile;
            if (yielded)
            {
                NpcHud.Say(b.Name + " yields and backs away, bleeding.");
                if (p == null)
                    return;
                p.Status = "injured";
                p.StatusUntilDay = NpcProfileStore.CurrentDay() + InjuredDays;
                NpcProfileStore.AddMemory(p, "The stranger beat me in a fight. I fear them now.");
                NpcWorldStore.AddEvent(NpcWorldStore.Town(p.Region, p.Town), "The stranger beat " + p.Name + " bloody in a fight.");
            }
            else
            {
                NpcHud.Say(b.Name + " spits at your feet and walks away.");
                if (p == null)
                    return;
                NpcProfileStore.AddMemory(p, "I gave the stranger a beating and taught them some manners.");
                NpcWorldStore.AddEvent(NpcWorldStore.Town(p.Region, p.Town), p.Name + " gave the stranger a sound beating.");
            }
        }

        // #region agent log
        static void LogFoe(string h, string msg, Brawler b, bool yielded)
        {
            DaggerfallWorkshop.Game.EnemySenses senses = b.Go != null ? b.Go.GetComponent<DaggerfallWorkshop.Game.EnemySenses>() : null;
            DaggerfallEntityBehaviour t = senses != null ? senses.Target : null;
            DaggerfallWorkshop.Game.Entity.EnemyEntity foe = b.Entity as DaggerfallWorkshop.Game.Entity.EnemyEntity;
            NpcHandover.Dbg(h, msg, "{\"npc\":" + NpcHandover.Q(b.Name) + ",\"yielded\":" + NpcHandover.B(yielded) + ",\"target\":" + NpcHandover.Q(t != null ? t.name : "") +
                ",\"suppress\":" + NpcHandover.B(foe != null && foe.SuppressInfighting) + ",\"hp\":" + (b.Entity != null ? b.Entity.CurrentHealth : -1) +
                ",\"max\":" + (b.Entity != null ? b.Entity.MaxHealth : -1) + ",\"allyTarget\":" + NpcHandover.Q(AllyTarget()) +
                ",\"playerHp\":" + GameManager.Instance.PlayerEntity.CurrentHealth + "}");
        }

        static string AllyTarget()
        {
            GameObject ally = NpcCompanion.AllyObject;
            DaggerfallWorkshop.Game.EnemySenses s = ally != null ? ally.GetComponent<DaggerfallWorkshop.Game.EnemySenses>() : null;
            return ally == null ? "no ally" : s != null && s.Target != null ? s.Target.name : "";
        }
        // #endregion

        static void OnBrawlerDeath(Brawler b)
        {
            // #region agent log
            LogFoe("H75", "brawler died", b, false);
            // #endregion
            b.Go = null;
            NpcProfile p = b.Profile;
            if (p != null)
            {
                TownState town = NpcWorldStore.Town(p.Region, p.Town);
                List<NpcProfile> folk = NpcProfileStore.AllInTown(p.Region, p.Town);
                if (NpcMindsConfig.Settings.AllowDeaths && !p.Protected)
                {
                    p.Status = "dead";
                    p.StatusUntilDay = -1;
                    // Reason: the dead stay gone; WorldPresence keeps their house NPC hidden from now on.
                    b.HiddenStatic = null;
                    NpcWorldStore.AddEvent(town, p.Name + " was killed by the stranger in a brawl.");
                    NpcWorldStore.AddNews(p.Region, p.Town, p.Name + " was killed by a stranger in a street brawl.");
                    NpcWorldStore.AddGossip(town, "Everyone says the stranger killed " + p.Name + ".", -15);
                    SocietySim.TellFamily(p, folk, "The stranger killed " + p.Name + ". I will never forgive them.");
                    NpcFeelings.Mourn(p, folk);
                    NpcProfile spouse = string.IsNullOrEmpty(p.Spouse) ? null : NpcProfileStore.FindByName(p.Region, p.Town, p.Spouse);
                    if (spouse != null)
                        spouse.Disposition = -100;
                    NpcNemesis.Avenger(p);
                }
                else
                {
                    p.Status = "injured";
                    p.StatusUntilDay = NpcProfileStore.CurrentDay() + InjuredDays + 1;
                }
            }
            // Reason: a death in the street brings the watch even if the dead one struck first.
            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            if (pe.CrimeCommitted == PlayerEntity.Crimes.None)
                WorldEvents.Charge(PlayerEntity.Crimes.Assault);
            pe.SpawnCityGuards(true);
            NpcWorldStore.AddDeed("killed " + b.Name + " in a brawl.");
            NpcProfileStore.MarkDirty();
            NpcWorldStore.MarkDirty();
        }

        /// <summary>The street walker who became this fighter returns as themselves once the fight is over.</summary>
        static void KeepWalker(Brawler b, NpcTarget target)
        {
            if (b != null && target != null && target.Mobile != null)
            {
                b.HiddenWalker = target.Mobile;
                b.WalkerName = target.Mobile.NameNPC;
            }
        }

        static void Remove(Brawler b)
        {
            bool alive = b.Profile == null || b.Profile.Status != "dead";
            if (b.HiddenWalker != null && alive && b.Go != null)
                NpcBrawlerLook.RestoreWalker(b.HiddenWalker, b.WalkerName, b.Go.transform.position);
            b.HiddenWalker = null;
            if (b.Go != null)
                UnityEngine.Object.Destroy(b.Go);
            b.Go = null;
            if (b.HiddenStatic != null && (b.Profile == null || b.Profile.Status != "dead"))
                b.HiddenStatic.gameObject.SetActive(true);
            b.HiddenStatic = null;
        }

        /// <summary>Hides the NPC the player talked to (they become the fighter). Returns the hidden house NPC, if any.</summary>
        public static StaticNPC HideTarget(NpcTarget t, out Vector3 pos)
        {
            pos = TargetPosition(t);
            if (t == null)
                return null;
            if (t.Mobile != null)
            {
                if (t.Mobile.Motor != null)
                    t.Mobile.Motor.gameObject.SetActive(false);
                return null;
            }
            if (t.Static != null)
            {
                t.Static.gameObject.SetActive(false);
                return t.Static;
            }
            return null;
        }

        static Vector3 TargetPosition(NpcTarget t)
        {
            if (t != null && t.Mobile != null)
                return t.Mobile.transform.position;
            if (t != null && t.Static != null)
                return t.Static.transform.position;
            Transform player = GameManager.Instance.PlayerObject.transform;
            return player.position + player.forward * 2f;
        }

        /// <summary>A spot between the NPC and the player, spread out per index, so fighters do not spawn inside walls.</summary>
        static Vector3 NearPlayer(Vector3 origin, int index)
        {
            Vector3 player = GameManager.Instance.PlayerObject.transform.position;
            float angle = index * 2.1f;
            return Vector3.Lerp(origin, player, 0.35f) + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 1.2f;
        }

        static bool InTown()
        {
            GameManager gm = GameManager.Instance;
            return gm.PlayerGPS != null && gm.PlayerGPS.CurrentLocation.Loaded && !gm.PlayerEnterExit.IsPlayerInsideDungeon && gm.PlayerObject != null;
        }

        static void ClearPending()
        {
            pendingKind = null;
            pendingProfile = null;
            pendingDefender = null;
            pendingTarget = null;
        }
    }
}
