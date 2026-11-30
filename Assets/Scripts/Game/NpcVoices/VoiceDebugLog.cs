// NPC Voices - temporary debug log (debug session 314d6e): NDJSON lines for the Chatterbox delay investigation.
using System;
using System.IO;

namespace NpcVoices
{
    public static class VoiceDebugLog
    {
        // #region agent log
        const string LogPath = @"c:\Users\cybes\DAGGERFALL\.cursor\debug-314d6e.log";
        static readonly object gate = new object();

        /// <summary>data must already be a JSON object text (or null).</summary>
        public static void Write(string hypothesis, string location, string message, string data)
        {
            try
            {
                long ms = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalMilliseconds;
                string line = "{\"sessionId\":\"314d6e\",\"runId\":\"cb1\",\"hypothesisId\":\"" + hypothesis +
                              "\",\"location\":\"" + location + "\",\"message\":" + SpeechText.JsonString(message) +
                              ",\"data\":" + (string.IsNullOrEmpty(data) ? "{}" : data) + ",\"timestamp\":" + ms + "}";
                lock (gate)
                    File.AppendAllText(LogPath, line + Environment.NewLine);
            }
            catch (Exception) { }
        }
        // #endregion
    }
}
