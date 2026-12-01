// NPC Minds - the people of a plan in the world: the NPC and the helpers they rallied fight beside the player
// (allied fighters who keep up through doors), and the foes of a "fight" step wait at the real place.
// None of them go into save games; they are re-created from the plan after loading.
using System;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Utility;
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
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static class NpcPlanParty
    {
        const float FollowDistance = 14f, SpawnCooldown = 3f;
        static readonly string[] Allowed =
        {
            "Thief", "Rogue", "Burglar", "Assassin", "Nightblade", "Barbarian", "Warrior", "Sorcerer", "Mage", "Orc", "OrcSergeant",
            "OrcShaman", "Rat", "GiantBat", "Spider", "Zombie", "SkeletalWarrior", "Ghost", "Werewolf", "Harpy", "Spriggan", "GrizzlyBear",
        };

        static readonly Dictionary<string, GameObject> allies = new Dictionary<string, GameObject>();
        static readonly List<GameObject> foes = new List<GameObject>();
        static PlanStep foesFor;
        static PlanStep yieldedFor;
        static float nextSpawn;
        const int YieldPct = 20;
        // #region agent log
        static string dbgSig = "";
        // #endregion

        public static string FoeList()
        {
            return string.Join(", ", Allowed);
        }

        public static MobileTypes FoeType(string name)
        {
            string n = (name ?? "").Replace("_", "").Replace(" ", "").ToLowerInvariant();
            if (n.StartsWith("thie")) n = "thief";
            else if (n.StartsWith("bandit") || n.StartsWith("rogue")) n = "rogue";
            else if (n.StartsWith("cult") || n.StartsWith("witch")) n = "sorcerer";
            else if (n == "rat" || n == "rats" || n.StartsWith("giantrat")) n = "rat";
            else if (n.Contains("bear")) n = "grizzlybear";
            // Reason: "the skeletons" fell through to Rogue - bandits came to the graveyard fight.
            else if (n.StartsWith("skelet")) n = "skeletalwarrior";
            else if (n == "bat" || n == "bats") n = "giantbat";
            else if (n.EndsWith("s")) n = n.Substring(0, n.Length - 1);
            foreach (string a in Allowed)
                if (a.ToLowerInvariant() == n)
                    return (MobileTypes)Enum.Parse(typeof(MobileTypes), a);
            return MobileTypes.Rogue;
        }

        /// <summary>Helpers for the plan: people of the town who like the player first, then new faces ("Name|Type|Gender|Key").</summary>
        public static List<string> PickAllies(NpcProfile owner, int count, string who, List<string> taken)
        {
            var result = new List<string>();
            string w = (who ?? "").ToLowerInvariant();
            bool watch = w.Contains("watch") || w.Contains("guard");
            // Reason: people fetched from a guild are its members, not neighbours from the street.
            if (!watch && !w.Contains("guild"))
            {
                foreach (NpcProfile o in NpcProfileStore.AllInTown(owner.Region, owner.Town))
                {
                    if (result.Count >= count)
                        break;
                    if (o.Key == owner.Key || o.Protected || !SocietySim.CanAct(o) || o.Disposition < 0 || Taken(taken, o.Name) ||
                        NpcRomance.IsBonded(o))
                        continue;
                    o.Status = "with_player";
                    o.AwayPlace = "helping " + owner.Name + " and the stranger";
                    o.StatusUntilDay = -1;
                    NpcProfileStore.AddMemory(o, owner.Name + " asked me to help the stranger, and I came.");
                    result.Add(o.Name + "|" + NpcCompanion.TypeFor(o) + "|" + o.Gender + "|" + o.Key);
                }
            }
            var rng = new System.Random(Environment.TickCount);
            while (result.Count < count)
            {
                bool female = rng.NextDouble() < 0.4;
                string name = NpcNames.Fresh(female);
                // Reason: F-street-fighters-linger — CityWatch is tagged Watch in Scan; plain Knight lingered as a foe forever.
                MobileTypes type = watch ? MobileTypes.Knight_CityWatch : w.Contains("mage") ? MobileTypes.Mage :
                                   w.Contains("guild") ? (rng.NextDouble() < 0.5 ? MobileTypes.Warrior : MobileTypes.Archer) :
                                   rng.NextDouble() < 0.5 ? MobileTypes.Warrior : MobileTypes.Barbarian;
                string label = watch ? "Watchman " : "";
                result.Add(label + name + "|" + type + "|" + (female ? "Female" : "Male") + "|");
            }
            return result;
        }

        static bool Taken(List<string> taken, string name)
        {
            foreach (string t in taken)
                if (t.Split('|')[0] == name)
                    return true;
            return false;
        }

        /// <summary>First free place in the line behind the player; reset each tick so two plans' people never stand on each other.</summary>
        public static int FirstSlot;

        /// <summary>Keeps everyone of the party beside the player; re-creates anyone lost in a scene change.</summary>
        public static void Maintain(ActivePlan plan)
        {
            GameManager gm = GameManager.Instance;
            if (gm.PlayerObject == null || gm.PlayerEnterExit.IsPlayerSubmerged)
                return;
            var wanted = new List<string>();
            NpcProfile owner = plan.OwnerComes ? NpcProfileStore.FindByKey(plan.OwnerKey) : null;
            if (owner != null)
                wanted.Add(owner.Name + "|" + NpcCompanion.TypeFor(owner) + "|" + owner.Gender + "|" + owner.Key);
            // Reason: helpers with no fight, quest or walk ahead stood idle beside the player until the plan ended.
            if (NpcCrew.NeedsFighters(plan))
                wanted.AddRange(plan.Allies);
            else
                Clear(plan, false);
            // #region agent log
            {
                var sbS = new System.Text.StringBuilder();
                foreach (PlanStep s in plan.Steps) sbS.Append(s.Do).Append(s.Done ? "+" : "-").Append(s.Do == "fight" ? "(left" + s.Left + ")" : "").Append(' ');
                string sig = plan.Goal + "|" + sbS + "|" + wanted.Count + "|" + allies.Count;
                if (sig != dbgSig) { dbgSig = sig; NpcHandover.Dbg("H150", "party maintain", "{\"goal\":" + NpcHandover.Q(plan.Goal) + ",\"steps\":" + NpcHandover.Q(sbS.ToString()) + ",\"needsFighters\":" + NpcHandover.B(NpcCrew.NeedsFighters(plan)) + ",\"wanted\":" + wanted.Count + ",\"planAllies\":" + plan.Allies.Count + ",\"liveAllies\":" + allies.Count + ",\"ownerComes\":" + NpcHandover.B(plan.OwnerComes) + "}"); }
            }
            // #endregion

            Transform player = gm.PlayerObject.transform;
            int slot = FirstSlot;
            FirstSlot += wanted.Count;
            foreach (string entry in wanted)
            {
                slot++;
                string[] parts = NpcCrew.Parts(entry);
                GameObject go;
                allies.TryGetValue(parts[0], out go);
                if (go != null && !go.activeInHierarchy)
                {
                    UnityEngine.Object.Destroy(go);
                    go = null;
                }
                if (go == null)
                {
                    if (Time.realtimeSinceStartup < nextSpawn)
                        continue;
                    nextSpawn = Time.realtimeSinceStartup + 0.4f;
                    // Reason: after a door the player stands in the doorway facing in; anyone placed behind them blocks the way out.
                    Vector3 pos = player.position + player.forward * (0.8f + slot * 0.4f) + player.right * (slot % 2 == 0 ? -1.4f : 1.4f);
                    allies[parts[0]] = SpawnAlly(plan, parts, pos);
                    continue;
                }
                Follow(go, player, slot);
            }
        }

        static GameObject SpawnAlly(ActivePlan plan, string[] parts, Vector3 pos)
        {
            MobileTypes type;
            try { type = (MobileTypes)Enum.Parse(typeof(MobileTypes), parts[1]); }
            catch (Exception) { type = MobileTypes.Warrior; }
            GameObject[] spawned = GameObjectHelper.CreateFoeGameObjects(pos + Vector3.up * 0.3f, type, 1, MobileReactions.Hostile, null, true);
            if (spawned == null || spawned.Length == 0)
                return null;
            GameObject go = spawned[0];
            go.name = "NpcMinds Ally";
            NpcBrawlerLook.MatchGender(go, type, (parts.Length > 3 ? NpcProfileStore.FindByKey(parts[3]) : null) ?? new NpcProfile { Gender = parts.Length > 2 ? parts[2] : "Male" });
            KeepOutOfSaves(go);
            string name = parts[0];
            string key = parts.Length > 3 ? parts[3] : "";
            DaggerfallEntityBehaviour behaviour = go.GetComponent<DaggerfallEntityBehaviour>();
            if (behaviour != null && behaviour.Entity != null)
            {
                behaviour.Entity.Name = name;
                behaviour.Entity.OnDeath += entity => OnAllyFell(name, key);
            }
            go.SetActive(true);
            CharacterController controller = go.GetComponent<CharacterController>();
            if (controller != null)
                GameObjectHelper.AlignControllerToGround(controller);
            NoBlock(go);
            return go;
        }

        /// <summary>
        /// The player walks through their own companions. Reason: allies stood in the doorway and the player could not
        /// get out. Unity drops ignored collisions when an object is switched off and on, so this is repeated.
        /// </summary>
        public static void NoBlock(GameObject go)
        {
            CharacterController player = GameManager.Instance.PlayerController;
            if (go == null || player == null)
                return;
            foreach (Collider c in go.GetComponentsInChildren<Collider>())
                if (c != null && c.enabled)
                    Physics.IgnoreCollision(player, c, true);
        }

        static void Follow(GameObject go, Transform player, int slot)
        {
            NoBlock(go);
            float distance = Vector3.Distance(player.position, go.transform.position);
            EnemySenses senses = go.GetComponent<EnemySenses>();
            bool fighting = senses != null && senses.Target != null && senses.Target != GameManager.Instance.PlayerEntityBehaviour;
            if (distance < FollowDistance || (fighting && distance < 40f))
                return;
            // Reason: allied enemies in DFU do not path after the player; they catch up beside and behind them instead,
            // off to one side so they never fill a doorway or corridor straight behind the player.
            go.transform.position = player.position - player.forward * (1.0f + slot * 0.4f) + player.right * (slot % 2 == 0 ? -1.4f : 1.4f) + Vector3.up * 0.3f;
            CharacterController controller = go.GetComponent<CharacterController>();
            if (controller != null)
                GameObjectHelper.AlignControllerToGround(controller);
        }

        /// <summary>A helper struck down is carried home wounded, never killed.</summary>
        static void OnAllyFell(string name, string key)
        {
            ActivePlan plan = null;
            foreach (ActivePlan a in NpcPlan.All)
                if ((key.Length > 0 && a.OwnerKey == key) || a.Allies.Exists(x => x.Split('|')[0] == name))
                    plan = a;
            allies.Remove(name);
            NpcProfile p = key.Length > 0 ? NpcProfileStore.FindByKey(key) : null;
            if (p != null)
            {
                p.Status = "injured";
                p.StatusUntilDay = NpcProfileStore.CurrentDay() + 3;
                p.AwayPlace = "";
                NpcProfileStore.AddMemory(p, "I was struck down helping the stranger and carried home to heal.");
            }
            if (plan != null)
            {
                if (key.Length > 0 && key == plan.OwnerKey)
                    plan.OwnerComes = false;
                plan.Allies.RemoveAll(a => a.Split('|')[0] == name);
            }
            NpcHud.Say(name + " is badly wounded and carried away.");
            NpcProfileStore.MarkDirty();
            NpcWorldStore.MarkDirty();
        }

        /// <summary>The foes of a fight step appear around the player at the place (again, if the player left and came back).</summary>
        public static void SpawnFoes(PlanStep s)
        {
            // Dead enemies are only deactivated (EnemyDeath), so the fallen are found by health, not by a null object.
            foes.RemoveAll(f => f == null || Fallen(f));
            if ((foesFor == s && foes.Count > 0) || Time.realtimeSinceStartup < nextSpawn + SpawnCooldown || s.Left <= 0)
                return;
            MobileTypes told = FoeType(s.Foe);
            MobileTypes type = NpcFoeBalance.Fit(told);
            // Reason: a big fight comes in waves - each wave fits the player; the rest come once these fall.
            int wave = NpcFoeBalance.Count(type, s.Left);
            // #region agent log
            NpcFoeBalance.Log("plan fight", told, type, s.Left, wave);
            // #endregion
            if (wave == 0)
                return;
            nextSpawn = Time.realtimeSinceStartup;
            foesFor = s;
            GameObject[] gos = GameObjectHelper.CreateFoeGameObjects(Vector3.zero, type, wave, MobileReactions.Hostile, null, false);
            if (gos == null || gos.Length == 0)
                return;
            NpcFoeBalance.Track(gos);
            string label = string.IsNullOrEmpty(s.Who) || s.Who == "them" ? null : s.Who;
            foreach (GameObject go in gos)
            {
                go.name = "NpcMinds Foe";
                KeepOutOfSaves(go);
                DaggerfallEntityBehaviour behaviour = go.GetComponent<DaggerfallEntityBehaviour>();
                if (behaviour != null && behaviour.Entity != null)
                    behaviour.Entity.OnDeath += entity => { if (s.Left > 0) s.Left--; };
                foes.Add(go);
            }
            var spawner = new GameObject("NpcMinds Foe Spawner").AddComponent<FoeSpawner>();
            spawner.LineOfSightCheck = false;
            spawner.MinDistance = 3f;
            spawner.MaxDistance = 14f;
            spawner.SetFoeGameObjects(gos);
            NpcHud.Say((label != null ? char.ToUpperInvariant(label[0]) + label.Substring(1) : "Your foes") + " are here - " + gos.Length + (s.Left > gos.Length ? " now, " + (s.Left - gos.Length) + " more behind them" : "") + "!", 4f);
        }

        static bool Fallen(GameObject go)
        {
            DaggerfallEntityBehaviour b = go.GetComponent<DaggerfallEntityBehaviour>();
            return b != null && b.Entity != null && b.Entity.CurrentHealth <= 0;
        }

        /// <summary>True while a living foe is on the ground begging (mercy box open or about to open).</summary>
        public static bool HasYielded(PlanStep s)
        {
            return s != null && yieldedFor == s;
        }

        /// <summary>
        /// F-mercy-yield: when one speaking foe remains and is at low health, stop the fight and open mercy
        /// while they still live. Returns true when the step waits on the player's choice.
        /// </summary>
        public static bool TryYield(ActivePlan plan, PlanStep s)
        {
            if (plan == null || s == null || s.Do != "fight" || s.Left != 1 || !NpcFoeBalance.Speaks(s.Foe))
                return false;
            if (HasYielded(s))
                return NpcPlanChoice.Offer(plan, s);
            foes.RemoveAll(f => f == null || Fallen(f));
            if (foesFor != s || foes.Count != 1)
                return false;
            DaggerfallEntityBehaviour b = foes[0].GetComponent<DaggerfallEntityBehaviour>();
            if (b == null || b.Entity == null)
                return false;
            int max = b.Entity.MaxHealth;
            if (max <= 0 || b.Entity.CurrentHealth * 100 > max * YieldPct)
                return false;
            // Reason: keep them alive and passive so "limps away" / "begs" is not said over a corpse.
            b.Entity.CurrentHealth = Mathf.Max(1, max / 10);
            EnemyMotor motor = foes[0].GetComponent<EnemyMotor>();
            if (motor != null)
                motor.IsHostile = false;
            yieldedFor = s;
            return NpcPlanChoice.Offer(plan, s);
        }

        /// <summary>After spare or kill: remove the yielded body and clear the fight tally.</summary>
        public static void EndYield(PlanStep s, bool kill)
        {
            if (s == null)
                return;
            foes.RemoveAll(f => f == null || Fallen(f));
            if (foesFor == s)
            {
                foreach (GameObject go in foes.ToArray())
                {
                    if (go == null)
                        continue;
                    if (kill)
                    {
                        DaggerfallEntityBehaviour b = go.GetComponent<DaggerfallEntityBehaviour>();
                        if (b != null && b.Entity != null)
                            b.Entity.CurrentHealth = 0;
                    }
                    UnityEngine.Object.Destroy(go);
                }
                foes.Clear();
                foesFor = null;
            }
            yieldedFor = null;
            s.Left = 0;
        }

        public static void KeepOutOfSaves(GameObject go)
        {
            var serial = go.GetComponent<DaggerfallWorkshop.Game.Serialization.SerializableEnemy>();
            if (serial != null)
                UnityEngine.Object.DestroyImmediate(serial);
        }

        /// <summary>The helpers go back to their lives when the plan ends.</summary>
        public static void ReleaseAllies(ActivePlan plan)
        {
            if (plan == null)
                return;
            foreach (string a in plan.Allies)
            {
                string[] parts = NpcCrew.Parts(a);
                NpcProfile p = parts.Length > 3 && parts[3].Length > 0 ? NpcProfileStore.FindByKey(parts[3]) : null;
                if (p != null && p.Status == "with_player")
                {
                    p.Status = "home";
                    p.AwayPlace = "";
                    p.Disposition = Mathf.Clamp(p.Disposition + 5, -100, 100);
                }
            }
        }

        /// <summary>Removes this plan's people from the world; the helpers of other plans stay.</summary>
        public static void Clear(ActivePlan plan, bool withOwner = true)
        {
            if (plan == null)
                return;
            var names = new List<string>();
            if (withOwner)
                names.Add(plan.OwnerName);
            foreach (string a in plan.Allies)
                names.Add(a.Split('|')[0]);
            foreach (string n in names)
            {
                GameObject go;
                if (allies.TryGetValue(n, out go))
                {
                    if (go != null)
                        UnityEngine.Object.Destroy(go);
                    allies.Remove(n);
                }
            }
        }

        /// <summary>Removes every helper from the world (foes stay where they are).</summary>
        public static void Clear()
        {
            foreach (GameObject go in allies.Values)
                if (go != null)
                    UnityEngine.Object.Destroy(go);
            allies.Clear();
            foes.Clear();
            foesFor = null;
        }
    }
}
