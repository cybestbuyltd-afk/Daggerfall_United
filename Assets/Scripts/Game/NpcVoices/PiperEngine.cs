// NPC Voices - Piper (offline neural text-to-speech, 109 British voices): the default engine, always installed first.
using System;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

namespace NpcVoices
{
    public class PiperEngine : TtsProcess
    {
        public const string PreferredModel = "en_GB-vctk-medium.onnx";

        public string ModelName { get; private set; }
        public int SpeakerCount { get; private set; }

        /// <summary>Shared by the flat and VR games (same persistent data folder). Downloads, cache and temp files.</summary>
        public static string Root { get { return Path.Combine(Application.persistentDataPath, "NpcVoices"); } }
        public static string ExePath { get { return Path.Combine(Path.Combine(Home, "piper"), "piper.exe"); } }
        public static string VoicesDir { get { return Path.Combine(Home, "voices"); } }

        static string home;

        /// <summary>
        /// Where Piper and its voice are: the copy that comes with the game (StreamingAssets/NpcVoices, nothing to
        /// download), else the downloaded one under Root.
        /// </summary>
        public static string Home
        {
            get
            {
                // Reason: asked for every time a line is spoken; the game's own files do not change while it runs
                if (home == null)
                {
                    string shipped = Path.Combine(Application.streamingAssetsPath, "NpcVoices");
                    bool complete = File.Exists(Path.Combine(Path.Combine(shipped, "piper"), "piper.exe")) &&
                                    Directory.Exists(Path.Combine(shipped, "voices")) &&
                                    Directory.GetFiles(Path.Combine(shipped, "voices"), "*.onnx").Length > 0;
                    home = complete ? shipped : Root;
                }
                return home;
            }
        }

        public static bool IsInstalled { get { return File.Exists(ExePath) && FindModel() != null; } }

        public override string Name { get { return "Piper"; } }
        public override bool Installed { get { return IsInstalled; } }
        public override bool SpeedFixedAtStart { get { return true; } }

        /// <summary>The preferred multi-speaker voice if present, else the first .onnx voice in the voices folder.</summary>
        public static string FindModel()
        {
            if (!Directory.Exists(VoicesDir))
                return null;
            string preferred = Path.Combine(VoicesDir, PreferredModel);
            if (File.Exists(preferred) && File.Exists(preferred + ".json"))
                return preferred;
            foreach (string file in Directory.GetFiles(VoicesDir, "*.onnx"))
                if (File.Exists(file + ".json"))
                    return file;
            return null;
        }

        public override bool Start(float speed)
        {
            string model = FindModel();
            if (!File.Exists(ExePath) || model == null)
            {
                LastError = "Piper or a voice is missing in " + Home;
                return false;
            }
            ModelName = Path.GetFileName(model);
            SpeakerCount = ReadSpeakerCount(model + ".json");
            // Reason: Piper's length scale is the inverse of speed (above 1 speaks slower)
            float lengthScale = 1f / Mathf.Max(0.5f, speed);
            return Launch(ExePath, "--model \"" + model + "\" --json-input -q --length_scale " +
                          lengthScale.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), null);
        }

        protected override string BuildRequest(string text, string key, string gender, float speed, string outputFile)
        {
            int speaker;
            // Reason: the id kept for this person; the hash is only the first time, before one is kept
            if (!int.TryParse(VoiceHeld.Piper, out speaker) || speaker < 0)
                speaker = VoiceCatalog.Speaker(ModelName, SpeakerCount, key, gender);
            if (SpeakerCount > 1 && speaker >= SpeakerCount)
                speaker = speaker % SpeakerCount;
            return "{\"text\":" + SpeechText.JsonString(text) +
                   (SpeakerCount > 1 ? ",\"speaker_id\":" + speaker : "") +
                   ",\"output_file\":\"" + outputFile + "\"}";
        }

        static int ReadSpeakerCount(string configPath)
        {
            try
            {
                Match m = Regex.Match(File.ReadAllText(configPath), "\"num_speakers\"\\s*:\\s*(\\d+)");
                return m.Success ? int.Parse(m.Groups[1].Value) : 1;
            }
            catch (Exception)
            {
                return 1;
            }
        }
    }
}
