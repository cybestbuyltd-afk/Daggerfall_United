// NPC Minds - model picker (F10 > Model): recommended models for the chosen provider, every model that provider
// offers right now (loaded online), or a typed name. The choice is used from the next reply on - no restart needed.
using System;
using System.Collections.Generic;
using FullSerializer;
using UnityEngine;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace NpcMinds
{
    public static class NpcModelPicker
    {
        const string AllRow = "> All models of this provider (online)...", TypeRow = "> Type a model name...";
        const int LabelChars = 40;

        // { id, note }. Reason: only chat models that answer directly - "reasoning" models (gpt-5, o-series) spend the
        // reply budget on hidden thinking and OpenAI rejects the reply settings the mod sends them. They stay pickable
        // from the online list for players who want to try.
        static readonly string[][] OpenRouter =
        {
            new[] { "openai/gpt-4.1-mini", "best value" },
            new[] { "openai/gpt-4o-mini", "cheapest OpenAI" },
            new[] { "openai/gpt-4.1-nano", "cheap, weaker" },
            new[] { "openai/gpt-4.1", "strong" },
            new[] { "openai/gpt-4o", "strong" },
            new[] { "anthropic/claude-haiku-5.5", "smart, cheap" },
            new[] { "anthropic/claude-haiku-4.5", "smart" },
            new[] { "anthropic/claude-sonnet-4.5", "best, pricey" },
            new[] { "google/gemini-2.5-flash-lite", "cheap, fast" },
            new[] { "deepseek/deepseek-v3.2", "cheap, good" },
            new[] { "qwen/qwen3-235b-a22b-2507", "cheap, good" },
            new[] { "meta-llama/llama-3.3-70b-instruct", "cheap" },
            new[] { "mistralai/mistral-small-3.2-24b-instruct", "very cheap" },
            new[] { "x-ai/grok-4.3", "strong" },
        };

        static readonly string[][] OpenAi =
        {
            new[] { "gpt-4.1-mini", "best value" },
            new[] { "gpt-4o-mini", "cheapest" },
            new[] { "gpt-4.1-nano", "cheap, weaker" },
            new[] { "gpt-4.1", "strong" },
            new[] { "gpt-4o", "strong" },
        };

        /// <summary>Opens the picker. typeName opens the free-text box; changed runs after a model was chosen.</summary>
        public static void Open(IUserInterfaceManager ui, IUserInterfaceWindow previous, Action typeName, Action changed)
        {
            NpcMindsSettings s = NpcMindsConfig.Settings;
            string[][] list = s.Provider == "OpenAI" ? OpenAi : s.Provider == "OpenRouter" ? OpenRouter : new string[0][];
            var ids = new List<string>();
            var picker = new DaggerfallListPickerWindow(ui, previous);
            foreach (string[] m in list)
            {
                ids.Add(m[0]);
                picker.ListBox.AddItem(Label(m[0], m[1], s.Model));
            }
            picker.ListBox.AddItem(AllRow);
            picker.ListBox.AddItem(TypeRow);
            picker.OnItemPicked += (index, label) =>
            {
                picker.CloseWindow();
                if (index >= 0 && index < ids.Count)
                    Choose(ids[index], changed);
                else if (index == ids.Count)
                    NpcMindsMod.Instance.StartCoroutine(LoadAll(ui, previous, changed));
                else if (typeName != null)
                    typeName();
            };
            ui.PushWindow(picker);
        }

        static void Choose(string id, Action changed)
        {
            NpcMindsConfig.Settings.Model = id;
            NpcMindsConfig.Save();
            NpcHud.Say("Model: " + id + " - used from the next reply, no restart needed.", 5f);
            if (changed != null)
                changed();
        }

        static string Label(string id, string note, string current)
        {
            string shown = id.IndexOf('/') > 0 ? id.Substring(id.IndexOf('/') + 1) : id;
            return NpcProfileStore.Clip((id == current ? "* " : "") + shown + (note.Length > 0 ? " (" + note + ")" : ""), LabelChars);
        }

        static string ModelsUrl()
        {
            NpcMindsSettings s = NpcMindsConfig.Settings;
            if (s.Provider == "OpenAI")
                return "https://api.openai.com/v1/models";
            if (s.Provider == "OpenRouter")
                return "https://openrouter.ai/api/v1/models";
            return (s.CustomBaseUrl ?? "").TrimEnd('/') + "/models";
        }

        /// <summary>Asks the provider for every model it serves now and lists them all, sorted by name.</summary>
        static System.Collections.IEnumerator LoadAll(IUserInterfaceManager ui, IUserInterfaceWindow previous, Action changed)
        {
            NpcHud.Say("Loading the model list...", 3f);
            var req = UnityEngine.Networking.UnityWebRequest.Get(ModelsUrl());
            req.timeout = 20;
            string key = NpcMindsConfig.ApiKey;
            if (!string.IsNullOrEmpty(key))
                req.SetRequestHeader("Authorization", "Bearer " + key);
            yield return req.SendWebRequest();
            string text = req.downloadHandler != null ? req.downloadHandler.text : "";
            bool failed = req.isNetworkError || req.responseCode >= 400;
            string error = req.isNetworkError ? req.error : "HTTP " + req.responseCode;
            req.Dispose();
            var ids = new List<string>();
            fsData data, items;
            if (!failed && fsJsonParser.Parse(text, out data).Succeeded && data.IsDictionary &&
                data.AsDictionary.TryGetValue("data", out items) && items.IsList)
                foreach (fsData m in items.AsList)
                {
                    fsData id;
                    if (m.IsDictionary && m.AsDictionary.TryGetValue("id", out id) && id.IsString)
                        ids.Add(id.AsString);
                }
            if (ids.Count == 0)
            {
                NpcHud.Say("Could not load the model list (" + (failed ? error : "empty answer") + "). Type the name instead.", 5f);
                yield break;
            }
            ids.Sort(StringComparer.OrdinalIgnoreCase);
            string current = NpcMindsConfig.Settings.Model;
            var picker = new DaggerfallListPickerWindow(ui, previous);
            foreach (string id in ids)
                picker.ListBox.AddItem(NpcProfileStore.Clip((id == current ? "* " : "") + id, LabelChars));
            picker.OnItemPicked += (index, label) =>
            {
                picker.CloseWindow();
                if (index >= 0 && index < ids.Count)
                    Choose(ids[index], changed);
            };
            ui.PushWindow(picker);
        }
    }
}
