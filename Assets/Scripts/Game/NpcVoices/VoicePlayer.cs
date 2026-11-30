// NPC Voices - speaks lines through the chosen voice engine and plays them from the speaker's position
// (3D sound, works in VR).
using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop;

namespace NpcVoices
{
    public class VoicePlayer : MonoBehaviour
    {
        const float MinDistance = 3f, MaxDistance = 30f;

        // Settings (NpcVoicesMod applies them from the mod settings)
        public static bool Enabled = true;
        public static bool SpeakChatter = true;
        public static bool Spatial = true;
        public static bool AutoDownload = true;
        public static float Volume = 0.9f;
        public static float Speed = 1f;
        public static int Engine = VoiceEngines.PiperChoice;

        class Line
        {
            public string Key;
            public Transform Source;
            public bool HadSource;
            public float RequestedAt;
            public AudioClip Clip;
        }

        public static VoicePlayer Instance { get; private set; }

        readonly VoiceEngines engines = new VoiceEngines();
        readonly Dictionary<int, Line> waiting = new Dictionary<int, Line>();
        readonly Queue<Line> ready = new Queue<Line>();
        TtsProcess speakingEngine;
        float lastProgress;
        GameObject currentObject;
        AudioSource current;
        AudioClip currentClip;

        /// <summary>True while a line is playing or still being prepared.</summary>
        public bool Speaking
        {
            get { return (current != null && current.isPlaying) || ready.Count > 0 || waiting.Count > 0; }
        }

        public bool Available
        {
            get { return Enabled && engines.AnyInstalled; }
        }

        void Awake()
        {
            Instance = this;
        }

        void Start()
        {
            // Reason: an engine takes a while to load its voice, so it starts with the game, not with the first line
            if (Enabled)
                CurrentEngine();
        }

        void OnDestroy()
        {
            engines.StopAll();
            if (Instance == this)
                Instance = null;
        }

        void OnApplicationQuit()
        {
            engines.StopAll();
        }

        /// <param name="key">Stable id of the person (same key = same voice).</param>
        /// <param name="gender">"Male" or "Female" (anything else picks from all voices).</param>
        /// <param name="source">Who speaks, for 3D sound; null plays it as plain stereo.</param>
        /// <param name="interrupt">Stop what is being said and start this line now; otherwise it waits its turn.</param>
        /// <param name="chatter">Overheard talk, which has its own setting.</param>
        public void Speak(string text, string key, string gender, Transform source, bool interrupt, bool chatter)
        {
            if (!Enabled || (chatter && !SpeakChatter))
                return;
            string clean = SpeechText.Clean(text);
            if (clean.Length == 0)
                return;
            TtsProcess engine = CurrentEngine();
            if (engine == null)
                return;
            // #region agent log
            VoiceDebugLog.Write("AB", "VoicePlayer.Speak", "speak", "{\"engine\":" + SpeechText.JsonString(engine.Name) +
                ",\"chars\":" + clean.Length + ",\"chunks\":" + SpeechText.Chunks(clean).Count + ",\"interrupt\":" + (interrupt ? "true" : "false") +
                ",\"chatter\":" + (chatter ? "true" : "false") + ",\"waitingBefore\":" + waiting.Count + ",\"readyBefore\":" + ready.Count +
                ",\"playing\":" + (current != null && current.isPlaying ? "true" : "false") + "}");
            // #endregion
            if (interrupt)
                StopAll();
            // Reason: a long answer is voiced sentence by sentence, so it starts playing after the first sentence
            // instead of after the whole answer (Chatterbox needs about a second per second of speech)
            foreach (string chunk in SpeechText.Chunks(clean))
            {
                int id = engine.Request(chunk, key, gender, Speed);
                if (id < 0)
                {
                    Debug.LogWarning("NPC Voices: " + engine.Name + " did not take the line: " + engine.LastError);
                    return;
                }
                waiting[id] = new Line { Key = key, Source = source, HadSource = source != null, RequestedAt = Time.realtimeSinceStartup };
            }
        }

        public void StopAll()
        {
            // #region agent log
            if (waiting.Count > 0 || ready.Count > 0)
                VoiceDebugLog.Write("B", "VoicePlayer.StopAll", "lines dropped by stop/interrupt", "{\"waiting\":" + waiting.Count + ",\"ready\":" + ready.Count + "}");
            // #endregion
            if (waiting.Count > 0 && speakingEngine != null)
                speakingEngine.CancelPending();
            waiting.Clear();
            while (ready.Count > 0)
                Destroy(ready.Dequeue().Clip);
            FinishCurrent();
        }

        void Update()
        {
            if (!Enabled)
            {
                if (speakingEngine != null)
                {
                    engines.StopAll();
                    speakingEngine = null;
                }
                return;
            }
            TtsProcess engine = CurrentEngine();
            if (engine != null)
            {
                CollectFinished(engine);
                DropStaleRequests(engine.TimeoutSeconds);
            }

            if (current != null && current.isPlaying)
                return;
            FinishCurrent();
            if (ready.Count > 0)
                Play(ready.Dequeue());
        }

        TtsProcess CurrentEngine()
        {
            TtsProcess engine = engines.Ensure(Engine, Speed, AutoDownload);
            // Reason: request ids restart with each engine process, so lines asked of the old engine are dropped
            if (engine != speakingEngine)
            {
                // #region agent log
                VoiceDebugLog.Write("A", "VoicePlayer.CurrentEngine", "engine changed", "{\"from\":" + SpeechText.JsonString(speakingEngine != null ? speakingEngine.Name : "none") +
                    ",\"to\":" + SpeechText.JsonString(engine != null ? engine.Name : "none") + ",\"waitingDropped\":" + waiting.Count + "}");
                // #endregion
                waiting.Clear();
                speakingEngine = engine;
            }
            return engine;
        }

        void CollectFinished(TtsProcess engine)
        {
            int id;
            string path;
            while (engine.TryGetFinished(out id, out path))
            {
                lastProgress = Time.realtimeSinceStartup;
                Line line;
                // Reason: lines cancelled by an interrupt still arrive; their files are just removed
                // #region agent log
                VoiceDebugLog.Write("ACD", "VoicePlayer.CollectFinished", "line arrived", "{\"id\":" + id + ",\"stillWanted\":" +
                    (waiting.ContainsKey(id) ? "true" : "false") + ",\"secondsSinceRequest\":" +
                    (waiting.ContainsKey(id) ? (Time.realtimeSinceStartup - waiting[id].RequestedAt).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) : "null") + "}");
                // #endregion
                if (waiting.TryGetValue(id, out line))
                {
                    waiting.Remove(id);
                    line.Clip = WavClip.Load(path);
                    if (line.Clip != null)
                        ready.Enqueue(line);
                }
                TtsProcess.TryDelete(path);
            }
        }

        // Reason: sentences of one answer wait in line behind each other, so lines are only dropped when the engine
        // has answered nothing for the whole timeout (it hung), not when a long answer is still being worked through
        void DropStaleRequests(float timeout)
        {
            if (waiting.Count == 0)
                return;
            float latest = lastProgress;
            foreach (Line line in waiting.Values)
                latest = Mathf.Max(latest, line.RequestedAt);
            if (Time.realtimeSinceStartup - latest > timeout)
            {
                // #region agent log
                VoiceDebugLog.Write("C", "VoicePlayer.DropStaleRequests", "timeout dropped lines", "{\"waiting\":" + waiting.Count + ",\"timeout\":" + (int)timeout + "}");
                // #endregion
                waiting.Clear();
            }
        }

        void Play(Line line)
        {
            // A speaker who despawned while the line was prepared is no longer anywhere to be heard
            if (line.HadSource && line.Source == null)
            {
                Destroy(line.Clip);
                return;
            }
            bool spatial = Spatial && line.Source != null;
            currentObject = new GameObject("NPC Voice");
            currentObject.transform.SetParent(spatial ? line.Source : transform, false);
            current = currentObject.AddComponent<AudioSource>();
            current.clip = line.Clip;
            currentClip = line.Clip;
            current.spatialBlend = spatial ? 1f : 0f;
            current.rolloffMode = AudioRolloffMode.Linear;
            current.minDistance = MinDistance;
            current.maxDistance = MaxDistance;
            current.dopplerLevel = 0f;
            current.ignoreListenerPause = true;
            current.pitch = VoiceCatalog.Pitch(line.Key);
            current.volume = Mathf.Clamp01(Volume * DaggerfallUnity.Settings.SoundVolume);
            current.Play();
        }

        void FinishCurrent()
        {
            if (currentObject != null)
                Destroy(currentObject);
            if (currentClip != null)
                Destroy(currentClip);
            currentObject = null;
            current = null;
            currentClip = null;
        }
    }
}
