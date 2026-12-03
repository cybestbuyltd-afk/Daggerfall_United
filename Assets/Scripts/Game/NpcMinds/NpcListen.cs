// NPC Minds - talk to the person in the talk window with your own voice: hold the voice key (Tab by default), the
// middle mouse button or the left VR trigger, speak, let go. Offline whisper (default) or Windows online dictation
// turns it into your line. Outside a talk the voice key opens the talk with the person faced (NpcMindsMod.Update).
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using System;
using System.Collections.Generic;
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
using DaggerfallWorkshop.Utility;

namespace NpcMinds
{
    public static class NpcListen
    {
        // Reason: the last dictated phrase is only final after a short pause, so it can arrive just after the button is let go.
        const float ResultWaitSeconds = 2f;
        const float SessionTimeoutSeconds = 60f;
        // Reason: Windows refuses dictation with this code while Settings > Privacy > Speech > Online speech recognition is off.
        const int SpeechPrivacyOff = unchecked((int)0x80045509);

        // Reason: fully qualified - the mod's merged script only keeps a fixed list of usings.
        static UnityEngine.Windows.Speech.DictationRecognizer recognizer;
        static bool listening, released, blocked, finishNow, vrHeld, offline, understanding, installNotice;
        static float releasedAt;
        static string model;
        // Reason: a line spoken while the NPC is still answering (the greeting, mostly) waits here instead of being lost.
        const float WaitingLineSeconds = 20f;
        static string waitingLine;
        static float waitingSince;
        static readonly System.Text.StringBuilder heard = new System.Text.StringBuilder();
        static string hypothesis = "";

        public static bool Listening { get { return listening; } }

        /// <summary>Text for the "player says" box while voice input is busy, or null.</summary>
        public static string Status
        {
            get
            {
                if (listening)
                    return "Listening... let go to say it.  " + (heard.ToString() + hypothesis).Trim();
                if (understanding)
                    return "Understanding what you said...";
                if (waitingLine != null)
                    return "You will say: " + waitingLine;
                return null;
            }
        }

        /// <summary>What to hold to speak, for hints: "the trigger" in the headset, else the key ("Tab").</summary>
        public static string HoldName
        {
            get { return InVr ? "the trigger" : NpcModSettings.VoiceKey.ToString(); }
        }

        /// <summary>True while the keyboard voice key is held.</summary>
        public static bool KeyHeld { get { return Input.GetKey(NpcModSettings.VoiceKey) && !LeavingGame; } }

        /// <summary>True in the frame the keyboard voice key goes down.</summary>
        public static bool KeyDown { get { return Input.GetKeyDown(NpcModSettings.VoiceKey) && !LeavingGame; } }

        // Reason: Alt+Tab switches to another program; it must not open a talk or start a recording on the way out
        static bool LeavingGame
        {
            get
            {
                return NpcModSettings.VoiceKey == KeyCode.Tab &&
                       (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt));
            }
        }

        static bool vrSeen;

        static bool InVr
        {
            get
            {
#if DFU_CORE_NPC
                return vrSeen || UnityEngine.XR.XRSettings.enabled;
#else
                // Reason: the compiler that builds the .dfmod may not have Unity's XR module at hand; a VR build
                // has reported its trigger by message before any hint is shown
                return vrSeen;
#endif
            }
        }

        /// <summary>The VR build sends "PushToTalk" while the left trigger is held in the talk window.</summary>
        public static void SetHeld(bool held)
        {
            vrSeen = true;
            vrHeld = held;
        }

        /// <summary>Called every frame while the talk window is open; canTalk is false while another window covers it.</summary>
        public static void Tick(bool canTalk)
        {
            if (installNotice && !NpcWhisper.Installing)
            {
                installNotice = false;
                NpcHud.Say(model != null && NpcWhisper.IsInstalled(model) ? "Offline voice input is ready: hold " + HoldName + " and speak." :
                           "Offline voice input could not be downloaded. Check the internet connection, then try again.", 6f);
            }
            bool held = canTalk && (vrHeld || Input.GetKey(KeyCode.Mouse2) || KeyHeld);
            SayWaitingLine(canTalk);
            // Reason: after a refusal or error, nothing is retried until the button is let go and pressed again.
            if (!held)
                blocked = false;
            if (held && !listening && !understanding && !blocked)
                Begin();
            else if (!held && listening && !released)
            {
                released = true;
                releasedAt = Time.realtimeSinceStartup;
            }

            if (offline)
                TickOffline(canTalk);
            else if (listening && (finishNow || (released && Time.realtimeSinceStartup - releasedAt >= ResultWaitSeconds)))
            {
                listening = false;
                blocked = true;
                StopRecognizer();
                string line = (heard.ToString() + hypothesis).Trim();
                Clear();
                Deliver(line, canTalk);
            }
        }

        static void TickOffline(bool canTalk)
        {
            if (listening && (released || NpcWhisper.RecordedSeconds >= NpcWhisper.MaxSeconds))
            {
                listening = false;
                blocked = true;
                string error = NpcWhisper.StopRecording();
                if (error == null)
                    error = NpcWhisper.StartTranscribe(model, Prompt());
                if (error != null)
                    NpcHud.Say(error, 6f);
                else
                    understanding = true;
            }
            string text, failure;
            if (understanding && NpcWhisper.TryGetText(out text, out failure))
            {
                understanding = false;
                if (failure != null)
                {
                    Debug.LogWarning("NPC Minds voice input: " + failure);
                    NpcHud.Say("Voice input: " + failure, 6f);
                }
                else
                    Deliver(text, canTalk);
            }
        }

        /// <summary>The talk window closed: stop listening and drop what was heard.</summary>
        public static void Cancel()
        {
            StopRecognizer();
            NpcWhisper.Cancel();
            listening = false;
            understanding = false;
            vrHeld = false;
            waitingLine = null;
            Clear();
        }

        /// <summary>Says the line that waited for the NPC to finish, or drops it when the talk moved on.</summary>
        static void SayWaitingLine(bool canTalk)
        {
            if (waitingLine == null)
                return;
            if (TalkChatPanel.Locked || NpcSession.Current == null)
                waitingLine = null;
            else if (NpcBrain.Busy)
            {
                // Reason: a line typed while they think must still be here when the reply arrives.
                if (Time.realtimeSinceStartup - waitingSince > WaitingLineSeconds)
                    waitingSince = Time.realtimeSinceStartup;
            }
            else if (Time.realtimeSinceStartup - waitingSince > WaitingLineSeconds)
                waitingLine = null;
            else if (canTalk)
            {
                string line = waitingLine;
                waitingLine = null;
                TalkWindowBridge.Say(line);
            }
        }

        static void Begin()
        {
            blocked = true;
            if (NpcSession.Current == null)
            {
                NpcHud.Say("NPC Minds: this person cannot be spoken to freely.");
                return;
            }
            if (TalkChatPanel.Locked)
            {
                NpcHud.Say("The conversation is over.");
                return;
            }
            bool online, accurate;
            string mic;
            NpcModSettings.ReadVoice(out online, out accurate, out mic);
            // Reason: "Headset Microphone" is the stock choice for VR. On a monitor the headset lies on the desk,
            // yet Windows still lists its microphone and it records silence, so the Windows default one is used.
            if (!InVr && string.Equals(mic, NpcModSettings.StockMicrophone, StringComparison.OrdinalIgnoreCase))
                mic = "";
            offline = !online;
            if (offline ? !BeginOffline(accurate, mic) : !BeginOnline())
                return;
            // Reason: the NPC's own voice would otherwise be heard and taken as the player's words.
            if (ModManager.Instance != null)
                ModManager.Instance.SendModMessage("NPC Voices", "Stop");
            blocked = false;
            listening = true;
            released = false;
            finishNow = false;
            TalkChatPanel.SetActive(true);
        }

        static bool BeginOffline(bool accurate, string mic)
        {
            model = accurate ? NpcWhisper.AccurateModel : NpcWhisper.FastModel;
            if (!NpcWhisper.IsInstalled(model))
            {
                if (NpcWhisper.Installing || NpcWhisper.StartInstall(model))
                {
                    installNotice = true;
                    NpcHud.Say("Downloading offline voice input (once, " + (accurate ? "about 470 MB" : "about 150 MB") +
                               "). Keep playing; you will be told when it is ready.", 8f);
                }
                else
                    NpcHud.Say("Offline voice input could not be downloaded.", 6f);
                return false;
            }
            Clear();
            string error = NpcWhisper.StartRecording(mic);
            if (error != null)
            {
                NpcHud.Say(error, 6f);
                return false;
            }
            return true;
        }

        static bool BeginOnline()
        {
            if (!UnityEngine.Windows.Speech.PhraseRecognitionSystem.isSupported)
            {
                NpcHud.Say("Windows speech recognition is not available on this PC; choose Offline in NPC Minds > Voice input.", 6f);
                return false;
            }
            try
            {
                if (recognizer == null)
                {
                    recognizer = new UnityEngine.Windows.Speech.DictationRecognizer();
                    recognizer.InitialSilenceTimeoutSeconds = SessionTimeoutSeconds;
                    recognizer.AutoSilenceTimeoutSeconds = SessionTimeoutSeconds;
                    recognizer.DictationResult += OnResult;
                    recognizer.DictationHypothesis += OnHypothesis;
                    recognizer.DictationComplete += OnComplete;
                    recognizer.DictationError += OnError;
                }
                Clear();
                if (recognizer.Status != UnityEngine.Windows.Speech.SpeechSystemStatus.Running)
                    recognizer.Start();
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("NPC Minds voice input: " + ex.Message);
                NpcHud.Say("Voice input could not start: " + ex.Message, 6f);
                return false;
            }
        }

        /// <summary>Names whisper should expect, so they come out spelled as in the game.</summary>
        static string Prompt()
        {
            NpcSession s = NpcSession.Current;
            string who = s != null && s.Profile != null ? s.Profile.Name + ", " : "";
            PlayerGPS gps = GameManager.Instance.PlayerGPS;
            string town = gps != null && gps.CurrentLocation.Loaded ? gps.CurrentLocation.Name + ", " : "";
            return "Talking to " + who + "in " + town + "Daggerfall: Mages Guild, Fighters Guild, Thieves Guild, " +
                   "Dark Brotherhood, temple, tavern, Wayrest, Sentinel, Iliac Bay.";
        }

        /// <summary>A line typed while they are still thinking. It is said when the reply arrives.</summary>
        public static void HoldForReply(string line)
        {
            if (string.IsNullOrEmpty(line) || TalkChatPanel.Locked || NpcSession.Current == null)
                return;
            line = char.ToUpper(line[0]) + line.Substring(1);
            if (NpcBrain.Busy)
            {
                waitingLine = line;
                waitingSince = Time.realtimeSinceStartup;
                return;
            }
            TalkWindowBridge.Say(line);
        }

        static void Deliver(string line, bool canTalk)
        {
            Debug.Log("NPC Minds voice input heard: \"" + line + "\"");
            if (!canTalk)
                return;
            if (string.IsNullOrEmpty(line))
            {
                NpcHud.Say("Nothing was understood. Hold " + HoldName + ", speak, then let go.");
                return;
            }
            if (TalkChatPanel.Locked || NpcSession.Current == null)
                return;
            line = char.ToUpper(line[0]) + line.Substring(1);
            // Reason: the loudness was measured when the recording stopped; it belongs to these words.
            NpcVoiceTone.Bind(line);
            if (NpcBrain.Busy)
            {
                waitingLine = line;
                waitingSince = Time.realtimeSinceStartup;
                return;
            }
            TalkWindowBridge.Say(line);
        }

        static void OnResult(string text, UnityEngine.Windows.Speech.ConfidenceLevel confidence)
        {
            if (!listening || string.IsNullOrEmpty(text))
                return;
            heard.Append(text).Append(' ');
            hypothesis = "";
            if (released)
                finishNow = true;
        }

        static void OnHypothesis(string text)
        {
            if (listening)
                hypothesis = text ?? "";
        }

        static void OnComplete(UnityEngine.Windows.Speech.DictationCompletionCause cause)
        {
            if (!listening)
                return;
            if (cause == UnityEngine.Windows.Speech.DictationCompletionCause.MicrophoneUnavailable)
                Fail("No microphone found. In Windows sound settings, make the headset microphone the default recording device.");
            else if (cause == UnityEngine.Windows.Speech.DictationCompletionCause.NetworkFailure)
                Fail("Windows online speech needs the internet. Choose Offline in NPC Minds > Voice input.");
            else
                finishNow = true;
        }

        static void OnError(string error, int hresult)
        {
            Debug.LogWarning("NPC Minds voice input error " + hresult.ToString("X8") + ": " + error);
            if (hresult == SpeechPrivacyOff)
                Fail("Windows online speech is off (Settings > Privacy > Speech). Or choose Offline in NPC Minds > Voice input.");
            else
                Fail("Voice input failed: " + error);
        }

        static void Fail(string message)
        {
            NpcHud.Say(message, 8f);
            listening = false;
            blocked = true;
            StopRecognizer();
            Clear();
        }

        static void StopRecognizer()
        {
            try
            {
                if (recognizer != null && recognizer.Status == UnityEngine.Windows.Speech.SpeechSystemStatus.Running)
                    recognizer.Stop();
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("NPC Minds voice input stop: " + ex.Message);
            }
        }

        static void Clear()
        {
            heard.Length = 0;
            hypothesis = "";
            finishNow = false;
        }
    }
}
