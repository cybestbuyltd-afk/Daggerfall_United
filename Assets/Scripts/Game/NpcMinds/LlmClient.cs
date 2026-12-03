// NPC Minds - minimal OpenAI-compatible chat client (OpenRouter, OpenAI, LM Studio / Ollama etc.)
using System;
using System.Collections.Generic;
using System.Text;
using FullSerializer;
using UnityEngine;

namespace NpcMinds
{
    public static class LlmClient
    {
        /// <summary>Bumped when a save is loaded: a reply from before the load belongs to a world that is gone.</summary>
        public static int Epoch { get; private set; }

        public static void Invalidate()
        {
            Epoch++;
        }

        /// <summary>The settings window's connection test: one short line from the configured model.</summary>
        public static void Test(Action<string> done)
        {
            if (NpcMindsMod.Instance == null)
            {
                done("Mod not ready.");
                return;
            }
            var messages = new List<string[]>
            {
                new[] { "system", "You are a tavern keeper in Daggerfall. Answer in one short sentence." },
                new[] { "user", "Greetings, friend." },
            };
            NpcMindsMod.Instance.StartCoroutine(Send(messages,
                text => done("OK: " + NpcProfileStore.Clip(text, 140)),
                err => done("Failed: " + err)));
        }

        /// <summary>A background call (letters, stories, judges): it waits until no talk reply is on the line.</summary>
        public static System.Collections.IEnumerator SendBackground(List<string[]> messages, Action<string> onReply, Action<string> onError)
        {
            return Send(messages, onReply, onError, true);
        }

        /// <summary>
        /// Sends one chat completion. messages: list of {role, content}. Runs as a coroutine on the mod object.
        /// </summary>
        public static System.Collections.IEnumerator Send(List<string[]> messages, Action<string> onReply, Action<string> onError, bool background = false, Action<string> onPartial = null)
        {
            NpcMindsSettings s = NpcMindsConfig.Settings;
            int epoch = Epoch;
            // Reason: a letter or judge call must not steal the line while the player waits on a talk reply.
            if (background)
                while (NpcBrain.Busy && epoch == Epoch)
                    yield return null;
            if (epoch != Epoch)
                yield break;
            string key = NpcMindsConfig.ApiKey;
            bool wantStream = onPartial != null;

            for (int attempt = 0; ; attempt++)
            {
                // Reason: a server that rejects streaming is asked once more the ordinary way
                bool stream = wantStream && attempt == 0;
                string body = BuildBody(s, NpcRealWorld.WithWorld(messages), stream);
                var req = new UnityEngine.Networking.UnityWebRequest(NpcMindsConfig.Endpoint(), "POST");
                req.uploadHandler = new UnityEngine.Networking.UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
                StreamBody incoming = stream ? new StreamBody() : null;
                req.downloadHandler = incoming != null ? (UnityEngine.Networking.DownloadHandler)incoming : new UnityEngine.Networking.DownloadHandlerBuffer();
                req.timeout = Mathf.Clamp(s.TimeoutSeconds, 5, 120);
                req.SetRequestHeader("Content-Type", "application/json");
                if (!string.IsNullOrEmpty(key))
                    req.SetRequestHeader("Authorization", "Bearer " + key);
                if (s.Provider == "OpenRouter")
                {
                    // Optional OpenRouter attribution headers
                    req.SetRequestHeader("HTTP-Referer", "https://www.dfworkshop.net");
                    req.SetRequestHeader("X-Title", "Daggerfall Unity - NPC Minds");
                }

                UnityEngine.Networking.UnityWebRequestAsyncOperation op = req.SendWebRequest();
                int seen = 0;
                while (!op.isDone)
                {
                    if (incoming != null && epoch == Epoch)
                        seen = ReportPartial(incoming.Raw(), seen, onPartial, false);
                    yield return null;
                }

                string text = incoming != null ? incoming.Raw() : (req.downloadHandler != null ? req.downloadHandler.text : "");
                if (incoming != null && epoch == Epoch)
                    ReportPartial(text, seen, onPartial, true);
                long code = req.responseCode;
                bool netError = req.isNetworkError;
                string netMessage = req.error;
                req.Dispose();

                // Reason: the reply answers a world that a save load replaced; applying it would corrupt the new one.
                if (epoch != Epoch)
                {
                    // #region agent log
                    NpcHandover.Dbg("H12", "stale reply dropped (save loaded)", "{\"code\":" + code + "}");
                    // #endregion
                    yield break;
                }

                // Reason: one retry with a short back-off rides out a rate limit or a hiccup on the provider's side.
                if (attempt == 0 && !netError && (code == 400 && stream || code == 429 || code >= 500))
                {
                    // #region agent log
                    NpcHandover.Dbg("H12", "retry after HTTP error", "{\"code\":" + code + "}");
                    // #endregion
                    // Reason: a rejected stream is asked again at once; a rate limit still waits
                    if (code != 400)
                    {
                        float until = Time.realtimeSinceStartup + 2.5f;
                        while (Time.realtimeSinceStartup < until && epoch == Epoch)
                            yield return null;
                        if (epoch != Epoch)
                            yield break;
                    }
                    continue;
                }

                if (netError)
                {
                    onError("Network error: " + netMessage);
                    yield break;
                }
                if (code >= 400)
                {
                    onError(DescribeHttpError(code, text));
                    yield break;
                }

                string content = incoming != null ? StreamedContent(text, true) : null;
                if (string.IsNullOrEmpty(content))
                    content = ExtractContent(text);
                if (string.IsNullOrEmpty(content))
                    onError("Empty reply from model.");
                else
                    onReply(NpcRealWorld.Fix(content));
                yield break;
            }
        }

        static int ReportPartial(string raw, int seen, Action<string> onPartial, bool finish)
        {
            string content = StreamedContent(raw, finish);
            if (content == null || content.Length <= seen || onPartial == null)
                return seen;
            try { onPartial(content); }
            catch (Exception ex) { Debug.LogWarning("NPC Minds stream: " + ex.Message); }
            return content.Length;
        }

        /// <summary>Words so far from an OpenAI-style event stream, or null when the body is an ordinary JSON reply.</summary>
        static string StreamedContent(string raw, bool finish)
        {
            if (string.IsNullOrEmpty(raw) || raw[0] == '{')
                return null;
            var sb = new StringBuilder();
            int i = 0;
            bool any = false;
            while (i < raw.Length)
            {
                int nl = raw.IndexOf('\n', i);
                string line;
                if (nl < 0)
                {
                    if (!finish)
                        break;
                    line = raw.Substring(i);
                    i = raw.Length;
                }
                else
                {
                    line = raw.Substring(i, nl - i);
                    i = nl + 1;
                }
                line = line.Trim();
                if (!line.StartsWith("data:"))
                    continue;
                string data = line.Substring(5).Trim();
                if (data.Length == 0 || data == "[DONE]")
                    continue;
                string bit = DeltaContent(data);
                if (bit == null)
                    continue;
                any = true;
                sb.Append(bit);
            }
            return any ? sb.ToString() : null;
        }

        static string DeltaContent(string json)
        {
            fsData data;
            if (!fsJsonParser.Parse(json, out data).Succeeded || !data.IsDictionary)
                return null;
            fsData choices;
            if (!data.AsDictionary.TryGetValue("choices", out choices) || !choices.IsList || choices.AsList.Count == 0)
                return null;
            fsData first = choices.AsList[0];
            if (!first.IsDictionary)
                return null;
            fsData delta;
            if (!first.AsDictionary.TryGetValue("delta", out delta) || !delta.IsDictionary)
                first.AsDictionary.TryGetValue("message", out delta);
            if (delta == null || !delta.IsDictionary)
                return null;
            fsData content;
            if (!delta.AsDictionary.TryGetValue("content", out content) || !content.IsString)
                return null;
            return content.AsString;
        }

        static string BuildBody(NpcMindsSettings s, List<string[]> messages, bool stream)
        {
            var sb = new StringBuilder();
            sb.Append("{\"model\":").Append(Quote(s.Model));
            sb.Append(",\"temperature\":").Append(Mathf.Clamp(s.Temperature, 0f, 2f).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
            sb.Append(",\"max_tokens\":").Append(Mathf.Clamp(s.MaxTokens, 64, 2000));
            if (stream)
                sb.Append(",\"stream\":true");
            sb.Append(",\"messages\":[");
            for (int i = 0; i < messages.Count; i++)
            {
                if (i > 0)
                    sb.Append(',');
                sb.Append("{\"role\":").Append(Quote(messages[i][0]));
                // Reason: what an NPC is told carries stored lines tagged with the clock day ("Day 364: ..."); they
                // must hear "Yesterday: ...", or they speak of day numbers the player never sees.
                sb.Append(",\"content\":").Append(Quote(messages[i][0] == "system" ? NpcDays.Told(messages[i][1]) : messages[i][1])).Append('}');
            }
            sb.Append("]}");
            return sb.ToString();
        }

        static string ExtractContent(string json)
        {
            fsData data;
            if (!fsJsonParser.Parse(json, out data).Succeeded || !data.IsDictionary)
                return null;
            fsData choices;
            if (!data.AsDictionary.TryGetValue("choices", out choices) || !choices.IsList || choices.AsList.Count == 0)
                return null;
            fsData first = choices.AsList[0];
            fsData message;
            if (!first.IsDictionary || !first.AsDictionary.TryGetValue("message", out message) || !message.IsDictionary)
                return null;
            fsData content;
            if (!message.AsDictionary.TryGetValue("content", out content) || !content.IsString)
                return null;
            return content.AsString;
        }

        static string DescribeHttpError(long code, string body)
        {
            string detail = "";
            fsData data;
            if (fsJsonParser.Parse(body ?? "", out data).Succeeded && data.IsDictionary)
            {
                fsData err;
                if (data.AsDictionary.TryGetValue("error", out err))
                {
                    fsData msg;
                    if (err.IsDictionary && err.AsDictionary.TryGetValue("message", out msg) && msg.IsString)
                        detail = msg.AsString;
                    else if (err.IsString)
                        detail = err.AsString;
                }
            }

            string hint = "";
            if (code == 401) hint = " (check your API key)";
            else if (code == 402) hint = " (no credits left on the account)";
            else if (code == 404) hint = " (model name not found for this provider)";
            else if (code == 429) hint = " (rate limited, wait a moment)";
            return "HTTP " + code + hint + (detail.Length > 0 ? ": " + NpcProfileStore.Clip(detail, 120) : "");
        }

        public static string Quote(string s)
        {
            if (s == null)
                return "\"\"";
            var sb = new StringBuilder(s.Length + 8);
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20)
                            sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else
                            sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
            return sb.ToString();
        }

        /// <summary>Collects a streaming reply as it arrives, so the first sentence can be spoken before the rest.</summary>
        class StreamBody : UnityEngine.Networking.DownloadHandlerScript
        {
            readonly StringBuilder raw = new StringBuilder();
            readonly Decoder decoder = Encoding.UTF8.GetDecoder();

            public StreamBody() : base(new byte[8192])
            {
            }

            public string Raw()
            {
                lock (raw)
                    return raw.ToString();
            }

            protected override bool ReceiveData(byte[] data, int dataLength)
            {
                if (data == null || dataLength <= 0)
                    return true;
                char[] chars = new char[Encoding.UTF8.GetMaxCharCount(dataLength)];
                int n = decoder.GetChars(data, 0, dataLength, chars, 0);
                lock (raw)
                    raw.Append(chars, 0, n);
                return true;
            }
        }
    }
}
