// NPC Voices - Kokoro (natural voices, CPU) or Chatterbox (expressive voices, graphics card), run by the Python
// voice server in their own folder under NpcVoices. NeuralInstaller puts Python, the engine and its model there.
using System.Collections.Generic;
using System.IO;

namespace NpcVoices
{
    public class NeuralEngine : TtsProcess
    {
        public const string KokoroKind = "kokoro";
        public const string ChatterboxKind = "chatterbox";

        /// <summary>Chatterbox emotion strength (0.25 calm - 1.5 very theatrical); set from the mod settings.</summary>
        public static float Expressiveness = 0.5f;

        // Reason: measured peak commit of Chatterbox while loading is 9.8 GB (its graphics-card memory counts too on
        // Windows), plus about 1 GB so the game keeps room to breathe
        const double ChatterboxNeedsGB = 11.0;

        readonly string kind;

        public NeuralEngine(string kind)
        {
            this.kind = kind;
        }

        public string Kind { get { return kind; } }
        public string Folder { get { return FolderOf(kind); } }
        public static string FolderOf(string kind) { return Path.Combine(PiperEngine.Root, kind); }
        public static string PythonOf(string kind) { return Path.Combine(Path.Combine(Path.Combine(FolderOf(kind), "venv"), "Scripts"), "python.exe"); }
        public static string ReadyMarkerOf(string kind) { return Path.Combine(FolderOf(kind), "ready.txt"); }
        public static string TempDir { get { return Path.Combine(PiperEngine.Root, "tmp"); } }

        public override string Name { get { return kind == KokoroKind ? "Kokoro" : "Chatterbox"; } }
        public override bool Installed { get { return File.Exists(PythonOf(kind)) && File.Exists(ReadyMarkerOf(kind)); } }

        // Reason: Chatterbox loads a large model and may wait behind other lines on the graphics card
        public override float TimeoutSeconds { get { return kind == KokoroKind ? 30f : 90f; } }
        protected override int ExitWaitMs { get { return 3000; } }
        protected override bool SupportsCancel { get { return true; } }

        public override bool Start(float speed)
        {
            if (!Installed)
            {
                LastError = Name + " is not installed in " + Folder;
                return false;
            }
            if (kind == ChatterboxKind)
            {
                double free = WindowsMemory.FreeCommitGB();
                if (free >= 0 && free < ChatterboxNeedsGB)
                {
                    LastError = "only " + free.ToString("0.0") + " GB of memory left in Windows (RAM + page file); Chatterbox needs about " +
                                ChatterboxNeedsGB.ToString("0") + " GB";
                    MarkOutOfMemory();
                    return false;
                }
            }
            string script = VoiceServerScript.Write(Folder);
            string temp = TempDir;
            Directory.CreateDirectory(temp);
            var env = new Dictionary<string, string>
            {
                { "PYTHONIOENCODING", "utf-8" },
                { "PYTHONUNBUFFERED", "1" },
                // Reason: programs inside LocalLow run at Low integrity and may not write to %TEMP% (the phonemizer
                // failed with "No usable temporary directory"), so temp files stay inside NpcVoices
                { "TEMP", temp },
                { "TMP", temp },
                // Reason: Chatterbox downloads its model through Hugging Face; keep it inside the NpcVoices folder
                { "HF_HOME", Path.Combine(Folder, "hf") },
            };
            return Launch(PythonOf(kind), "-u \"" + script + "\" --engine " + kind + " --dir \"" + Folder + "\" --cache \"" +
                          CacheDir + "\"", env);
        }

        protected override string BuildRequest(string text, string key, string gender, float speed, string outputFile)
        {
            System.Globalization.CultureInfo inv = System.Globalization.CultureInfo.InvariantCulture;
            return "{\"text\":" + SpeechText.JsonString(text) +
                   ",\"key\":" + SpeechText.JsonString(key ?? "") +
                   ",\"gender\":" + SpeechText.JsonString(gender ?? "") +
                   ",\"kokoro\":" + SpeechText.JsonString(VoiceHeld.Kokoro ?? "") +
                   ",\"clip\":" + SpeechText.JsonString(VoiceHeld.Clip ?? "") +
                   ",\"speed\":" + speed.ToString("0.00", inv) +
                   ",\"exaggeration\":" + Expressiveness.ToString("0.00", inv) +
                   ",\"output_file\":\"" + outputFile + "\"}";
        }
    }
}
