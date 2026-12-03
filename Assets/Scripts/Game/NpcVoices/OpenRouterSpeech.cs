// NPC Voices - optional cheap cloud voice. Uses the NPC Minds key. Street talk stays on the free engine unless the
// player turns on "Cloud Street" in the settings.
using System;
using System.Collections;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using DaggerfallWorkshop.Game;

namespace NpcVoices
{
    public static class OpenRouterSpeech
    {
        // Reason: this is the cheap model that still accepts a delivery note, so feeling and a child's voice are possible.
        // About half a dollar per million text tokens and six per million audio tokens (Dec 2026). Each piece is cached.
        const string Model = "google/gemini-3.8-flash-lite-tts";
        const string Url = "https://openrouter.ai/api/v1/audio/speech";
        const float PauseSeconds = 60f;

        static bool warned;
        static float pausedUntil;

        /// <param name="generation">The player's stop count when the line was asked for; a line stopped since is not played.</param>
        /// <param name="seq">Place in the line. Piece 0 plays first even if a later piece comes back sooner.</param>
        public static IEnumerator Fetch(string text, string key, string gender, int age, bool child, string feeling,
            Transform source, VoicePlayer player, int generation, int seq, string held)
        {
            text = SpeechText.Clean(text);
            // Reason: the voice kept for this person, not a child's stand-in that would change when they grow up
            VoiceHeld.Use(held);
            string voice = VoiceHeld.CloudName(key, gender);
            string note = VoiceFeel.Instruction(child, age, feeling);
            string path = CachePath(voice, note, text);
            if (File.Exists(path))
            {
                if (player.DeliverCloud(path, key, source, age, child, feeling, seq, generation))
                    yield break;
                // Reason: a kept file that cannot be read (cut short when the game closed) silenced that line for ever
                Debug.Log("NPC Voices: a kept line could not be read and is asked for again.");
                try { File.Delete(path); } catch (Exception) { }
            }
            // Reason: after a refused or failed call (no credit, no network) the free voice speaks for a minute,
            // so a street full of talk does not wait 25 seconds on each line or hammer the service.
            if (Time.realtimeSinceStartup < pausedUntil)
            {
                player.SkipCloud(seq, generation);
                player.SpeakLocal(text, key, gender, source, age, child, feeling, held);
                yield break;
            }

            string apiKey = ReadKey();
            if (string.IsNullOrEmpty(apiKey))
            {
                Warn("NPC Voices: no OpenRouter key, so the free voice speaks. Paste the key in the NPC Minds key file.");
                player.SkipCloud(seq, generation);
                player.SpeakLocal(text, key, gender, source, age, child, feeling, held);
                yield break;
            }

            string body = "{\"model\":" + SpeechText.JsonString(Model) +
                          ",\"input\":" + SpeechText.JsonString(text) +
                          ",\"voice\":" + SpeechText.JsonString(voice) +
                          ",\"instructions\":" + SpeechText.JsonString(note) +
                          ",\"response_format\":\"wav\"}";
            byte[] raw = null;
            var req = new UnityWebRequest(Url, "POST");
            req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
            req.downloadHandler = new DownloadHandlerBuffer();
            req.timeout = 25;
            req.SetRequestHeader("Content-Type", "application/json");
            req.SetRequestHeader("Authorization", "Bearer " + apiKey);
            req.SetRequestHeader("HTTP-Referer", "https://www.dfworkshop.net");
            req.SetRequestHeader("X-Title", "Daggerfall Unity - NPC Voices");
            yield return req.SendWebRequest();
            bool failed = req.isNetworkError || req.responseCode >= 400;
            byte[] got = failed || req.downloadHandler == null ? null : req.downloadHandler.data;
            if (got != null && got.Length > 0)
            {
                raw = new byte[got.Length];
                System.Array.Copy(got, raw, got.Length);
            }
            // Reason: every failed call is written to the log with its cause, so a silent start can be traced afterwards
            if (failed)
                Debug.Log("NPC Voices: OpenRouter HTTP " + req.responseCode + (req.isNetworkError ? " (" + req.error + ")" : ""));
            req.Dispose();

            // Reason: speech was stopped while this line was on its way (a talk opened, the player moved on)
            bool stopped = player == null || player.Generation != generation;
            if (raw == null || raw.Length < 44 || raw[0] != 'R' || raw[1] != 'I')
            {
                pausedUntil = Time.realtimeSinceStartup + PauseSeconds;
                Debug.Log("NPC Voices: no cloud sound for a line (" + (raw == null ? 0 : raw.Length) + " bytes); the free voice speaks for " + (int)PauseSeconds + " seconds.");
                Warn("NPC Voices: the cheap voice did not answer, so the free voice speaks.");
                if (!stopped)
                {
                    player.SkipCloud(seq, generation);
                    player.SpeakLocal(text, key, gender, source, age, child, feeling, held);
                }
                yield break;
            }
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, raw);
            }
            catch (Exception ex)
            {
                Debug.Log("NPC Voices: could not keep the line: " + ex.Message);
            }
            // Reason: the line is paid for and kept on disk either way; it is only not played after a stop
            if (!stopped && !player.DeliverCloud(path, key, source, age, child, feeling, seq, generation))
            {
                Debug.Log("NPC Voices: the cloud sound for a line was not a 16-bit wav; the free voice says it.");
                player.SkipCloud(seq, generation);
                player.SpeakLocal(text, key, gender, source, age, child, feeling, held);
            }
        }

        static string ReadKey()
        {
            try
            {
                string file = Path.Combine(Application.persistentDataPath, "NpcMinds", "api_key.txt");
                if (!File.Exists(file))
                    return "";
                foreach (string raw in File.ReadAllLines(file))
                {
                    string line = raw.Trim();
                    if (line.Length > 0 && !line.StartsWith("#"))
                        return line;
                }
            }
            catch (Exception)
            {
            }
            return "";
        }

        static string CachePath(string voice, string note, string text)
        {
            string hash;
            using (MD5 md5 = MD5.Create())
            {
                byte[] bytes = md5.ComputeHash(Encoding.UTF8.GetBytes(voice + "|" + note + "|" + text));
                var sb = new StringBuilder(bytes.Length * 2);
                for (int i = 0; i < bytes.Length; i++)
                    sb.Append(bytes[i].ToString("x2"));
                hash = sb.ToString();
            }
            return Path.Combine(Application.persistentDataPath, "NpcVoices", "cache", hash + ".wav");
        }

        static void Warn(string text)
        {
            if (warned)
                return;
            warned = true;
            DaggerfallUI.AddHUDText(text, 6f);
            Debug.Log(text);
        }
    }
}
