// Project:         Daggerfall Unity
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Test help: "-talkshot" (with "-loadsave N") opens a talk with a townsperson of the street and
//                  saves pictures of the new talk screen, its lists, the windows opened from it, and the classic
//                  talk window, then quits. Nothing is saved; the person's greeting is the only thing
//                  asked of the AI (as in any talk).

using System.Collections;
using System.IO;
using UnityEngine;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using NpcMinds;
using NpcVoices;

namespace DaggerfallWorkshop.Game.Utility
{
    /// <summary>
    /// Reason: the talk screen is a drawn window; whether it looks right, and whether a goods list or a message
    /// opened from it shows the new screen behind it (not the stone window), can only be judged by looking.
    /// Pictures go to "UiShots" in the game's data folder ("talk-*.png").
    /// </summary>
    public class LaunchTalkShot : MonoBehaviour
    {
        public const string Switch = "-talkshot";
        const float Distance = 2.6f;

        bool loaded;
        MobilePersonNPC man;
        float yaw = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (!SceneControl.HasLaunchArg(Switch))
                return;
            GameObject go = new GameObject("Talk Shots");
            DontDestroyOnLoad(go);
            go.AddComponent<LaunchTalkShot>();
        }

        void OnEnable() { SaveLoadManager.OnLoad += OnLoad; }
        void OnDisable() { SaveLoadManager.OnLoad -= OnLoad; }

        void OnLoad(SaveData_v1 saveData)
        {
            if (loaded)
                return;
            loaded = true;
            StartCoroutine(Shoot());
        }

        IEnumerator Shoot()
        {
            string folder = Path.Combine(Application.persistentDataPath, "UiShots");
            Directory.CreateDirectory(folder);
            foreach (string old in Directory.GetFiles(folder, "talk-*.png"))
                File.Delete(old);

            yield return new WaitForSecondsRealtime(12f);
            int shown = 0;
            foreach (NpcProfile person in NpcProfileStore.All())
            {
                if (person == null || person.Occupation == "child" || shown >= 6)
                    continue;
                var manner = new System.Text.StringBuilder();
                NpcManner.Write(manner, person);
                shown++;
            }
            Debug.Log("Talk shot: manners written for " + shown + " people.");
            Screen.SetResolution(1600, 900, false);
            yield return new WaitForSecondsRealtime(1.5f);
            if (GameManager.IsGamePaused)
                GameManager.Instance.PauseGame(false);
            UserInterfaceManager ui = DaggerfallUI.Instance.UserInterfaceManager;
            for (int i = 0; i < 5 && ui.TopWindow != null && !(ui.TopWindow is DaggerfallHUD); i++)
                ui.PopWindow();

            for (int tries = 0; tries < 15 && man == null; tries++)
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
                Debug.Log("Talk shot: FAIL - nobody walks the street here, no picture taken.");
                Application.Quit();
                yield break;
            }

            // The first open direction, so the person stands on free ground in front of the view
            Transform view = GameManager.Instance.MainCamera.transform;
            float best = -1, bestYaw = 0;
            for (int step = 0; step < 12; step++)
            {
                float y = step * 30f;
                RaycastHit hit;
                float free = Physics.Raycast(view.position, Quaternion.Euler(0, y, 0) * Vector3.forward, out hit, 30f) ? hit.distance : 30f;
                if (free > best) { best = free; bestYaw = y; }
                if (free >= 12f)
                    break;
            }
            yaw = bestYaw;
            GameManager.Instance.PlayerMouseLook.SetFacing(yaw, 0);
            GameManager.Instance.PlayerMouseLook.enabled = false;
            man.Motor.enabled = false;
            man.Asset.IsIdle = true;
            yield return new WaitForSecondsRealtime(2f);

            // Reason: only this window's memory is changed; the setting on disk stays what the player chose
            bool classic = NpcMindsConfig.Settings.ClassicTalk;
            Debug.Log("Talk shot: talk style on load is " + (classic ? "classic" : "new"));
            NpcMindsConfig.Settings.ClassicTalk = false;
            GameManager.Instance.TalkManager.TalkToMobileNPC(man);
            // The first pictures drawn after the talk opens: the stone window must not be in any of them
            for (int first = 0; first < 3; first++)
            {
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, "talk-0-frame" + first + ".png"));
                Debug.Log("Talk shot: frame " + first + " after opening - top window " + (ui.TopWindow != null ? ui.TopWindow.GetType().Name : "none") +
                          ", stone window drawn: " + !DaggerfallTalkWindow.Covered);
            }
            yield return new WaitForSecondsRealtime(3f);
            yield return Shot(folder, "talk-1-new", ui);
            NpcSession mind = NpcSession.Current;
            if (mind != null && mind.Profile != null)
            {
                NpcMindWindow dossier = new NpcMindWindow(ui, mind.Profile);
                ui.PushWindow(dossier);
                yield return new WaitForSecondsRealtime(0.8f);
                yield return Shot(folder, "talk-mind", ui);
                Debug.Log("Talk shot: mind page open - " + (ui.TopWindow != null ? ui.TopWindow.GetType().Name : "none") + " - " + dossier.Summary());
                Debug.Log("Talk shot: treasure place - " + NpcOwnNews.Check());
                for (int leaf = 1; leaf < NpcMindDossier.Pages; leaf++)
                {
                    dossier.ShowPage(leaf);
                    yield return Shot(folder, "talk-mind-" + (leaf + 1), ui);
                }
                if (ui.TopWindow is NpcMindWindow)
                    ui.PopWindow();
                // Reason: this person has little written yet, so the boxes are filled with test lines to see them scroll.
                NpcMindWindow full = new NpcMindWindow(ui, mind.Profile, FullFacts());
                ui.PushWindow(full);
                yield return Shot(folder, "talk-mind-full", ui);
                full.ScrollAll(4);
                yield return Shot(folder, "talk-mind-full-scrolled", ui);
                full.ShowPage(NpcMindDossier.Pages - 1);
                full.ScrollAll(6);
                yield return Shot(folder, "talk-mind-full-record", ui);
                Debug.Log("Talk shot: full mind page - " + full.Summary());
                if (ui.TopWindow is NpcMindWindow)
                    ui.PopWindow();
            }
            // The player's tone: each of the three buttons in turn, with a picture; Blunt stays for the next line
            for (int tone = 0; tone < 3; tone++)
            {
                NpcTalkClassic.SetTone(tone);
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Shot(folder, "talk-tone-" + tone, ui);
                Debug.Log("Talk shot: tone button " + tone + " -> tone " + NpcTalkClassic.Tone + ", word for the next line '" + TalkChatPanel.ToneWord() + "'");
            }
            // The greeting and one answer: what was said, what is offered to say next, and how long the answer took
            Debug.Log("Talk shot: a child's answers" + NpcChildMind.TestClamp());
            Debug.Log("Talk shot: handing over or only talking" + NpcHandoverWords.Test());
            Debug.Log("Talk shot: a promise in their own words" + NpcOwnWord.Test());
            for (int turn = 0; turn < 2; turn++)
            {
                float asked = Time.realtimeSinceStartup;
                float voiced = -1;
                NpcVoices.VoicePlayer voice = NpcVoices.VoicePlayer.Instance;
                int spoken = voice != null ? voice.Generation : 0;
                while (NpcBrain.Busy && Time.realtimeSinceStartup - asked < 40f)
                {
                    // Reason: the first sentence goes to the voice while the answer is still being written; that wait is
                    // what the player feels. A new line that cuts off the old one raises the voice's stop count.
                    if (voiced < 0 && voice != null && voice.Generation != spoken)
                        voiced = Time.realtimeSinceStartup - asked;
                    yield return null;
                }
                if (turn > 0)
                    Debug.Log("Talk shot: first sentence went to the voice " + (voiced < 0 ? "only when the answer was finished" : "after " + voiced.ToString("0.0") + " s"));
                yield return new WaitForSecondsRealtime(0.5f);
                Debug.Log("Talk shot: turn " + turn + " answered after " + (Time.realtimeSinceStartup - asked - 0.5f).ToString("0.0") + " s - " + NpcTalkReplies.TestState());
                yield return Shot(folder, "talk-1" + (turn == 0 ? "c-greeting" : "d-answer"), ui);
                if (turn > 0)
                {
                    Debug.Log("Talk shot: the line just sent was heard as said '" + NpcBrain.PlayerTone + "' (tone " + NpcTalkClassic.Tone + ")");
                    NpcTalkClassic.SetTone(1);
                }
                if (turn == 0 && !NpcTalkReplies.TestSend())
                {
                    Debug.Log("Talk shot: no offer to send after the greeting");
                    break;
                }
            }
            // Talk about bringing is not a handover; a plain handover of a thing not carried is; a promise is written down
            string[] said =
            {
                "Will you bring me a handful of clover tomorrow? Give me your word on it.",
                "But you said you are gonna bring the herbs, not me.",
                "Here, take my diamond. It is a gift for you.",
            };
            Debug.Log("Talk shot: before the handover lines - " + NpcOwnWord.State());
            foreach (string line in said)
            {
                yield return WaitAnswer();
                TalkWindowBridge.Say(line);
                yield return WaitAnswer();
                Debug.Log("Talk shot: said [" + line + "] - " + NpcTalkScreen.TestSpeech() + " - " + NpcOwnWord.State());
            }
            // The promise made above is carried out: a day passes, the thing is gathered, the player comes for it
Debug.Log("Talk shot: " + NpcOwnWordDeed.TestEnsurePromise());
            Debug.Log("Talk shot: a day passes -" + NpcOwnWordDeed.TestDayPasses());
            yield return WaitAnswer();
            TalkWindowBridge.Say("Good day. I came for the clover you promised me.");
            yield return WaitAnswer();
            Debug.Log("Talk shot: came for the clover - " + NpcTalkScreen.TestSpeech() + " -" + NpcOwnWordDeed.TestState("clover"));
            // What they know of themself: the record, and an answer built on it
            Debug.Log("Talk shot: their record of themself - " + NpcSelfKnow.Test());
            yield return WaitAnswer();
            TalkWindowBridge.Say("Tell me honestly: what have you learned lately, and what are you good at?");
            yield return WaitAnswer();
            Debug.Log("Talk shot: asked about themself - " + NpcTalkScreen.TestSpeech());
            // They correct themself: the checks, a dispute answered from the record, a stopped handover taken back
            Debug.Log("Talk shot: self-correction checks - " + NpcSelfCorrect.Test());
            TalkWindowBridge.Say("That is not true. You said you would bring me a diamond, not clover. You promised it.");
            yield return WaitAnswer();
            Debug.Log("Talk shot: disputed - " + NpcTalkScreen.TestSpeech() + " - judged: " + NpcMeaning.LastSeen);
            Debug.Log("Talk shot: a stopped handover - " + NpcSelfCorrect.TestSlip());
            TalkWindowBridge.Say("Thank you kindly.");
            yield return WaitAnswer();
            Debug.Log("Talk shot: took it back - " + NpcTalkScreen.TestSpeech());
            Debug.Log("Talk shot: a spoken promise kept on the list - " + NpcOwnWord.TestKeep("Aye, I'll bring some herbs to share at the gathering tonight."));
            Debug.Log("Talk shot: said again, not listed twice - " + NpcOwnWord.TestKeep("Yes, I will bring the herbs to the gathering."));
            Debug.Log("Talk shot: their own word kept, broken or lapsed - " + NpcOwnWordKeep.Test());
            Debug.Log("Talk shot: a voice kept - " + VoiceHeld.Test());
            NpcProfile voiceKept = NpcSession.Current != null ? NpcSession.Current.Profile : null;
            Debug.Log("Talk shot: this person's voice - " + (voiceKept == null ? "nobody" : voiceKept.Name + " " + voiceKept.VoiceHeld));
            Debug.Log("Talk shot: a false theft is dropped - " + NpcTruth.TestDrop(voiceKept));
            // Reason: the voice of the last answer is given time to be made, so its log lines are written
            yield return new WaitForSecondsRealtime(6f);
            NpcTownJournal.Open();
            yield return Shot(folder, "talk-1b-journal", ui);
            if (!(ui.TopWindow is NpcTalkScreen))
                ui.PopWindow();
            yield return new WaitForSecondsRealtime(0.5f);
            Debug.Log("Talk shot: topics - " + NpcTalkScreen.TestOpen(NpcTalkRows.Topics));
            yield return Shot(folder, "talk-2-topics", ui);
            // The places list of Wayside Directions, picked as a topic (it has no key any more)
            Debug.Log("Talk shot: " + NpcTalkScreen.TestPick("Where is - Places nearby"));
            yield return Shot(folder, "talk-2a-places", ui);
            if (!(ui.TopWindow is NpcTalkScreen))
                ui.PopWindow();
            yield return new WaitForSecondsRealtime(0.5f);
            Debug.Log("Talk shot: " + NpcTalkScreen.TestOpen(NpcTalkRows.Topics));
            // The classic window's lists, inside the screen: a group, a place asked for, and the tone
            Debug.Log("Talk shot: " + NpcTalkScreen.TestPick("Tone"));
            Debug.Log("Talk shot: " + NpcTalkScreen.TestPick("Where is - People"));
            Debug.Log("Talk shot: " + NpcTalkScreen.TestOpen(NpcTalkRows.Topics));
            Debug.Log("Talk shot: " + NpcTalkScreen.TestPick("Tell me about"));
            Debug.Log("Talk shot: " + NpcTalkScreen.TestOpen(NpcTalkRows.Topics));
            Debug.Log("Talk shot: " + NpcTalkScreen.TestPick("Where is - Location"));
            yield return Shot(folder, "talk-2b-location", ui);
            Debug.Log("Talk shot: " + NpcTalkScreen.TestPick("General"));
            yield return Shot(folder, "talk-2c-stores", ui);
            Debug.Log("Talk shot: asked - " + NpcTalkScreen.TestPick(NpcTalkScreen.TestSecondRow()));
            yield return WaitAnswer();
            Debug.Log("Talk shot: place answer - " + NpcTalkScreen.TestSpeech());
            yield return Shot(folder, "talk-2d-where", ui);
            NpcTalkScreen.TestOpen(NpcTalkRows.Topics);
            Debug.Log("Talk shot: " + NpcTalkScreen.TestPick("Where is - Work"));
            yield return WaitAnswer();
            Debug.Log("Talk shot: work answer - " + NpcTalkScreen.TestSpeech());
            Debug.Log("Talk shot: pack - " + NpcTalkScreen.TestOpen(NpcTalkRows.Pack));
            yield return Shot(folder, "talk-3-pack", ui);
            NpcTalkScreen.TestOpen(NpcTalkRows.Back);
            for (int what = 0; what < 3; what++)
            {
                Debug.Log("Talk shot: opened " + TalkWindowBridge.TestShow(what) + " - " + NpcTalkScreen.TestState());
                yield return Shot(folder, "talk-" + (4 + what) + (what == 0 ? "-skills" : what == 1 ? "-bio" : "-trade"), ui);
                if (!(ui.TopWindow is NpcTalkScreen))
                    ui.PopWindow();
                yield return new WaitForSecondsRealtime(0.5f);
            }
            // Buying inside the screen: the first thing for sale, the question, and yes
            Debug.Log("Talk shot: " + NpcTalkScreen.TestPick(NpcTalkScreen.TestSecondRow()));
            yield return Shot(folder, "talk-6b-buy", ui);
            Debug.Log("Talk shot: " + NpcTalkScreen.TestPick("Yes"));
            yield return Shot(folder, "talk-6c-bought", ui);
            NpcTalkScreen.TestOpen(NpcTalkRows.Back);

            // The same person greeted three more times: the opening line must not be the same story each time
            for (int again = 0; again < 3; again++)
            {
                // Reason: screen and talk window go in one frame, as Goodbye does; popped one by one the screen is put back
                for (int n = 0; n < 4 && ui.TopWindow != null && !(ui.TopWindow is DaggerfallHUD); n++)
                    ui.PopWindow();
                yield return new WaitForSecondsRealtime(1.5f);
                GameManager.Instance.TalkManager.TalkToMobileNPC(man);
                yield return new WaitForSecondsRealtime(2f);
                yield return WaitAnswer();
                Debug.Log("Talk shot: greeting " + (again + 2) + " - " + NpcTalkScreen.TestSpeech());
            }
            NpcMindsConfig.Settings.ClassicTalk = true;
            yield return new WaitForSecondsRealtime(1f);
            yield return Shot(folder, "talk-7-classic", ui);
            NpcMindsConfig.Settings.ClassicTalk = classic;

            Debug.Log("Talk shot: pictures saved to " + folder);
            Application.Quit();
        }

        /// <summary>A dossier of test lines only, longer than every box. It is shown for the picture and never saved.</summary>
        static NpcMindFacts FullFacts()
        {
            NpcMindFacts f = new NpcMindFacts();
            f.Name = "Test Person With A Very Long Name";
            f.Line = "Test  ·  picture only";
            f.Overview = "Test line one of the overview, test line two of the overview, and a third to fill it.";
            f.Mood = "Mood: test";
            f.Purse = "Purse: 0 gold";
            f.Opinion = "Opinion of you: 0";
            f.Goal = "a test goal long enough to need the second line of the box";
            f.Change = "test";
            for (int i = 0; i < 12; i++)
            {
                f.Trait[i] = 8 * i + 6;
                f.Mark[i] = 0.5f;
            }
            for (int i = 1; i <= 12; i++)
            {
                f.Feelings.Add(new MindRow("Test feeling " + i, i * 8, "ProgressFill"));
                f.Body.Add(new MindRow("Test need " + i, i * 8, "HealthFill"));
            }
            for (int i = 1; i <= 30; i++)
            {
                f.Experience.Add(new MindRow("Test skill with a long name " + i, i * 3, "ProgressFill"));
                MindRow row = new MindRow("Test skill with a long name " + i, i * 3, "ProgressFill");
                row.Tail = "test  ·  " + (i * 10) + " xp  ·  used " + i;
                f.SkillRows.Add(row);
                f.Notes.Add("Test note " + i + ": a sentence long enough that it must be wrapped over several lines and still be written to its very last word.");
                f.More.Add("Test record " + i + ": a sentence long enough that it must be wrapped over more than one line of the wide page, and it must still be written to its very last word, which is END" + i + ".");
            }
            return f;
        }

        static IEnumerator WaitAnswer()
        {
            yield return new WaitForSecondsRealtime(0.5f);
            float from = Time.realtimeSinceStartup;
            while (NpcBrain.Busy && Time.realtimeSinceStartup - from < 40f)
                yield return null;
            yield return new WaitForSecondsRealtime(0.5f);
        }

        static IEnumerator Shot(string folder, string name, UserInterfaceManager ui)
        {
            yield return new WaitForSecondsRealtime(0.9f);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
            Debug.Log("Talk shot: " + name + " - top window " + (ui.TopWindow != null ? ui.TopWindow.GetType().Name : "none") +
                      ", " + ui.WindowCount + " open, talking to " + (NpcSession.Current != null ? NpcSession.Current.Profile.Name : "nobody"));
            yield return new WaitForSecondsRealtime(0.4f);
        }

        // Reason: an unattended window gets no mouse, and the street would walk the person away; both are held here
        void LateUpdate()
        {
            if (yaw < 0 || man == null || !GameManager.HasInstance || !GameManager.Instance.MainCamera || GameManager.IsGamePaused)
                return;
            Transform view = GameManager.Instance.MainCamera.transform;
            GameManager.Instance.PlayerObject.transform.eulerAngles = new Vector3(0, yaw, 0);
            view.rotation = Quaternion.Euler(0, yaw, 0);
            Vector3 ahead = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            Vector3 spot = view.position + ahead * Distance;
            float half = man.Asset.GetSize().y / 2f;
            float ground = float.MinValue;
            foreach (RaycastHit hit in Physics.RaycastAll(spot + Vector3.up * 3f, Vector3.down, 14f))
                if (!hit.transform.IsChildOf(man.transform) && !hit.collider.isTrigger && hit.point.y > ground)
                    ground = hit.point.y;
            spot.y = ground > float.MinValue ? ground + half : GameManager.Instance.PlayerObject.transform.position.y;
            man.transform.position = spot;
            man.transform.rotation = Quaternion.LookRotation(-ahead);
        }
    }
}
