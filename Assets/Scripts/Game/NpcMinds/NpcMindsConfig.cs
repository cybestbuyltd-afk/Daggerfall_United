// NPC Minds - settings file + API key file (OpenRouter / OpenAI / custom OpenAI-compatible server)
using System;
using System.IO;
using FullSerializer;
using UnityEngine;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace NpcMinds
{
    [Serializable]
    public class NpcMindsSettings
    {
        public bool AiEnabled = true;
        public string Provider = "OpenRouter";          // OpenRouter | OpenAI | Custom
        public string Model = "openai/gpt-4o-mini";
        public string CustomBaseUrl = "http://localhost:1234/v1";
        public float Temperature = 0.9f;
        public int MaxTokens = 700;
        public int TimeoutSeconds = 40;
        public string ReplyLength = "Short";            // Short | Medium | Long
        public string TalkKey = "G";
        public string SettingsKey = "F10";
        public string JournalKey = "J";
        public bool JournalAnimations = true;           // false = reduced motion: no page turn, no pulsing glow
        public bool AllowQuests = true;
        public bool AllowGifts = true;
        public int MaxGiftGold = 50;
        public bool AllowRumors = true;
        public bool LifeBetweenVisits = true;
        public bool SocietySim = true;
        public bool AllowDeaths = true;
        // Reason: T5.05 - 0 off, 1 normal, up to 3 for severe outbreak testing.
        public float ContagionRate = 1f;
        public bool AllowCompanions = true;
        public bool AiVanillaAnswers = true;      // the AI speaks the answers of the vanilla topic list too
        public bool ClassicTalk = true;           // true = the old stone talk window; false = the new screen
        public bool TalkStyleChosen;              // false until the player picks one; until then the classic window is used
        public bool AllowHostility = true;        // insulted NPCs can call the watch, a defender, fight or rally a mob
        public bool AllowRomance = true;          // flirting, sweethearts, a partner who shares her home, going out together
        public bool NpcsApproach = true;          // townsfolk walk up to the player to ask for help, ask questions or confront them
        public bool AllowStories = true;          // NPCs carry out real plans with the player; big ones grow into stories
        public bool StreetChatter = true;         // townsfolk stop and talk to each other where the player can overhear
        // Reason: Fix.md truth-first - invented AI outcomes must not become world facts by default.
        public bool StrictTruth = true;           // ON: nothing the AI says becomes real; any sentence not already true in the world is cut
        public int MemoryLength = 12;
        public string ExtraPrompt = "";
        public string ModSettingsStamp = "";      // the MODS-screen settings last mirrored; a difference means the player changed them there
        // Reason: T8.07 - configurable society caps (0 = use NpcLimits defaults).
        public int MaxAgents;
        public int MaxLedgerEvents;
        public int MaxActivePlans;
        public int MaxCatchUpDays;
        public int MaxOffscreenTowns;
        public int MaxHistory;
        public int MaxBuildingProjects;
        public int MaxOpenQuests;
    }

    public static class NpcMindsConfig
    {
        public const string OpenRouterUrl = "https://openrouter.ai/api/v1/chat/completions";
        public const string OpenAiUrl = "https://api.openai.com/v1/chat/completions";
        public const string DefaultOpenRouterModel = "openai/gpt-4o-mini";
        public const string DefaultOpenAiModel = "gpt-4o-mini";

        static readonly fsSerializer Serializer = ModManager._serializer;
        static NpcMindsSettings settings;
        static string cachedKey;

        public static string Directory
        {
            get
            {
                string dir = Path.Combine(Application.persistentDataPath, "NpcMinds");
                if (!System.IO.Directory.Exists(dir))
                    System.IO.Directory.CreateDirectory(dir);
                return dir;
            }
        }

        public static string ConfigPath { get { return Path.Combine(Directory, "config.json"); } }
        public static string KeyPath { get { return Path.Combine(Directory, "api_key.txt"); } }

        public static NpcMindsSettings Settings
        {
            get
            {
                if (settings == null)
                    Load();
                return settings;
            }
        }

        public static void Load()
        {
            settings = null;
            cachedKey = null;
            try
            {
                if (File.Exists(ConfigPath))
                {
                    fsData data;
                    if (fsJsonParser.Parse(File.ReadAllText(ConfigPath), out data).Succeeded)
                    {
                        NpcMindsSettings loaded = null;
                        if (Serializer.TryDeserialize(data, ref loaded).Succeeded && loaded != null)
                            settings = loaded;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("NPC Minds config load: " + ex.Message);
            }

            if (settings == null)
            {
                settings = new NpcMindsSettings();
                Save();
            }
            // Reason: the new screen shipped as the default and was written into existing files; a player who never
            // picked a window gets the classic one, and a pick (start screen or F10) is kept.
            if (!settings.TalkStyleChosen)
                settings.ClassicTalk = true;
            EnsureKeyFile();
        }

        public static void Save()
        {
            NpcModSettings.Mirror();
            try
            {
                fsData data;
                Serializer.TrySerialize(settings ?? new NpcMindsSettings(), out data);
                File.WriteAllText(ConfigPath, fsJsonPrinter.PrettyJson(data));
            }
            catch (Exception ex)
            {
                Debug.LogWarning("NPC Minds config save: " + ex.Message);
            }
        }

        static void EnsureKeyFile()
        {
            if (File.Exists(KeyPath))
                return;
            try
            {
                File.WriteAllText(KeyPath,
                    "# Paste your OpenRouter key (sk-or-...) or OpenAI key (sk-...) on the line below.\n" +
                    "# Lines starting with # are ignored. Save the file, then press F10 > Reload in game.\n");
            }
            catch (Exception ex)
            {
                Debug.LogWarning("NPC Minds key file: " + ex.Message);
            }
        }

        /// <summary>First non-comment line of api_key.txt.</summary>
        public static string ApiKey
        {
            get
            {
                if (cachedKey != null)
                    return cachedKey;
                cachedKey = "";
                try
                {
                    if (File.Exists(KeyPath))
                    {
                        foreach (string raw in File.ReadAllLines(KeyPath))
                        {
                            string line = raw.Trim();
                            if (line.Length > 0 && !line.StartsWith("#"))
                            {
                                cachedKey = line;
                                break;
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("NPC Minds key read: " + ex.Message);
                }
                return cachedKey;
            }
        }

        public static void SetApiKey(string key)
        {
            key = (key ?? "").Trim();
            try
            {
                File.WriteAllText(KeyPath,
                    "# NPC Minds API key (OpenRouter or OpenAI). Lines starting with # are ignored.\n" + key + "\n");
                cachedKey = key;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("NPC Minds key save: " + ex.Message);
            }
        }

        public static bool HasKey
        {
            get { return Settings.Provider == "Custom" || ApiKey.Length > 8; }
        }

        public static string MaskedKey()
        {
            string k = ApiKey;
            if (k.Length <= 8)
                return "not set";
            return k.Substring(0, 5) + "..." + k.Substring(k.Length - 4);
        }

        public static string Endpoint()
        {
            switch (Settings.Provider)
            {
                case "OpenAI":
                    return OpenAiUrl;
                case "Custom":
                    string baseUrl = (Settings.CustomBaseUrl ?? "").TrimEnd('/');
                    return baseUrl.EndsWith("/chat/completions") ? baseUrl : baseUrl + "/chat/completions";
                default:
                    return OpenRouterUrl;
            }
        }

        /// <summary>Cycles provider and swaps in a matching default model if the old one obviously belongs to the other host.</summary>
        public static void NextProvider()
        {
            NpcMindsSettings s = Settings;
            if (s.Provider == "OpenRouter")
            {
                s.Provider = "OpenAI";
                if (s.Model.Contains("/"))
                    s.Model = DefaultOpenAiModel;
            }
            else if (s.Provider == "OpenAI")
            {
                s.Provider = "Custom";
            }
            else
            {
                s.Provider = "OpenRouter";
                if (!s.Model.Contains("/"))
                    s.Model = DefaultOpenRouterModel;
            }
            Save();
        }

        // Reason: the keys are checked every frame; parsing (and a throw for a bad name) once per text is enough.
        static readonly System.Collections.Generic.Dictionary<string, KeyCode> parsedKeys = new System.Collections.Generic.Dictionary<string, KeyCode>();

        public static KeyCode ParseKey(string name, KeyCode fallback)
        {
            if (string.IsNullOrEmpty(name))
                return fallback;
            KeyCode key;
            if (parsedKeys.TryGetValue(name, out key))
                return key == KeyCode.None ? fallback : key;
            try
            {
                key = (KeyCode)Enum.Parse(typeof(KeyCode), name.Trim(), true);
            }
            catch
            {
                key = KeyCode.None;
            }
            if (parsedKeys.Count > 64)
                parsedKeys.Clear();
            parsedKeys[name] = key;
            return key == KeyCode.None ? fallback : key;
        }
    }
}
