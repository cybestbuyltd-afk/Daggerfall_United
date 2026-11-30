// NPC Minds - every setting in the game's own mod settings window: start screen > MODS > NPC Minds > SETTINGS, or in
// game ESC > Mod settings. They mirror config.json both ways, so the MODS screen, F10 and the setup wizard always agree.
// The API key comes in through "Paste API key from clipboard" (the game's text boxes cannot paste).
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace NpcMinds
{
    public static class NpcModSettings
    {
        static readonly string[] Providers = { "OpenRouter", "OpenAI", "Custom" };
        static readonly string[] Lengths = { "Short", "Medium", "Long" };
        static readonly int[] Gifts = { 0, 25, 50, 100, 250 };

        // "Section.Field": on/off settings, named like the config.json fields they mirror.
        static readonly string[] Toggles =
        {
            "AI.AiEnabled", "AI.AiVanillaAnswers",
            "People.AllowQuests", "People.AllowGifts", "People.AllowRumors", "People.AllowCompanions", "People.AllowRomance",
            "People.NpcsApproach", "People.StreetChatter", "People.AllowStories", "People.StrictTruth", "People.AllowHostility",
            "TownLife.LifeBetweenVisits", "TownLife.SocietySim", "TownLife.AllowDeaths", "Keys.JournalAnimations"
        };
        static readonly string[] Texts = { "AI.Model", "AI.CustomBaseUrl", "Keys.TalkKey", "Keys.JournalKey", "Keys.SettingsKey" };

        static Mod mod;
        static Action onClean;

        /// <summary>Start: settings changed in the MODS screen win; otherwise config.json (F10, wizard) is copied there.</summary>
        public static void Hook(Mod m, Action clean)
        {
            mod = m;
            onClean = clean;
            if (!m.HasSettings)
                return;
            m.LoadSettingsCallback = (settings, change) => FromGame();
            FromGame();
        }

        /// <summary>
        /// Call before the mod settings window is opened on the start screen, where the mod has not started yet.
        /// On a first start it fills the window from config.json and stamps it.
        /// Reason: without a stamp, Hook takes the window's values for untouched defaults when the game starts and
        /// overwrites them, so a provider or model chosen before the first game would be lost.
        /// </summary>
        public static void Prepare(Mod m)
        {
            mod = m;
            if (m != null && m.HasSettings && string.IsNullOrEmpty(NpcMindsConfig.Settings.ModSettingsStamp))
                NpcMindsConfig.Save();
        }

        static void FromGame()
        {
            DaggerfallWorkshop.Game.Utility.ModSupport.ModSettings.ModSettingsData data = Data();
            if (data == null)
                return;
            voiceKeyRead = true;
            ReadVoiceKey(data);
            NpcMindsSettings s = NpcMindsConfig.Settings;
            // Reason: an empty stamp is a first start (or a fresh wizard config) - config.json holds the player's answers.
            if (!string.IsNullOrEmpty(s.ModSettingsStamp) && Stamp(data) != s.ModSettingsStamp)
                Apply(data, s);
            if (Get<bool>(data, "AI", "PasteKeyFromClipboard"))
                PasteKey();
            bool clean = Get<bool>(data, "Memory", "CleanMemory");
            NpcMindsConfig.Save();
            if (clean && onClean != null)
                onClean();
        }

        static void Apply(DaggerfallWorkshop.Game.Utility.ModSupport.ModSettings.ModSettingsData data, NpcMindsSettings s)
        {
            foreach (string t in Toggles)
                Field(t).SetValue(s, Get<bool>(data, Sec(t), Name(t)));
            string oldProvider = s.Provider;
            s.Provider = Providers[Mathf.Clamp(Get<int>(data, "AI", "Provider"), 0, Providers.Length - 1)];
            s.ReplyLength = Lengths[Mathf.Clamp(Get<int>(data, "AI", "ReplyLength"), 0, Lengths.Length - 1)];
            s.MaxGiftGold = Gifts[Mathf.Clamp(Get<int>(data, "People", "MaxGiftGold"), 0, Gifts.Length - 1)];
            foreach (string t in Texts)
            {
                string v = (Get<string>(data, Sec(t), Name(t)) ?? "").Trim();
                // Reason: a mistyped key name would leave the player without a way to talk or open settings.
                if (v.Length > 0 && (Sec(t) != "Keys" || NpcMindsConfig.ParseKey(v, KeyCode.None) != KeyCode.None))
                    Field(t).SetValue(s, v);
            }
            if (s.Provider != oldProvider && s.Provider == "OpenAI" && s.Model.Contains("/"))
                s.Model = NpcMindsConfig.DefaultOpenAiModel;
            if (s.Provider != oldProvider && s.Provider == "OpenRouter" && !s.Model.Contains("/"))
                s.Model = NpcMindsConfig.DefaultOpenRouterModel;
            string picked = Choice(data, Get<int>(data, "AI", "ModelChoice"));
            if (picked != null)
                s.Model = s.Provider == "OpenAI" && picked.StartsWith("openai/") ? picked.Substring(7) : picked;
        }

        /// <summary>The model picked in the list, or null for "Typed name below" (option 0).</summary>
        static string Choice(DaggerfallWorkshop.Game.Utility.ModSupport.ModSettings.ModSettingsData data, int index)
        {
            DaggerfallWorkshop.Game.Utility.ModSupport.ModSettings.MultipleChoiceKey key;
            if (index <= 0 || !data.TryGetKey("AI", "ModelChoice", out key) || index >= key.Options.Count)
                return null;
            return key.Options[index];
        }

        /// <summary>The list row of the current model (OpenAI direct names match their openai/ row), or 0.</summary>
        static int ChoiceOf(DaggerfallWorkshop.Game.Utility.ModSupport.ModSettings.ModSettingsData data, string model)
        {
            DaggerfallWorkshop.Game.Utility.ModSupport.ModSettings.MultipleChoiceKey key;
            if (string.IsNullOrEmpty(model) || !data.TryGetKey("AI", "ModelChoice", out key))
                return 0;
            int i = key.Options.IndexOf(model);
            if (i < 0)
                i = key.Options.IndexOf("openai/" + model);
            return Math.Max(0, i);
        }

        static void PasteKey()
        {
            string key = (GUIUtility.systemCopyBuffer ?? "").Trim();
            if (key.Length > 8 && key.IndexOf(' ') < 0)
            {
                NpcMindsConfig.SetApiKey(key);
                Debug.Log("NPC Minds: API key taken from the clipboard (" + NpcMindsConfig.MaskedKey() + ").");
                if (DaggerfallUI.Instance != null)
                    NpcHud.Say("NPC Minds: your API key was saved (" + NpcMindsConfig.MaskedKey() + ").", 5f);
            }
            else
                Debug.LogWarning("NPC Minds: 'Paste API key' was ticked, but the clipboard holds no key.");
        }

        /// <summary>Copies config.json into the mod settings window (called on every config save).</summary>
        public static void Mirror()
        {
            DaggerfallWorkshop.Game.Utility.ModSupport.ModSettings.ModSettingsData data = Data();
            if (data == null)
                return;
            NpcMindsSettings s = NpcMindsConfig.Settings;
            try
            {
                foreach (string t in Toggles)
                    Set<DaggerfallWorkshop.Game.Utility.ModSupport.ModSettings.ToggleKey, bool>(data, Sec(t), Name(t), (bool)Field(t).GetValue(s));
                foreach (string t in Texts)
                    Set<DaggerfallWorkshop.Game.Utility.ModSupport.ModSettings.TextKey, string>(data, Sec(t), Name(t), (string)Field(t).GetValue(s) ?? "");
                Set<DaggerfallWorkshop.Game.Utility.ModSupport.ModSettings.MultipleChoiceKey, int>(data, "AI", "Provider", Math.Max(0, Array.IndexOf(Providers, s.Provider)));
                Set<DaggerfallWorkshop.Game.Utility.ModSupport.ModSettings.MultipleChoiceKey, int>(data, "AI", "ReplyLength", Math.Max(0, Array.IndexOf(Lengths, s.ReplyLength)));
                Set<DaggerfallWorkshop.Game.Utility.ModSupport.ModSettings.MultipleChoiceKey, int>(data, "AI", "ModelChoice", ChoiceOf(data, s.Model));
                Set<DaggerfallWorkshop.Game.Utility.ModSupport.ModSettings.MultipleChoiceKey, int>(data, "People", "MaxGiftGold", Math.Max(0, Array.IndexOf(Gifts, s.MaxGiftGold)));
                // Reason: the two buttons untick themselves after they acted.
                Set<DaggerfallWorkshop.Game.Utility.ModSupport.ModSettings.ToggleKey, bool>(data, "AI", "PasteKeyFromClipboard", false);
                Set<DaggerfallWorkshop.Game.Utility.ModSupport.ModSettings.ToggleKey, bool>(data, "Memory", "CleanMemory", false);
                data.Save();
                s.ModSettingsStamp = Stamp(data);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("NPC Minds mod settings mirror: " + ex.Message);
            }
        }

        /// <summary>
        /// Voice input settings, read each time the player starts speaking.
        /// Reason: they live only in the mod settings, not config.json, so they are left out of the mirror and its stamp.
        /// </summary>
        public static void ReadVoice(out bool online, out bool accurate, out string mic)
        {
            DaggerfallWorkshop.Game.Utility.ModSupport.ModSettings.ModSettingsData data = Data();
            online = data != null && Get<int>(data, "VoiceInput", "Engine") == 1;
            accurate = data != null && Get<int>(data, "VoiceInput", "Accuracy") == 1;
            mic = data != null ? (Get<string>(data, "VoiceInput", "Microphone") ?? "").Trim() : StockMicrophone;
        }

        /// <summary>The microphone name the settings start with: the VR headset's own.</summary>
        public const string StockMicrophone = "Headset Microphone";

        const KeyCode DefaultVoiceKey = KeyCode.Tab;
        static KeyCode voiceKey = DefaultVoiceKey;
        static bool voiceKeyRead;

        /// <summary>
        /// The keyboard key held to speak (Voice input > VoiceKey, default Tab); asked every frame, so it is kept
        /// here and read again only when the settings change.
        /// </summary>
        public static KeyCode VoiceKey
        {
            get
            {
                if (!voiceKeyRead)
                {
                    voiceKeyRead = true;
                    ReadVoiceKey(Data());
                }
                return voiceKey;
            }
        }

        static void ReadVoiceKey(DaggerfallWorkshop.Game.Utility.ModSupport.ModSettings.ModSettingsData data)
        {
            string name = data != null ? (Get<string>(data, "VoiceInput", "VoiceKey") ?? "").Trim() : "";
            KeyCode key = NpcMindsConfig.ParseKey(name, DefaultVoiceKey);
            if (TypesText(key))
            {
                // Reason: the key is held inside the talk window, where the player also types; a letter there
                // would start a recording at every word that contains it.
                Debug.LogWarning("NPC Minds: voice key '" + name + "' types text in the talk window; using " + DefaultVoiceKey + ".");
                key = DefaultVoiceKey;
            }
            voiceKey = key;
        }

        /// <summary>Keys the talk box needs for typing or for sending, ending and correcting a line.</summary>
        static bool TypesText(KeyCode key)
        {
            int code = (int)key;
            return (code >= (int)KeyCode.Space && code <= (int)KeyCode.Tilde) ||
                   (code >= (int)KeyCode.Keypad0 && code <= (int)KeyCode.KeypadEquals) ||
                   key == KeyCode.Return || key == KeyCode.Escape || key == KeyCode.Backspace || key == KeyCode.Delete;
        }

        static DaggerfallWorkshop.Game.Utility.ModSupport.ModSettings.ModSettingsData Data()
        {
            if (mod == null || !mod.HasSettings)
                return null;
            try
            {
                DaggerfallWorkshop.Game.Utility.ModSupport.ModSettings.ModSettingsData data = DaggerfallWorkshop.Game.Utility.ModSupport.ModSettings.ModSettingsData.Make(mod);
                data.LoadLocalValues();
                return data;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("NPC Minds mod settings: " + ex.Message);
                return null;
            }
        }

        /// <summary>All mirrored values in one string, to tell whether the player changed them in the MODS screen.</summary>
        static string Stamp(DaggerfallWorkshop.Game.Utility.ModSupport.ModSettings.ModSettingsData data)
        {
            var parts = new List<string>();
            foreach (string t in Toggles)
                parts.Add(Get<bool>(data, Sec(t), Name(t)) ? "1" : "0");
            foreach (string t in Texts)
                parts.Add(Get<string>(data, Sec(t), Name(t)));
            parts.Add(Get<int>(data, "AI", "Provider").ToString());
            parts.Add(Get<int>(data, "AI", "ReplyLength").ToString());
            parts.Add(Get<int>(data, "AI", "ModelChoice").ToString());
            parts.Add(Get<int>(data, "People", "MaxGiftGold").ToString());
            return string.Join("|", parts.ToArray());
        }

        static T Get<T>(DaggerfallWorkshop.Game.Utility.ModSupport.ModSettings.ModSettingsData data, string section, string name)
        {
            try { return data.GetValue<T>(section, name); }
            catch (Exception) { return default(T); }
        }

        static void Set<TKey, T>(DaggerfallWorkshop.Game.Utility.ModSupport.ModSettings.ModSettingsData data, string section, string name, T value) where TKey : DaggerfallWorkshop.Game.Utility.ModSupport.ModSettings.Key<T>
        {
            TKey key;
            if (data.TryGetKey(section, name, out key))
                key.Value = value;
        }

        static FieldInfo Field(string t) { return typeof(NpcMindsSettings).GetField(Name(t)); }
        static string Sec(string t) { return t.Substring(0, t.IndexOf('.')); }
        static string Name(string t) { return t.Substring(t.IndexOf('.') + 1); }
    }
}
