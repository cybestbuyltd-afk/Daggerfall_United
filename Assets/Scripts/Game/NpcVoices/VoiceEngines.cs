// NPC Voices - chooses the voice engine from the mod settings (Piper, Kokoro or Chatterbox), downloads it the first
// time it is chosen, and falls back to Piper while a download runs or when an engine keeps failing.
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game;

namespace NpcVoices
{
    public class VoiceEngines
    {
        public const int PiperChoice = 0, KokoroChoice = 1, ChatterboxChoice = 2, OpenRouterChoice = 3;
        const int MaxStarts = 5;

        readonly PiperEngine piper = new PiperEngine();
        readonly NeuralEngine kokoro = new NeuralEngine(NeuralEngine.KokoroKind);
        readonly NeuralEngine chatterbox = new NeuralEngine(NeuralEngine.ChatterboxKind);
        readonly VoiceInstaller piperInstaller = new VoiceInstaller();
        readonly NeuralInstaller neuralInstaller = new NeuralInstaller();
        readonly Dictionary<string, int> starts = new Dictionary<string, int>();
        readonly HashSet<string> givenUp = new HashSet<string>();
        readonly HashSet<string> downloadTried = new HashSet<string>();
        TtsProcess active;
        float activeSpeed;
        int activeChoice = -1;
        bool piperInstalling, neuralInstalling, piperFailed, missingAnnounced;

        public bool AnyInstalled { get { return PiperEngine.IsInstalled || kokoro.Installed || chatterbox.Installed; } }

        /// <summary>
        /// Called every frame while voices are on: finishes downloads and (re)starts the engine the settings ask for.
        /// Returns the running engine, or null while none can speak yet.
        /// </summary>
        public TtsProcess Ensure(int choice, float speed, bool autoDownload)
        {
            // Reason: the fast path avoids checking files on disk every frame once the chosen engine runs
            bool busy = piperInstalling || neuralInstalling;
            if (!busy && active != null && active.Running && choice == activeChoice &&
                (!active.SpeedFixedAtStart || Mathf.Approximately(activeSpeed, speed)))
                return active;
            PollInstalls();
            TtsProcess target = Target(choice, autoDownload);
            if (target != null && target != piper && !target.Running && target.OutOfMemory)
            {
                GiveUp(target);
                target = Target(choice, autoDownload);
            }
            if (target == null)
                return null;
            activeChoice = choice;
            if (active == target && target.Running && (!target.SpeedFixedAtStart || Mathf.Approximately(activeSpeed, speed)))
                return active;
            if (active != null)
                active.Stop();
            active = null;
            int count;
            starts.TryGetValue(target.Name, out count);
            if (count >= MaxStarts)
            {
                GiveUp(target);
                return null;
            }
            starts[target.Name] = count + 1;
            activeSpeed = speed;
            if (!target.Start(speed))
            {
                Debug.LogWarning("NPC Voices: " + target.Name + " failed to start: " + target.LastError);
                if (target.OutOfMemory)
                    GiveUp(target);
                return null;
            }
            active = target;
            Debug.Log("NPC Voices: " + target.Name + " started" +
                      (target == piper ? " with " + piper.ModelName + " (" + piper.SpeakerCount + " voices)" : ""));
            return active;
        }

        public void StopAll()
        {
            piper.Stop();
            kokoro.Stop();
            chatterbox.Stop();
            active = null;
            activeChoice = -1;
        }

        TtsProcess Target(int choice, bool autoDownload)
        {
            if (!PiperEngine.IsInstalled)
            {
                if (autoDownload && !piperFailed && !piperInstalling)
                    BeginPiperInstall();
                else if ((!autoDownload || piperFailed) && !missingAnnounced)
                {
                    missingAnnounced = true;
                    Say("NPC Voices: Piper is not installed. Turn on Download voices in the mod settings.");
                }
            }
            NeuralEngine wanted = choice == KokoroChoice ? kokoro : choice == ChatterboxChoice ? chatterbox : null;
            // Reason: Kokoro needs about a tenth of Chatterbox's memory, so it is the closer fallback than Piper
            if (wanted == chatterbox && givenUp.Contains(chatterbox.Name) && kokoro.Installed)
                wanted = kokoro;
            if (wanted != null && !givenUp.Contains(wanted.Name))
            {
                if (wanted.Installed)
                    return wanted;
                // Reason: Chatterbox copies Piper's voices, so Piper is always installed first
                if (autoDownload && PiperEngine.IsInstalled && !neuralInstalling && !downloadTried.Contains(wanted.Kind))
                    BeginNeuralInstall(wanted);
            }
            return PiperEngine.IsInstalled ? piper : null;
        }

        void PollInstalls()
        {
            if (piperInstalling && !piperInstaller.Running)
            {
                piperInstalling = false;
                if (PiperEngine.IsInstalled)
                    Say("NPC Voices: voices installed. People now speak out loud.");
                else
                {
                    // Reason: no retry loop - a failed download (offline, blocked) is retried at the next game start
                    piperFailed = true;
                    Debug.LogWarning("NPC Voices: download failed; see " + PiperEngine.Root);
                    Say("NPC Voices: download failed (no internet?). It will try again next time the game starts.");
                }
            }
            if (neuralInstalling && !neuralInstaller.Running)
            {
                neuralInstalling = false;
                NeuralEngine done = neuralInstaller.Kind == NeuralEngine.KokoroKind ? kokoro : chatterbox;
                if (done.Installed)
                    Say("NPC Voices: " + done.Name + " installed. People now speak with " + done.Name + ".");
                else
                {
                    Debug.LogWarning("NPC Voices: " + done.Name + " download failed; see " + done.Folder + "\\install.log");
                    Say("NPC Voices: " + done.Name + " download failed; Piper keeps speaking. See install.log in NpcVoices\\" + done.Kind + ".");
                }
            }
        }

        void BeginPiperInstall()
        {
            if (!piperInstaller.Start())
                return;
            piperInstalling = true;
            Debug.Log("NPC Voices: downloading Piper and voices to " + PiperEngine.Root);
            Say("NPC Voices: downloading voices (about 100 MB, only once)...");
        }

        void BeginNeuralInstall(NeuralEngine engine)
        {
            downloadTried.Add(engine.Kind);
            if (!neuralInstaller.Start(engine.Kind))
                return;
            neuralInstalling = true;
            string size = engine.Kind == NeuralEngine.KokoroKind ? "about 400 MB" : "about 6 GB";
            Debug.Log("NPC Voices: downloading " + engine.Name + " to " + engine.Folder);
            Say("NPC Voices: downloading " + engine.Name + " (" + size + ", only once). Piper speaks until it is ready.");
        }

        void GiveUp(TtsProcess engine)
        {
            if (engine == piper || !givenUp.Add(engine.Name))
                return;
            string fallback = engine == chatterbox && kokoro.Installed && !givenUp.Contains(kokoro.Name) ? "Kokoro" : "Piper";
            Debug.LogWarning("NPC Voices: " + engine.Name + " failed (" + engine.LastError + "); using " + fallback);
            if (engine.OutOfMemory)
                Say("NPC Voices: not enough memory for " + engine.Name + " (Windows page file too small), so " +
                    fallback + " speaks instead. A larger page file fixes it.");
            else
                Say("NPC Voices: " + engine.Name + " keeps failing, so " + fallback + " speaks instead (see Player.log).");
        }

        public static void Say(string text)
        {
            if (DaggerfallUI.HasInstance)
                DaggerfallUI.AddHUDText(text, 5f);
        }
    }
}
