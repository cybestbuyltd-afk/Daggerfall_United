// NPC Minds - offline speech-to-text: records the microphone with Unity and runs whisper.cpp (whisper-cli) on the
// recording. whisper and its English model are downloaded once, on first use, into the game's data folder.
using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace NpcMinds
{
    public static class NpcWhisper
    {
        const string ZipUrl = "https://github.com/ggml-org/whisper.cpp/releases/download/v1.9.2/whisper-bin-x64.zip";
        const string ModelUrl = "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/";
        public const string FastModel = "ggml-base.en.bin";
        public const string AccurateModel = "ggml-small.en.bin";
        public const int MaxSeconds = 30;
        const int WantedRate = 16000;
        // Reason: below this peak level the recording is silence (muted mic, or Windows blocks microphone access).
        const float SilentPeak = 0.004f;

        static System.Diagnostics.Process installer, worker;
        static readonly StringBuilder output = new StringBuilder();
        static readonly object outputLock = new object();
        static AudioClip clip;
        static string device;
        static int rate;
        static float recordStart;
        static bool listedDevices;

        /// <summary>Shared by the flat and VR games (same persistent data folder).</summary>
        public static string Root { get { return Path.Combine(Application.persistentDataPath, "NpcListen"); } }
        /// <summary>whisper and its model as they come with the game (nothing to download); may not exist.</summary>
        static string Shipped { get { return Path.Combine(Application.streamingAssetsPath, "NpcListen"); } }
        static string WavPath { get { return Path.Combine(Root, "said.wav"); } }

        /// <summary>whisper-cli: the copy that comes with the game, else the downloaded one.</summary>
        static string Exe
        {
            get
            {
                string shipped = Path.Combine(Path.Combine(Shipped, "Release"), "whisper-cli.exe");
                return File.Exists(shipped) ? shipped : Path.Combine(Path.Combine(Root, "Release"), "whisper-cli.exe");
            }
        }

        /// <summary>The model file: the copy that comes with the game, else the downloaded one.</summary>
        static string ModelPath(string model)
        {
            string shipped = Path.Combine(Shipped, model);
            return File.Exists(shipped) ? shipped : Path.Combine(Root, model);
        }

        public static bool IsInstalled(string model)
        {
            return File.Exists(Exe) && File.Exists(ModelPath(model));
        }

        public static bool Installing
        {
            get
            {
                try { return installer != null && !installer.HasExited; }
                catch (Exception) { return false; }
            }
        }

        /// <summary>Downloads whisper (8 MB) and the model in a hidden PowerShell, so the game keeps running.</summary>
        public static bool StartInstall(string model)
        {
            if (Installing)
                return true;
            string root = Root.Replace("'", "''");
            string script =
                "$ErrorActionPreference='Stop'; $ProgressPreference='SilentlyContinue';" +
                "[Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12;" +
                "$root='" + root + "'; New-Item -ItemType Directory -Force $root | Out-Null;" +
                "if (!(Test-Path (Join-Path $root 'Release\\whisper-cli.exe'))) {" +
                "  $zip=Join-Path $root 'whisper.zip'; Invoke-WebRequest '" + ZipUrl + "' -OutFile $zip;" +
                "  Expand-Archive $zip -DestinationPath $root -Force; Remove-Item $zip }" +
                "$m=Join-Path $root '" + model + "';" +
                // Reason: download to .part first, so an interrupted download is never mistaken for a model.
                "if (!(Test-Path $m)) { Invoke-WebRequest '" + ModelUrl + model + "' -OutFile ($m+'.part'); Move-Item ($m+'.part') $m -Force }";
            var info = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " +
                            Convert.ToBase64String(Encoding.Unicode.GetBytes(script)),
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            try
            {
                installer = System.Diagnostics.Process.Start(info);
                Debug.Log("NPC Minds voice input: downloading whisper and " + model + " to " + Root);
                return installer != null;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("NPC Minds voice input: could not start the download: " + ex.Message);
                return false;
            }
        }

        public static bool Recording { get { return clip != null; } }

        public static float RecordedSeconds { get { return clip != null ? Time.realtimeSinceStartup - recordStart : 0f; } }

        /// <summary>Starts recording from the first microphone whose name contains micHint (else the Windows default). Returns an error or null.</summary>
        public static string StartRecording(string micHint)
        {
            string[] devices = Microphone.devices;
            if (devices.Length == 0)
                return "No microphone found. Connect the headset (Quest Link) or a microphone.";
            if (!listedDevices)
            {
                listedDevices = true;
                Debug.Log("NPC Minds voice input: microphones: " + string.Join(", ", devices));
            }
            device = null;
            if (!string.IsNullOrEmpty(micHint))
                foreach (string d in devices)
                    if (d.IndexOf(micHint, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        device = d;
                        break;
                    }
            int min, max;
            Microphone.GetDeviceCaps(device, out min, out max);
            // Reason: 0/0 means any rate; whisper works at 16 kHz, so that is asked for when the device allows it.
            rate = min == 0 && max == 0 ? WantedRate : Mathf.Clamp(WantedRate, min, max);
            clip = Microphone.Start(device, false, MaxSeconds, rate);
            if (clip == null)
                return "The microphone could not be opened.";
            recordStart = Time.realtimeSinceStartup;
            Debug.Log("NPC Minds voice input: recording from " + (device ?? "the default microphone") + " at " + rate + " Hz.");
            return null;
        }

        /// <summary>Stops recording and writes the WAV for whisper. Returns an error or null.</summary>
        public static string StopRecording()
        {
            if (clip == null)
                return "Nothing was recorded.";
            int position = Microphone.GetPosition(device);
            float seconds = Time.realtimeSinceStartup - recordStart;
            Microphone.End(device);
            AudioClip recorded = clip;
            clip = null;
            // Reason: a clip that ran to its full length reports position 0.
            if (position <= 0)
                position = Mathf.Min(recorded.samples, Mathf.RoundToInt(seconds * rate));
            if (position < rate / 4)
                return "That was too short. Keep holding while you speak.";
            int channels = recorded.channels;
            var samples = new float[position * channels];
            recorded.GetData(samples, 0);
            UnityEngine.Object.Destroy(recorded);
            float peak = 0f;
            double sum = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                float a = Mathf.Abs(samples[i]);
                if (a > peak)
                    peak = a;
                sum += a * a;
            }
            if (peak < SilentPeak)
                return "No sound came from " + (device ?? "the Windows default microphone") + ". Check it is not muted and that Windows " +
                       "Settings > Privacy > Microphone lets desktop apps use it, or name another one in NPC Minds settings > Voice input > Microphone.";
            // Reason: the person should hear a shout. The level is kept with the recording until the words come back.
            float rms = samples.Length > 0 ? Mathf.Sqrt((float)(sum / samples.Length)) : 0f;
            NpcVoiceTone.Measure(peak, rms);
            try
            {
                Directory.CreateDirectory(Root);
                WriteWav(WavPath, samples, channels, rate);
            }
            catch (Exception ex)
            {
                NpcVoiceTone.Clear();
                return "Could not save the recording: " + ex.Message;
            }
            return null;
        }

        public static bool Transcribing { get { return worker != null; } }

        /// <summary>Runs whisper-cli on the saved recording; prompt lists names it should expect. Returns an error or null.</summary>
        public static string StartTranscribe(string model, string prompt)
        {
            lock (outputLock)
                output.Length = 0;
            // Reason: a quarter of the cores keeps the game's own threads free in VR.
            int threads = Mathf.Clamp(SystemInfo.processorCount / 4, 2, 8);
            var info = new System.Diagnostics.ProcessStartInfo
            {
                FileName = Exe,
                Arguments = "-m \"" + ModelPath(model) + "\" -f \"" + WavPath + "\" -nt -np -l en -t " + threads +
                            " --prompt \"" + prompt.Replace("\"", "") + "\"",
                WorkingDirectory = Root,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
            };
            try
            {
                worker = new System.Diagnostics.Process { StartInfo = info };
                worker.OutputDataReceived += (sender, e) =>
                {
                    if (e.Data != null)
                        lock (outputLock)
                            output.Append(e.Data).Append(' ');
                };
                // Reason: whisper logs to stderr; it must be read, or a full pipe would stall the process.
                worker.ErrorDataReceived += (sender, e) => { };
                worker.Start();
                worker.BeginOutputReadLine();
                worker.BeginErrorReadLine();
                return null;
            }
            catch (Exception ex)
            {
                worker = null;
                return "whisper could not start: " + ex.Message;
            }
        }

        /// <summary>True once whisper has finished: text is what was said (may be empty), error is set if it failed.</summary>
        public static bool TryGetText(out string text, out string error)
        {
            text = null;
            error = null;
            if (worker == null)
                return false;
            try
            {
                if (!worker.HasExited)
                    return false;
                // Reason: the parameterless wait also waits for the last redirected output lines.
                worker.WaitForExit();
                if (worker.ExitCode != 0)
                    error = "whisper failed (code " + worker.ExitCode + ").";
            }
            catch (Exception ex)
            {
                error = ex.Message;
            }
            worker = null;
            lock (outputLock)
                text = Clean(output.ToString());
            return true;
        }

        public static void Cancel()
        {
            NpcVoiceTone.Clear();
            if (clip != null)
            {
                Microphone.End(device);
                UnityEngine.Object.Destroy(clip);
                clip = null;
            }
            if (worker != null)
            {
                try { if (!worker.HasExited) worker.Kill(); }
                catch (Exception) { }
                worker = null;
            }
        }

        /// <summary>Drops whisper's sound notes such as [BLANK_AUDIO] or (wind blowing).</summary>
        static string Clean(string text)
        {
            text = System.Text.RegularExpressions.Regex.Replace(text ?? "", @"\[[^\]]*\]|\([^)]*\)|\*[^*]*\*", " ");
            return System.Text.RegularExpressions.Regex.Replace(text, @"\s+", " ").Trim();
        }

        static void WriteWav(string path, float[] samples, int channels, int sampleRate)
        {
            using (var w = new BinaryWriter(File.Create(path)))
            {
                int bytes = samples.Length * 2;
                w.Write(Encoding.ASCII.GetBytes("RIFF"));
                w.Write(36 + bytes);
                w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                w.Write(16);
                w.Write((short)1);
                w.Write((short)channels);
                w.Write(sampleRate);
                w.Write(sampleRate * channels * 2);
                w.Write((short)(channels * 2));
                w.Write((short)16);
                w.Write(Encoding.ASCII.GetBytes("data"));
                w.Write(bytes);
                for (int i = 0; i < samples.Length; i++)
                    w.Write((short)Mathf.Clamp(Mathf.RoundToInt(samples[i] * 32767f), -32768, 32767));
            }
        }
    }
}
