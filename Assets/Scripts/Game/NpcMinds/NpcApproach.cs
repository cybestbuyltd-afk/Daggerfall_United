// NPC Minds - townsfolk come to the player: someone in need after the player offered help, someone curious
// about what the town is saying, a sweetheart or friend saying hello, or someone with a grudge. They walk
// up in the street and open the conversation themselves.
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop;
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
    public static class NpcApproach
    {
        const float ScanInterval = 6f, Speed = 3.4f, TalkDistance = 2f, GiveUpSeconds = 15f, MinDistance = 5f, MaxDistance = 28f;
        const float MinRealGapSeconds = 90f, OpenCheckSeconds = 1f;
        const int GapMinutes = 120, HelpDays = 7, MaxHelpVisits = 3, TalkDays = 5, GrudgeStanding = -30;
        const int FriendOpinion = 50, GrudgeOpinion = -50;

        static MobilePersonNPC walker;       // walking up to the player right now
        static MobilePersonNPC talkWith;     // reached the player; motor is restored after the talk
        static string reason;
        static string walkerName;
        static float startedAt, nextScan, openedAt, lastApproach = -1000f;

        public static void Tick()
        {
            if (walker != null)
            {
                Walk();
                return;
            }
            if (talkWith != null)
            {
                if (Time.realtimeSinceStartup < openedAt + OpenCheckSeconds && NpcSession.Current == null)
                    return;
                // Reason: vanilla refuses to open the talk for someone who hates the player; they shout instead.
                if (NpcGreeting.ApproachPending)
                {
                    NpcGreeting.CancelApproach();
                    NpcHud.Say(walkerName + " glares at you, mutters something and walks off.");
                }
                Release(talkWith);
                talkWith = null;
                return;
            }
            if (Time.realtimeSinceStartup < nextScan)
                return;
            nextScan = Time.realtimeSinceStartup + ScanInterval;
            TryStart();
        }

        public static void Reset()
        {
            Release(walker);
            Release(talkWith);
            walker = null;
            talkWith = null;
        }

        static void TryStart()
        {
            NpcMindsSettings s = NpcMindsConfig.Settings;
            GameManager gm = GameManager.Instance;
            if (!s.NpcsApproach || !s.AiEnabled || !NpcMindsConfig.HasKey || NpcSession.Current != null || NpcBrain.Busy || NpcReactions.Pending)
                return;
            if (!gm.PlayerGPS.CurrentLocation.Loaded || gm.PlayerEnterExit.IsPlayerInside || !gm.WeaponManager.Sheathed)
                return;
            if (Time.realtimeSinceStartup - lastApproach < MinRealGapSeconds || gm.AreEnemiesNearby())
                return;
            TownState town = NpcWorldStore.Town(gm.PlayerGPS.CurrentRegionName, gm.PlayerGPS.CurrentLocation.Name);
            int now = NpcProfileStore.CurrentMinute();
            if (town.LastApproachMinute >= 0 && now - town.LastApproachMinute < GapMinutes)
                return;
            if (town.BanishedUntilDay >= NpcProfileStore.CurrentDay())
                return;

            var rng = new System.Random(now);
            MobilePersonNPC pick = null;
            string why = null;
            foreach (MobilePersonNPC npc in Nearby())
            {
                why = ReasonFor(npc, town, rng);
                if (why != null)
                {
                    pick = npc;
                    break;
                }
            }
            if (pick == null)
                return;

            walker = pick;
            reason = why;
            walkerName = KnownName(pick) ?? "A townsperson";
            startedAt = Time.realtimeSinceStartup;
            lastApproach = startedAt;
            town.LastApproachMinute = now;
            if (pick.Motor != null)
                pick.Motor.enabled = false;
            NpcWorldStore.Save();
            NpcHud.Say(walkerName + " walks over to you.");
        }

        /// <summary>Why this walker would come to the player, or null.</summary>
        static string ReasonFor(MobilePersonNPC npc, TownState town, System.Random rng)
        {
            NpcProfile p = NpcProfileStore.FindByKey(StreetKey(npc));
            int today = NpcProfileStore.CurrentDay();
            int hour = NpcRoutine.Hour();
            bool night = hour >= 23 || hour < 6;
            if (p != null)
            {
                if (NpcProfileStore.Refuses(p) || !SocietySim.CanAct(p))
                    return null;
                if (night && !NpcRomance.IsBonded(p))
                    return null;
                if (NpcWitness.WantsToConfront(p))
                    return "you saw them commit a crime with your own eyes (see what you witnessed) and you want to confront them about it, " +
                           "or make them pay for your silence";
                if (NpcRomance.IsBonded(p) && p.Jealousy >= 30 && !string.IsNullOrEmpty(p.JealousOf))
                    return "you heard they have been romancing " + p.JealousOf + " behind your back and you want the truth from them, right now";
                if (NpcRomance.IsBonded(p) && p.Sadness >= 60)
                    return "you are deeply unhappy and need to talk to them about it";
                string idea = NpcProposals.Idea(p, rng);
                if (idea != null)
                    return idea;
                if (NpcRomance.IsBonded(p))
                    return "they are your " + p.Bond + " and you are glad to see them in the street";
                if (NpcNeeds.WantsToAsk(p) && p.GoalAskDay != today && rng.Next(2) == 0)
                {
                    p.GoalAskDay = today;
                    return "something really happened to you and you hope this capable stranger can help: " + p.NeedText;
                }
                if (NpcLife.WantsHelp(p, today) && rng.Next(3) == 0)
                {
                    p.GoalAskDay = today;
                    return "you trust them enough to ask for their help with your life goal (" + p.Goal + ")";
                }
                if (p.Disposition >= FriendOpinion)
                    return "you like them and want to say hello and share what is new with you";
                if (p.Disposition <= GrudgeOpinion && rng.Next(3) == 0)
                    return "you still remember how they treated you and want to have it out with them";
                return null;
            }
            if (night)
                return null;
            if (town.HelpOfferedDay >= 0 && today - town.HelpOfferedDay <= HelpDays && town.HelpVisits < MaxHelpVisits)
            {
                town.HelpVisits++;
                return "you heard the stranger offers help to anyone in need, and you have a real problem of your own to ask them " +
                       "about (offer it as a job with action \"quest\" if it fits)";
            }
            foreach (TalkTopic t in town.Talk)
            {
                if (today - t.Day <= TalkDays && !town.AskedTalk.Contains(t.Id))
                {
                    town.AskedTalk.Add(t.Id);
                    // Reason: old topics leave the town talk list; their ids need not be kept forever.
                    town.AskedTalk.RemoveAll(id => !town.Talk.Exists(x => x.Id == id));
                    return "the whole town is talking about the stranger's claim \"" + NpcProfileStore.Clip(t.Claim, 80) +
                           "\" and you want to ask them about it yourself";
                }
            }
            if (town.Standing <= GrudgeStanding && rng.Next(4) == 0)
                return "you heard bad things about the stranger (see the gossip) and want to tell them what you think of it";
            return null;
        }

        static IEnumerable<MobilePersonNPC> Nearby()
        {
            Transform player = GameManager.Instance.PlayerObject.transform;
            Vector3 eye = GameManager.Instance.MainCamera.transform.position;
            int mask = ~(1 << LayerMask.NameToLayer("Player"));
            var list = new List<MobilePersonNPC>();
            foreach (GameObject go in ActiveGameObjectDatabase.GetActiveCivilianMobileObjects())
            {
                MobilePersonNPC npc = go != null ? go.GetComponent<MobilePersonNPC>() : null;
                if (npc == null || npc.IsGuard || NpcPartnerBody.IsBody(npc) || !go.activeInHierarchy || npc.Motor == null || !npc.Motor.enabled)
                    continue;
                if (npc.Motor.MoveCount == 0)
                    continue;   // not yet visible (vanilla hides walkers until they first move)
                float d = Vector3.Distance(player.position, go.transform.position);
                if (d < MinDistance || d > MaxDistance)
                    continue;
                if (Physics.Linecast(go.transform.position + Vector3.up * 0.5f, eye, mask))
                    continue;   // no line of sight: they would walk through walls
                list.Add(npc);
            }
            list.Sort((a, b) => Vector3.Distance(player.position, a.transform.position).CompareTo(Vector3.Distance(player.position, b.transform.position)));
            return list;
        }

        static void Walk()
        {
            GameManager gm = GameManager.Instance;
            if (!walker.gameObject.activeInHierarchy || gm.PlayerEnterExit.IsPlayerInside || NpcSession.Current != null ||
                Time.realtimeSinceStartup > startedAt + GiveUpSeconds)
            {
                Release(walker);
                walker = null;
                return;
            }
            Transform player = gm.PlayerObject.transform;
            Vector3 to = player.position - walker.transform.position;
            to.y = 0f;
            float distance = to.magnitude;
            if (distance > 0.01f)
                walker.transform.rotation = Quaternion.LookRotation(to.normalized);
            if (distance <= TalkDistance)
            {
                Arrive();
                return;
            }
            Vector3 step = to.normalized * Mathf.Min(distance - TalkDistance, Speed * Time.deltaTime);
            walker.transform.position += step;
            GameObjectHelper.AlignBillboardToGround(walker.gameObject, new Vector2(0, 2f), 3f);
            if (walker.Asset != null)
                walker.Asset.IsIdle = false;
        }

        static void Arrive()
        {
            if (walker.Asset != null)
                walker.Asset.IsIdle = true;
            talkWith = walker;
            walker = null;
            openedAt = Time.realtimeSinceStartup;
            NpcGreeting.SetApproach(reason);
            NpcGreeting.ClearRejection();
            TalkWindowBridge.RequestAiMode();
            GameManager.Instance.TalkManager.TalkToMobileNPC(talkWith);
        }

        static void Release(MobilePersonNPC npc)
        {
            if (npc != null && npc.Motor != null)
                npc.Motor.enabled = true;
        }

        static string StreetKey(MobilePersonNPC npc)
        {
            // Reason: same face+outfit key as NpcTarget.FromMobile so approach finds the right life.
            return NpcTarget.FromMobile(npc).Key;
        }

        static string KnownName(MobilePersonNPC npc)
        {
            NpcProfile p = NpcProfileStore.FindByKey(StreetKey(npc));
            if (p == null)
            {
                PlayerGPS gps = GameManager.Instance.PlayerGPS;
                string legacy = gps.CurrentRegionName + "|" + gps.CurrentLocation.Name + "|street|" + npc.NameNPC;
                p = NpcProfileStore.FindByKey(legacy);
            }
            return p != null ? p.Name : null;
        }
    }
}
