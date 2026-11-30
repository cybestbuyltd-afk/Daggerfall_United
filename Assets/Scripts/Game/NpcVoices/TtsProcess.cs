// NPC Voices - one background text-to-speech process for the session (Piper, or the Python voice server for
// Kokoro / Chatterbox). Each request is a JSON line on its stdin; the process writes a WAV file into the cache
// folder and prints the file's name on stdout when done.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace NpcVoices
{
    public abstract class TtsProcess
    {
        System.Diagnostics.Process process;
        readonly Queue<string> finished = new Queue<string>();
        readonly object finishedLock = new object();
        int nextId;

        public string LastError { get; protected set; }

        /// <summary>The last run died because Windows ran out of memory (page file full) or the graphics card did.</summary>
        public bool OutOfMemory { get; private set; }

        /// <summary>Short name for messages ("Piper", "Kokoro", "Chatterbox").</summary>
        public abstract string Name { get; }

        /// <summary>The program and its voice files are on disk.</summary>
        public abstract bool Installed { get; }

        /// <summary>True when the speaking speed is fixed when the process starts (a changed speed restarts it).</summary>
        public virtual bool SpeedFixedAtStart { get { return false; } }

        /// <summary>Seconds before a line the process never answered is forgotten.</summary>
        public virtual float TimeoutSeconds { get { return 20f; } }

        /// <summary>Seconds Stop waits for the process to exit by itself before it is killed.</summary>
        protected virtual int ExitWaitMs { get { return 500; } }

        public static string CacheDir { get { return Path.Combine(PiperEngine.Root, "cache"); } }

        public bool Running
        {
            get
            {
                try { return process != null && !process.HasExited; }
                catch (Exception) { return false; }
            }
        }

        public abstract bool Start(float speed);

        /// <summary>The JSON line for one request; outputFile is a bare file name inside the cache folder.</summary>
        protected abstract string BuildRequest(string text, string key, string gender, float speed, string outputFile);

        protected bool Launch(string exe, string arguments, Dictionary<string, string> environment)
        {
            Stop();
            Directory.CreateDirectory(CacheDir);
            foreach (string old in Directory.GetFiles(CacheDir, "*.wav"))
                TryDelete(old);
            var info = new System.Diagnostics.ProcessStartInfo
            {
                FileName = exe,
                Arguments = arguments,
                // Reason: Piper drops absolute output paths, so files are named relative to the cache folder
                WorkingDirectory = CacheDir,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            OutOfMemory = false;
            if (environment != null)
                foreach (KeyValuePair<string, string> pair in environment)
                    info.EnvironmentVariables[pair.Key] = pair.Value;
            try
            {
                process = new System.Diagnostics.Process { StartInfo = info, EnableRaisingEvents = true };
                process.OutputDataReceived += (sender, e) =>
                {
                    if (string.IsNullOrEmpty(e.Data))
                        return;
                    lock (finishedLock)
                        finished.Enqueue(e.Data.Trim());
                };
                process.ErrorDataReceived += (sender, e) =>
                {
                    if (string.IsNullOrEmpty(e.Data))
                        return;
                    // #region agent log
                    if (e.Data.StartsWith("DBG "))
                    {
                        VoiceDebugLog.Write("CB", "npc_voice_server.py", "server", e.Data.Substring(4));
                        return;
                    }
                    if (e.Data.Contains("Error") || e.Data.Contains("Traceback"))
                        VoiceDebugLog.Write("C", "npc_voice_server.py", "server stderr", "{\"line\":" + SpeechText.JsonString(e.Data) + "}");
                    // #endregion
                    if (IsOutOfMemory(e.Data))
                        OutOfMemory = true;
                    LastError = e.Data;
                };
                process.Start();
                // #region agent log
                VoiceDebugLog.Write("A", "TtsProcess.Launch", "engine process started", "{\"engine\":" + SpeechText.JsonString(Name) + "}");
                // #endregion
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                return true;
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
                process = null;
                return false;
            }
        }

        /// <summary>Queues a line for synthesis; returns its request id, or -1 if the process is not running.</summary>
        public int Request(string text, string key, string gender, float speed)
        {
            if (!Running)
                return -1;
            int id = ++nextId;
            string line = BuildRequest(text, key, gender, speed, "v" + id + ".wav");
            try
            {
                process.StandardInput.WriteLine(line);
                process.StandardInput.Flush();
                return id;
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
                return -1;
            }
        }

        /// <summary>Drops lines still waiting in the process (the one being voiced finishes); no-op if unsupported.</summary>
        public void CancelPending()
        {
            if (!SupportsCancel || !Running)
                return;
            try
            {
                process.StandardInput.WriteLine("{\"cancel\":true}");
                process.StandardInput.Flush();
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
            }
        }

        /// <summary>True when the process understands {"cancel":true} (Piper does not, but it is fast enough not to need it).</summary>
        protected virtual bool SupportsCancel { get { return false; } }

        /// <summary>Next finished request: its id and the full path of its WAV file.</summary>
        public bool TryGetFinished(out int id, out string path)
        {
            id = -1;
            path = null;
            string line;
            lock (finishedLock)
            {
                if (finished.Count == 0)
                    return false;
                line = finished.Dequeue();
            }
            Match m = Regex.Match(line, @"v(\d+)\.wav$");
            if (m.Success)
                id = int.Parse(m.Groups[1].Value);
            path = Path.Combine(CacheDir, Path.GetFileName(line));
            return true;
        }

        public void Stop()
        {
            if (process == null)
                return;
            try
            {
                // Reason: closing stdin lets the process finish and exit on its own (the Python server also frees
                // the graphics card that way); Kill is the fallback
                process.StandardInput.Close();
                if (!process.WaitForExit(ExitWaitMs))
                    process.Kill();
            }
            catch (Exception) { }
            process = null;
            lock (finishedLock)
                finished.Clear();
        }

        /// <summary>For engines that see before starting that Windows has too little memory left for them.</summary>
        protected void MarkOutOfMemory()
        {
            OutOfMemory = true;
        }

        static bool IsOutOfMemory(string line)
        {
            // Reason: os error 1455 means the Windows commit limit (RAM + page file) is used up; every retry would
            // take memory from the game too, so these errors must stop the restarts at once
            return line.Contains("os error 1455") || line.Contains("paging file is too small") ||
                   line.Contains("MemoryError") || line.Contains("CUDA out of memory") ||
                   line.Contains("OutOfMemoryError");
        }

        public static void TryDelete(string path)
        {
            try { File.Delete(path); }
            catch (Exception) { }
        }
    }
}
