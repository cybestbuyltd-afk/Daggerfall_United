// NPC Minds - town life you SEE. A street fight, a thief caught or a jealous scene that happens today in the town
// the player is in plays out in front of them: the two real people appear a little ahead, face each other and
// shout, and the player overhears it. Older events (catch-up days) stay in the journal and gossip only.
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
    public static class NpcScenes
    {
        public const string Fight = "fight", Thief = "thief", Jealous = "jealous", Attack = "attack";
        const int MaxQueued = 2, StaleMinutes = 360;
        const float Ahead = 9f, LineSeconds = 3f, HearDistance = 26f, MinGap = 25f;

        class Scene
        {
            public string Kind, A, B, Outcome, Region, Town;
            public int Minute;
        }

        static readonly List<Scene> queue = new List<Scene>();
        static readonly List<string> lines = new List<string>();
        static readonly NpcBody first = new NpcBody(), second = new NpcBody();
        static float nextLine, nextScene;
        static bool playing;

        /// <summary>Called where the town simulation records the event. Only today's events in the player's town become scenes.</summary>
        public static void Happened(TownState t, string kind, NpcProfile a, NpcProfile b, string outcome)
        {
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            if (a == null || b == null || NpcWorldStore.SimDay != NpcProfileStore.CurrentDay() || !gps.CurrentLocation.Loaded ||
                gps.CurrentLocation.Name != t.Town || gps.CurrentRegionName != t.Region || queue.Count >= MaxQueued)
                return;
            queue.Add(new Scene { Kind = kind, A = a.Key, B = b.Key, Outcome = outcome, Region = t.Region, Town = t.Town, Minute = NpcProfileStore.CurrentMinute() });
        }

        public static void Reset()
        {
            queue.Clear();
            End();
        }

        public static bool IsBody(MobilePersonNPC npc)
        {
            return npc != null && (npc == first.Npc || npc == second.Npc);
        }

        /// <summary>Talking to someone in the scene talks to the real person.</summary>
        public static NpcProfile ProfileOf(MobilePersonNPC npc)
        {
            NpcBody b = npc == null ? null : npc == first.Npc ? first : npc == second.Npc ? second : null;
            return b != null && b.Shown && b.Key != null ? NpcProfileStore.FindByKey(b.Key) : null;
        }

        public static void Tick()
        {
            GameManager gm = GameManager.Instance;
            if (GameManager.IsGamePaused || gm.PlayerObject == null)
                return;
            if (playing)
            {
                Play();
                return;
            }
            if (queue.Count == 0 || Time.realtimeSinceStartup < nextScene)
                return;
            nextScene = Time.realtimeSinceStartup + 2f;
            Scene s = queue[0];
            PlayerGPS gps = gm.PlayerGPS;
            if (!gps.CurrentLocation.Loaded || gps.CurrentLocation.Name != s.Town || NpcProfileStore.CurrentMinute() - s.Minute > StaleMinutes)
            {
                queue.RemoveAt(0);
                return;
            }
            // Reason: a scene needs open street and a calm moment; it waits (still fresh) until the player is outside.
            if (gm.PlayerEnterExit.IsPlayerInside || gm.AreEnemiesNearby() || NpcSession.Current != null || NpcReactions.Pending)
                return;
            queue.RemoveAt(0);
            Begin(s);
        }

        static void Begin(Scene s)
        {
            NpcProfile a = NpcProfileStore.FindByKey(s.A), b = NpcProfileStore.FindByKey(s.B);
            if (a == null || b == null || !first.Ensure() || !second.Ensure())
                return;
            Transform player = GameManager.Instance.PlayerObject.transform;
            Vector3 centre = player.position + player.forward * Ahead;
            first.Show(a, -3, centre - player.right * 0.9f, 0);
            second.Show(b, -3, centre + player.right * 0.9f, 0);
            Face(first, second);
            Face(second, first);
            lines.Clear();
            string an = a.Name.Split(' ')[0], bn = b.Name.Split(' ')[0];
            switch (s.Kind)
            {
                case Thief:
                    lines.Add(bn + ": Thief! " + an + " has my purse - stop " + NpcRomance.Them(a) + "!");
                    lines.Add(an + ": Out of my way, you old fool!");
                    lines.Add("(The watch comes running.)");
                    break;
                case Jealous:
                    lines.Add(an + ": Keep away from the stranger, " + bn + ". I mean it!");
                    lines.Add(bn + ": I've done nothing! You've gone mad, " + an + ".");
                    lines.Add(an + ": I saw how you looked at them. Everyone did.");
                    break;
                case Attack:
                    lines.Add(an + ": You wretch, " + bn + "! The stranger is MINE!");
                    lines.Add(bn + ": Get off me! Someone help!");
                    lines.Add("(" + an + " lashes out - people scream for the watch.)");
                    break;
                default:
                    lines.Add(an + ": I've had enough of you, " + bn + "!");
                    lines.Add(bn + ": Then do something about it!");
                    lines.Add("(" + an + " and " + bn + " come to blows in the street.)");
                    break;
            }
            if (!string.IsNullOrEmpty(s.Outcome))
                lines.Add("(" + s.Outcome + ")");
            NpcProfileStore.AddMemory(a, "The stranger saw it all happen in the street.");
            NpcProfileStore.AddMemory(b, "The stranger saw it all happen in the street.");
            playing = true;
            nextLine = Time.realtimeSinceStartup + 0.5f;
        }

        static void Play()
        {
            if (GameManager.Instance.PlayerEnterExit.IsPlayerInside || NpcSession.Current != null)
            {
                End();
                return;
            }
            if (Time.realtimeSinceStartup < nextLine)
                return;
            if (lines.Count == 0)
            {
                End();
                return;
            }
            if (first.Go != null && Vector3.Distance(GameManager.Instance.PlayerObject.transform.position, first.Go.transform.position) <= HearDistance)
                NpcHud.Say(lines[0], LineSeconds);
            lines.RemoveAt(0);
            nextLine = Time.realtimeSinceStartup + LineSeconds;
        }

        static void End()
        {
            first.Hide();
            second.Hide();
            lines.Clear();
            playing = false;
            nextScene = Time.realtimeSinceStartup + MinGap;
        }

        static void Face(NpcBody body, NpcBody other)
        {
            if (body.Go == null || other.Go == null)
                return;
            Vector3 to = other.Go.transform.position - body.Go.transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f)
                body.Go.transform.rotation = Quaternion.LookRotation(to.normalized);
            if (body.Npc.Asset != null)
                body.Npc.Asset.IsIdle = true;
        }
    }
}
