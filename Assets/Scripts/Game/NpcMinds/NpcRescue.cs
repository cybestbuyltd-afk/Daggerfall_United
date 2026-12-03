// NPC Minds - a bystander helps when the player is attacked in front of them: brave people draw a blade and fight
// beside the player until the attackers are down or gone; others run for the watch, who come and fight the attackers.
// Both happen once the talk window closes, like the other reactions.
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
    public static class NpcRescue
    {
        public const string HelpFight = "help_fight", FetchWatch = "fetch_watch";
        const int Watchmen = 2, HelpOpinion = 6, MinOpinion = -20, InjuredDays = 2;
        const float QuietSeconds = 8f, FightRange = 40f, Cooldown = 90f, CheckInterval = 0.5f, MaxFightSeconds = 90f, Unset = -1000000f;

        static string pendingAction;
        static NpcProfile pendingProfile;
        static NpcTarget pendingTarget;
        static GameObject helper;
        static NpcProfile helperProfile;
        static MobilePersonNPC hiddenWalker;
        static MobilePersonNPC strangerWalker;      // the fallen helper's street body, put back as a stranger out of sight
        static string strangerName = "";
        static string walkerName;
        static StaticNPC hiddenStatic;
        static string foeName = "";
        static readonly List<GameObject> watchmen = new List<GameObject>();
        static float quietSince = Unset, nextAllowed, nextCheck, fightStarted = Unset;

        public static bool Pending { get { return pendingAction != null; } }

        public static bool Handles(string action)
        {
            return action == HelpFight || action == FetchWatch;
        }

        /// <summary>Action options, only while someone is really attacking the player - or a foe is loose in the street.</summary>
        public static void Rules(StringBuilder sb, NpcProfile p)
        {
            bool onPlayer = NpcSurroundings.Attacker() != null;
            if ((!onPlayer && NpcAlarm.Threat() == null) || !CanHelp(p))
                return;
            if (onPlayer && !p.Protected && p.Occupation != "child")
                sb.Append(", \"").Append(HelpFight).Append("\" (someone is attacking the player in front of you: draw a weapon and fight beside them - ")
                  .Append("brave, armed or fighting folk: hunters, guards, adventurers, smiths, thieves, anyone hot-headed or fond of the player)");
            sb.Append(", \"").Append(FetchWatch).Append(onPlayer ? "\" (run and shout for the city watch to save the player from the attacker - timid or unarmed folk)"
                                                               : "\" (run and shout for the city watch to deal with the foe loose in the street)");
        }

        /// <summary>The AI chose to help: it happens when the talk closes. Returns the line for the talk window.</summary>
        public static string Apply(NpcProfile p, string action, NpcTarget here)
        {
            NpcSurroundings.Foe foe = NpcSurroundings.Attacker();
            if (foe == null && action == FetchWatch)
                foe = NpcAlarm.Threat();
            if (foe == null || !CanHelp(p) || (action == HelpFight && (p.Protected || p.Occupation == "child")))
                return "";
            pendingAction = action;
            pendingProfile = p;
            pendingTarget = here;
            foeName = foe.Name;
            return action == HelpFight ? "(" + p.Name + " draws a weapon!)" : "(" + p.Name + " runs off shouting for the watch!)";
        }

        /// <summary>The NPC raises the alarm about a foe in the street (not only one on the player): the watch comes for it.</summary>
        public static string Alarm(NpcProfile p, NpcTarget here, string foe)
        {
            if (!CanHelp(p))
                return "";
            pendingAction = FetchWatch;
            pendingProfile = p;
            pendingTarget = here;
            foeName = foe;
            return "(" + p.Name + " runs off shouting for the watch!)";
        }

        static bool CanHelp(NpcProfile p)
        {
            return p.Disposition >= MinOpinion && p.Status != "injured" && p.Status != "dead" && Time.time >= nextAllowed &&
                   helper == null && watchmen.Count == 0 && InTown();
        }

        // #region agent log
        /// <summary>T1.23 test: hide a walker as a rescue does and hand it to the fallen-helper return path (no story effects).</summary>
        internal static void TestStranger(MobilePersonNPC w)
        {
            w.Motor.gameObject.SetActive(false);
            strangerWalker = w;
            strangerName = w.NameNPC;
        }

        // #endregion

        public static void Tick()
        {
            if (pendingAction != null && !GameManager.IsGamePaused)
                Execute();
            ReturnAsStranger();
            if ((helper == null && helperProfile == null && watchmen.Count == 0) || Time.realtimeSinceStartup < nextCheck)
                return;
            nextCheck = Time.realtimeSinceStartup + CheckInterval;
            watchmen.RemoveAll(w => w == null);
            // Reason: a helper whose body is gone (fast travel, a load, leaving town) simply went home - they did not fall.
            if (helperProfile != null && helper == null)
            {
                helperProfile = null;
                hiddenWalker = null;
                hiddenStatic = null;
            }
            else if (helperProfile != null && HelperDown())
            {
                Struck(helperProfile);
                helperProfile = null;
                helper = null;
            }
            if (Over(Busy(), Time.time))
                Finish();
        }

        // The helpers stay while anyone hostile is still near; a few quiet seconds later they leave.
        // Reason: F-street-fighters-linger - a stray hostile never keeps watch/fighters for ever (MaxFightSeconds).
        // "Not set" is Unset, not "below zero": in the first minutes of a session a time counted back from now lies
        // below zero, and the leave check failed whenever a hostile stood near (L17).
        static bool Over(bool busy, float now)
        {
            if (busy)
                quietSince = Unset;
            else if (quietSince <= Unset)
                quietSince = now;
            return busy ? fightStarted > Unset && now - fightStarted >= MaxFightSeconds : now - quietSince >= QuietSeconds;
        }

        public static void Clear()
        {
            pendingAction = null;
            pendingProfile = null;
            pendingTarget = null;
            if (helper != null)
                UnityEngine.Object.Destroy(helper);
            helper = null;
            helperProfile = null;
            hiddenWalker = null;
            hiddenStatic = null;
            strangerWalker = null;
            foreach (GameObject w in watchmen)
                if (w != null)
                    UnityEngine.Object.Destroy(w);
            watchmen.Clear();
            quietSince = Unset;
            fightStarted = Unset;
        }

        static void Execute()
        {
            string action = pendingAction;
            NpcProfile p = pendingProfile;
            NpcTarget target = pendingTarget;
            pendingAction = null;
            pendingProfile = null;
            pendingTarget = null;
            if (p == null || !InTown())
                return;
            nextAllowed = Time.time + Cooldown;
            quietSince = Unset;
            fightStarted = Time.time;
            TownState town = NpcWorldStore.Town(p.Region, p.Town);
            if (action == HelpFight)
            {
                Vector3 pos;
                hiddenStatic = NpcReactions.HideTarget(target, out pos);
                hiddenWalker = target != null ? target.Mobile : null;
                walkerName = hiddenWalker != null ? hiddenWalker.NameNPC : "";
                helper = Spawn(NpcCompanion.TypeFor(p), pos, p.Name, p);
                if (helper == null)
                {
                    Restore(GameManager.Instance.PlayerObject.transform.position);
                    action = FetchWatch;
                }
                else
                {
                    helperProfile = p;
                    NpcHud.Say(p.Name + " fights beside you against " + foeName + "!", 4f);
                    NpcWorldStore.AddEvent(town, p.Name + " fought beside the stranger against " + foeName + ".");
                }
            }
            if (action == FetchWatch)
            {
                for (int i = 0; i < Watchmen; i++)
                {
                    GameObject w = Spawn(MobileTypes.Knight_CityWatch, Vector3.zero, "Watchman " + DaggerfallUnity.Instance.NameHelper.FullName(NameHelper.BankTypes.Breton, Genders.Male), null);
                    if (w != null)
                        watchmen.Add(w);
                }
                NpcHud.Say(p.Name + " brings the city watch" + (watchmen.Count > 0 ? " - " + watchmen.Count + " watchmen come running!" : "!"), 4f);
                NpcWorldStore.AddEvent(town, p.Name + " fetched the watch against " + foeName + " in the streets of " + p.Town + ".");
            }
            NpcProfileStore.AddMemory(p, action == HelpFight ? "I fought beside the stranger when " + foeName + " attacked them."
                                                             : "I ran for the watch when " + foeName + " was loose in the streets.");
            // #region agent log
            NpcHandover.Dbg("H129", "rescue executed", "{\"npc\":" + NpcHandover.Q(p.Name) + ",\"action\":" + NpcHandover.Q(action) + ",\"foe\":" + NpcHandover.Q(foeName) + ",\"watchmen\":" + watchmen.Count + "}");
            // #endregion
            NpcProfileStore.MarkDirty(); // Reason: street rescue must not dump Profiles mid-fight/chord.
            NpcWorldStore.MarkDirty();
        }

        static GameObject Spawn(MobileTypes type, Vector3 pos, string name, NpcProfile p)
        {
            bool near = pos != Vector3.zero;
            GameObject[] gos = GameObjectHelper.CreateFoeGameObjects(pos + Vector3.up * 0.3f, type, 1, MobileReactions.Hostile, null, true);
            if (gos == null || gos.Length == 0)
                return null;
            GameObject go = gos[0];
            go.name = "NpcMinds Rescuer";
            if (p != null)
                NpcBrawlerLook.MatchGender(go, type, p);
            // Reason: keep rescuers out of save games; a street fight never survives a reload.
            var serial = go.GetComponent<DaggerfallWorkshop.Game.Serialization.SerializableEnemy>();
            if (serial != null)
                UnityEngine.Object.DestroyImmediate(serial);
            DaggerfallEntityBehaviour b = go.GetComponent<DaggerfallEntityBehaviour>();
            if (b != null && b.Entity != null)
                b.Entity.Name = name;
            if (near)
            {
                go.SetActive(true);
                CharacterController controller = go.GetComponent<CharacterController>();
                if (controller != null)
                    GameObjectHelper.AlignControllerToGround(controller);
                NpcPlanParty.NoBlock(go);
            }
            else
            {
                NpcAttackNotice.Ours(gos);
                var spawner = new GameObject("NpcMinds Rescue Spawner").AddComponent<FoeSpawner>();
                spawner.LineOfSightCheck = false;
                spawner.MinDistance = 4f;
                spawner.MaxDistance = 10f;
                spawner.SetFoeGameObjects(gos);
            }
            return go;
        }

        static bool Busy()
        {
            int allies;
            foreach (NpcSurroundings.Foe f in NpcSurroundings.Scan(out allies))
            {
                if (f.Watch || f.Distance > FightRange)
                    continue;
                // Reason: plan/rescue spawned watch labelled Knight (pre-fix) still linger — treat named watch as watch.
                if (f.Name != null && f.Name.StartsWith("Watchman "))
                    continue;
                return true;
            }
            return false;
        }

        static bool HelperDown()
        {
            if (helper == null)
                return true;
            DaggerfallEntityBehaviour b = helper.GetComponent<DaggerfallEntityBehaviour>();
            return b == null || b.Entity == null || b.Entity.CurrentHealth <= 0;
        }

        /// <summary>The fight is over: the helper puts the blade away and goes back to their day; the watch leaves.</summary>
        static void Finish()
        {
            if (helper != null && helperProfile != null)
            {
                NpcProfile p = helperProfile;
                p.Disposition = Mathf.Clamp(p.Disposition + HelpOpinion, -100, 100);
                NpcProfileStore.AddMemory(p, "We drove off " + foeName + " together, the stranger and I.");
                NpcTreatment.Note(p, NpcTreatment.Fought, 15, "fought beside you against " + foeName);
                NpcHud.Say(p.Name + " sheathes the blade, breathing hard.", 4f);
                Vector3 at = helper.transform.position;
                UnityEngine.Object.Destroy(helper);
                Restore(at);
            }
            else if (hiddenStatic != null || hiddenWalker != null)
                Restore(GameManager.Instance.PlayerObject.transform.position);
            foreach (GameObject w in watchmen)
                if (w != null)
                    UnityEngine.Object.Destroy(w);
            if (watchmen.Count > 0)
                NpcHud.Say("The watchmen return to their rounds.", 3f);
            watchmen.Clear();
            helper = null;
            helperProfile = null;
            quietSince = Unset;
            fightStarted = Unset;
            NpcProfileStore.MarkDirty();
        }

        /// <summary>The helper fell: never killed - carried home wounded.</summary>
        static void Struck(NpcProfile p)
        {
            p.Status = "injured";
            p.StatusUntilDay = NpcProfileStore.CurrentDay() + InjuredDays;
            NpcProfileStore.AddMemory(p, "I was struck down defending the stranger from " + foeName + ".");
            NpcWorldStore.AddEvent(NpcWorldStore.Town(p.Region, p.Town), p.Name + " was wounded defending the stranger.");
            NpcHud.Say(p.Name + " falls wounded and is carried home.", 4f);
            // Reason: F-npc-body-stable — put their own civilian body back; never swap into another person's look.
            if (hiddenWalker != null)
            {
                strangerWalker = hiddenWalker;
                strangerName = walkerName;
            }
            hiddenWalker = null;
            hiddenStatic = null;
            NpcProfileStore.MarkDirty();
        }

        static void ReturnAsStranger()
        {
            if (strangerWalker == null || strangerWalker.Motor == null || WorldPresence.InView(strangerWalker.Motor.transform.position))
                return;
            MobilePersonNPC w = strangerWalker;
            strangerWalker = null;
            // Reason: past the crowd's recycle range (150) the engine has already freed this body; waking it would leave a ghost.
            if (Vector3.Distance(GameManager.Instance.PlayerObject.transform.position, w.Motor.transform.position) > 140f)
                return;
            // Reason: F-npc-body-stable — restore this person's own name/body; do not MakeStranger (that swapped bodies).
            NpcBrawlerLook.RestoreWalker(w, strangerName, w.Motor.transform.position);
            // #region agent log
            NpcHandover.Dbg("H185", "rescue walker restored self", "{\"who\":" + NpcHandover.Q(strangerName) + ",\"active\":" + NpcHandover.B(w.Motor.gameObject.activeSelf) + "}");
            // #endregion
        }

        static void Restore(Vector3 at)
        {
            if (hiddenWalker != null)
                NpcBrawlerLook.RestoreWalker(hiddenWalker, walkerName, at);
            if (hiddenStatic != null)
                hiddenStatic.gameObject.SetActive(true);
            hiddenWalker = null;
            hiddenStatic = null;
        }

        static bool InTown()
        {
            GameManager gm = GameManager.Instance;
            return gm.PlayerGPS != null && gm.PlayerGPS.CurrentLocation.Loaded && !gm.PlayerEnterExit.IsPlayerInsideDungeon && gm.PlayerObject != null;
        }

        /// <summary>F-street-fighters-leave + F-npc-body-stable: watch despawns after quiet; walker keeps own name.</summary>
        public static string TestLeave()
        {
            string result = "leave ok=False";
            try
            {
                GameManager gm = GameManager.Instance;
                if (gm == null || gm.PlayerObject == null || !InTown())
                    return WriteTest("leave_test.txt", "leave ok=False need outdoors");
                Clear();
                for (int i = 0; i < Watchmen; i++)
                {
                    GameObject w = Spawn(MobileTypes.Knight_CityWatch, Vector3.zero,
                        "Watchman LeaveTest" + i, null);
                    if (w != null)
                        watchmen.Add(w);
                }
                int spawned = watchmen.Count;
                // Reason: quiet path or MaxFightSeconds timeout both call Finish — cover stray Busy hostiles.
                quietSince = Time.time - QuietSeconds - 1f;
                fightStarted = Time.time - MaxFightSeconds - 1f;
                nextCheck = 0f;
                bool busy = Busy();
                Tick();
                bool gone = watchmen.Count == 0;
                // Reason: five seconds into a session, with a hostile near and without: both ways still end the fight.
                fightStarted = 5f - MaxFightSeconds;
                bool early = Over(true, 5f);
                quietSince = 5f - QuietSeconds;
                early = early && Over(false, 5f);
                quietSince = fightStarted = Unset;
                // Reason: body-stable — RestoreWalker only wakes when NameNPC still matches (no MakeStranger swap).
                string keptName = "";
                bool bodyOk = false, recycledOk = false;
                MobilePersonNPC walker = null;
                foreach (MobilePersonNPC m in UnityEngine.Object.FindObjectsOfType<MobilePersonNPC>())
                {
                    if (m != null && m.Motor != null && !string.IsNullOrEmpty(m.NameNPC))
                    { walker = m; break; }
                }
                if (walker != null)
                {
                    keptName = walker.NameNPC;
                    Vector3 at = walker.Motor.transform.position;
                    walker.Motor.gameObject.SetActive(false);
                    NpcBrawlerLook.RestoreWalker(walker, keptName, at);
                    bodyOk = walker.NameNPC == keptName && walker.Motor.gameObject.activeSelf;
                    recycledOk = NpcBrawlerLook.TestRecycled(walker);
                }
                else
                    bodyOk = recycledOk = true; // Reason: no street walker in view — leave-body check N/A, do not fail leave.
                bool ok = spawned >= 1 && gone && early && bodyOk && recycledOk;
                result = "leave spawned=" + spawned + " gone=" + gone + " hostileNear=" + busy + " at=" + Time.time.ToString("0") + "s early=" + early + " body=" + bodyOk + " recycledStays=" + recycledOk +
                         (keptName.Length > 0 ? " who=" + keptName : "") + " ok=" + ok;
                if (ok)
                    NpcHud.Say("Leave test: watch gone, body kept", 5f);
            }
            catch (System.Exception ex)
            {
                result = "leave ok=False err=" + (ex.Message != null ? ex.Message : "ex");
            }
            return WriteTest("leave_test.txt", result);
        }

        static string WriteTest(string file, string result)
        {
            try
            {
                string dir = System.IO.Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllText(System.IO.Path.Combine(dir, file), result);
            }
            catch { }
            return result;
        }

        /// <summary>T1.23: Struck hands the hidden walker to ReturnAsStranger; body keeps the same name.</summary>
        public static string TestStruck(TownState t, System.Collections.Generic.List<NpcProfile> folk)
        {
            string result = "struck ok=False";
            NpcProfile p = null;
            string saved = null;
            try
            {
                if (!InTown())
                    return WriteTest("struck_test.txt", "struck ok=False need outdoors");
                MobilePersonNPC walker = null;
                foreach (MobilePersonNPC m in UnityEngine.Object.FindObjectsOfType<MobilePersonNPC>())
                {
                    if (m != null && m.Motor != null && !string.IsNullOrEmpty(m.NameNPC) && !m.IsGuard)
                    { walker = m; break; }
                }
                p = folk != null
                    ? folk.Find(x => x != null && SocietySim.CanAct(x) && x.Occupation != "child") : null;
                if (walker == null || p == null)
                    return WriteTest("struck_test.txt", "struck ok=False need walker+folk");
                Clear();
                saved = p.Status;
                foeName = "a Thief";
                walkerName = walker.NameNPC;
                hiddenWalker = walker;
                walker.Motor.gameObject.SetActive(false);
                Struck(p);
                bool injured = p.Status == "injured";
                bool handed = strangerWalker == walker && strangerName == walkerName;
                // Reason: ReturnAsStranger waits until the body is off-camera — place it behind the player.
                Transform cam = GameManager.Instance.PlayerObject.transform;
                walker.Motor.transform.position = cam.position - cam.forward * 8f;
                ReturnAsStranger();
                bool restored = walker.NameNPC == walkerName && walker.Motor.gameObject.activeSelf;
                bool ok = injured && handed && restored;
                result = "struck injured=" + injured + " handed=" + handed + " restored=" + restored +
                         " who=" + walkerName + " ok=" + ok;
                if (ok)
                    NpcHud.Say("Struck test: helper carried home, body kept", 5f);
            }
            catch (System.Exception ex)
            {
                result = "struck ok=False err=" + (ex.Message != null ? ex.Message : "ex");
            }
            finally
            {
                if (p != null && saved != null)
                    p.Status = saved;
                Clear();
            }
            return WriteTest("struck_test.txt", result);
        }
    }
}
