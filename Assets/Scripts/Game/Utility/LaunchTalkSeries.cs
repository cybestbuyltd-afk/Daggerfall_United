// Project:         Daggerfall Unity
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Test help: "-talkseries" (with "-loadsave N") holds one real conversation through
//                  greeting, the day's work, a life, news, an offer of help, a place, and a goodbye,
//                  then quits. Nothing is saved. Each answer is one log line, "Talk series:".

using System.Collections;
using UnityEngine;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using NpcMinds;

namespace DaggerfallWorkshop.Game.Utility
{
    /// <summary>
    /// Reason: a picture test cannot show whether two people are actually talking. This one sends the lines
    /// and writes down what came back, so a cold or stock answer can be found.
    /// </summary>
    public class LaunchTalkSeries : MonoBehaviour
    {
        public const string Switch = "-talkseries";

        static readonly string[] Lines =
        {
            "Good day. I am Mario. I only wanted to talk a while.",
            "What are you doing today?",
            "Tell me a little about yourself.",
            "Have you heard any news?",
            "I can fetch something for you if you need it. What would help?",
            "Where can I get a meal?",
            "Thank you. I will let you get back to your day.",
        };

        static readonly string[] Second =
        {
            "Hello. I am Mario. I have not met you yet.",
            "What work do you do?",
            "The rain is miserable. Are you alright out in it?",
            "Where can I sleep tonight?",
            "What did the emperor eat this morning?",
            "Thank you for talking. Goodbye.",
        };

        static readonly string[] Again =
        {
            "Mario again. You asked me for something earlier. I have not forgotten.",
        };

        bool loaded;
        MobilePersonNPC man;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (!SceneControl.HasLaunchArg(Switch))
                return;
            GameObject go = new GameObject("Talk Series");
            DontDestroyOnLoad(go);
            go.AddComponent<LaunchTalkSeries>();
        }

        void OnEnable() { SaveLoadManager.OnLoad += OnLoad; }
        void OnDisable() { SaveLoadManager.OnLoad -= OnLoad; }

        void OnLoad(SaveData_v1 saveData)
        {
            if (loaded)
                return;
            loaded = true;
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(8f);
            if (GameManager.IsGamePaused)
                GameManager.Instance.PauseGame(false);
            UserInterfaceManager ui = DaggerfallUI.Instance.UserInterfaceManager;
            for (int i = 0; i < 5 && ui.TopWindow != null && !(ui.TopWindow is DaggerfallHUD); i++)
                ui.PopWindow();

            for (int tries = 0; tries < 12 && man == null; tries++)
            {
                foreach (MobilePersonNPC npc in FindObjectsOfType<MobilePersonNPC>())
                    if (!npc.IsGuard && npc.Asset != null && npc.gameObject.activeInHierarchy)
                    {
                        man = npc;
                        break;
                    }
                if (man == null)
                    yield return new WaitForSecondsRealtime(2f);
            }
            if (man == null)
            {
                Debug.Log("Talk series: FAIL - nobody on the street.");
                Application.Quit();
                yield break;
            }

            Neighbours();
            MobilePersonNPC first = man;
            yield return Talk(first, Lines);
            yield return Leave();
            MobilePersonNPC other = Other(first);
            if (other != null)
            {
                yield return Talk(other, Second);
                yield return Leave();
            }
            else
                Debug.Log("Talk series: no second person on the street.");
            yield return Talk(first, Again);
            Debug.Log("Talk series: done");
            Application.Quit();
        }

        IEnumerator Talk(MobilePersonNPC who, string[] lines)
        {
            NpcMindsConfig.Settings.ClassicTalk = false;
            GameManager.Instance.TalkManager.TalkToMobileNPC(who);
            yield return WaitAnswer();
            Note("greeting");
            for (int i = 0; i < lines.Length; i++)
            {
                TalkWindowBridge.Say(lines[i]);
                yield return WaitAnswer();
                Note(lines[i]);
            }
        }

        static IEnumerator Leave()
        {
            UserInterfaceManager ui = DaggerfallUI.Instance.UserInterfaceManager;
            DaggerfallTalkWindow tw = TalkWindowBridge.Window;
            if (ui.TopWindow is NpcTalkScreen)
                ui.PopWindow();
            if (tw != null)
                tw.CloseWindow();
            yield return new WaitForSecondsRealtime(1.2f);
        }

        static MobilePersonNPC Other(MobilePersonNPC skip)
        {
            foreach (MobilePersonNPC npc in FindObjectsOfType<MobilePersonNPC>())
                if (npc != skip && !npc.IsGuard && npc.Asset != null && npc.gameObject.activeInHierarchy)
                    return npc;
            return null;
        }

        static void Note(string asked)
        {
            NpcProfile p = NpcSession.Current != null ? NpcSession.Current.Profile : null;
            string who = p == null ? "?" : p.Name;
            string self = p == null ? "" : " [" + p.Personality + "] mood " + p.Mood + " opinion " + p.Disposition;
            Debug.Log("Talk series: " + who + self + " | asked: " + asked + " | said: " + NpcTalkScreen.TestSpeech());
        }

        /// <summary>Two neighbours, four turns, from the same words the town uses when the player is not there.</summary>
        static void Neighbours()
        {
            NpcProfile a = null, b = null;
            foreach (NpcProfile p in NpcProfileStore.All())
            {
                if (p == null || p.Occupation == "child" || p.Status == "dead")
                    continue;
                if (a == null) a = p;
                else if (b == null && p.Town == a.Town) { b = p; break; }
            }
            if (a == null || b == null)
            {
                Debug.Log("Talk series: no pair of neighbours.");
                return;
            }
            foreach (NpcProfile grown in NpcProfileStore.All())
            {
                if (grown == null || grown.Personality == null || grown.Personality.IndexOf(" since ") < 0)
                    continue;
                NpcSimStore.Life(grown);
                Debug.Log("Talk series: character " + grown.Name + " [" + grown.Personality + "]");
                break;
            }
            for (int turn = 1; turn <= 4; turn++)
            {
                NpcProfile who = turn % 2 == 1 ? a : b;
                string topic = "whether the roads are safe";
                NpcProfile heard = who == a ? b : a;
                Debug.Log("Talk series: neighbours " + who.Name + " [" + who.Personality + "] turn " + turn + ": " + NpcManner.Between(who, topic, turn, heard.Name));
            }
        }

        static IEnumerator WaitAnswer()
        {
            yield return new WaitForSecondsRealtime(0.4f);
            float from = Time.realtimeSinceStartup;
            while (NpcBrain.Busy && Time.realtimeSinceStartup - from < 45f)
                yield return null;
            yield return new WaitForSecondsRealtime(0.3f);
        }
    }
}
