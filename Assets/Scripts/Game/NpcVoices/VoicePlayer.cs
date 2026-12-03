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
        /// <summary>With the cloud voice chosen, overheard street talk is spoken by it too (the player's choice; it costs).</summary>
        public static bool CloudStreet;

        class Line
        {
            public string Key;
            public Transform Source;
            public bool HadSource;
            public float RequestedAt;
            public AudioClip Clip;
            public int Age;
            public bool Child;
            public string Feeling;
            public bool Cloud;
        }

        public static VoicePlayer Instance { get; private set; }

        readonly VoiceEngines engines = new VoiceEngines();
        readonly Dictionary<int, Line> waiting = new Dictionary<int, Line>();
        readonly Queue<Line> ready = new Queue<Line>();
        // Reason: cloud pieces are asked for together, and a later piece must not play before the one ahead of it
        readonly Dictionary<int, Line> cloudHold = new Dictionary<int, Line>();
        readonly HashSet<int> cloudSkipped = new HashSet<int>();
        int cloudSeq;
        int cloudPlay;
        TtsProcess speakingEngine;
        float lastProgress;
        GameObject currentObject;
        AudioSource current;
        AudioClip currentClip;
        int cloudPending;

        /// <summary>Goes up each time speech is stopped, so a cloud line asked for before the stop is not played after it.</summary>
        public int Generation { get; private set; }

        /// <summary>True while a line is playing or still being prepared.</summary>
        public bool Speaking
        {
            // Reason: a cloud line on its way counts, so the next street line waits for it instead of piling up requests
            get { return (current != null && current.isPlaying) || ready.Count > 0 || waiting.Count > 0 || cloudPending > 0; }
        }

        public bool Available
        {
            get { return Enabled && (Engine == VoiceEngines.OpenRouterChoice || engines.AnyInstalled); }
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
        public string Speak(string text, string key, string gender, Transform source, bool interrupt, bool chatter)
        {
            return Speak(text, key, gender, source, interrupt, chatter, -1, false, "", "");
        }

        /// <param name="saved">The voice already kept for this person; empty the first time they speak.</param>
        public string Speak(string text, string key, string gender, Transform source, bool interrupt, bool chatter,
            int age, bool child, string feeling, string saved)
        {
            return SpeakLine(text, key, gender, source, interrupt, chatter, age, child, feeling, true, saved);
        }

        /// <summary>The free engine, used when the cheap cloud voice has no key or does not answer.</summary>
        public void SpeakLocal(string text, string key, string gender, Transform source, int age, bool child, string feeling, string saved)
        {
            SpeakLine(text, key, gender, source, false, false, age, child, feeling, false, saved);
        }

        /// <summary>A finished cloud line, already a wav file, joins the same queue as the local engines.</summary>
        public void Deliver(string path, string key, Transform source, int age, bool child, string feeling, bool cloud)
        {
            AudioClip clip = WavClip.Load(path);
            if (clip == null)
                return;
            ready.Enqueue(new Line
            {
                Key = key,
                Source = source,
                HadSource = source != null,
                Clip = clip,
                Age = age,
                Child = child,
                Feeling = feeling ?? "",
                Cloud = cloud,
            });
        }

        string SpeakLine(string text, string key, string gender, Transform source, bool interrupt, bool chatter,
            int age, bool child, string feeling, bool allowCloud, string saved)
        {
            // Reason: chosen once, even if this line is not played (voices off), so the next one uses it too
            string held = VoiceHeld.Resolve(saved, key, gender);
            if (!Enabled || (chatter && !SpeakChatter))
                return held;
            string clean = SpeechText.Clean(text);
            if (clean.Length == 0)
                return held;
            feeling = feeling ?? "";
            if (interrupt)
                StopAll();
            VoiceHeld.Use(held);
            try
            {
            return SpeakWith(key, gender, source, interrupt, chatter, age, child, feeling, allowCloud, clean, held);
            }
            finally
            {
                VoiceHeld.Clear();
            }
        }

        string SpeakWith(string key, string gender, Transform source, bool interrupt, bool chatter,
            int age, bool child, string feeling, bool allowCloud, string clean, string held)
        {
            // Reason: street talk stays on the free engine unless the player chose to pay for it (CloudStreet),
            // so a town full of voices does not spend the key by surprise
            if (allowCloud && Engine == VoiceEngines.OpenRouterChoice && (!chatter || CloudStreet))
            {
                // Reason: the first piece is short, so speech starts while the rest of the line is still being made
                List<string> pieces = SpeechText.CloudPieces(clean);
                int gen = Generation;
                // #region agent log
                VoiceDebugLog.Write("CL", "VoicePlayer.Cloud", "parts", "{\"parts\":" + pieces.Count + ",\"chars\":" + clean.Length + "}");
                // #endregion
                for (int i = 0; i < pieces.Count; i++)
                    StartCoroutine(Cloud(pieces[i], cloudSeq++, gen, key, gender, age, child, feeling, source, held));
                return held;
            }
            TtsProcess engine = CurrentEngine();
            if (engine == null)
                return held;
            var chunks = SpeechText.Chunks(clean);
            // #region agent log
            VoiceDebugLog.Write("AB", "VoicePlayer.Speak", "speak", "{\"engine\":" + SpeechText.JsonString(engine.Name) +
                ",\"chars\":" + clean.Length + ",\"chunks\":" + chunks.Count + ",\"interrupt\":" + (interrupt ? "true" : "false") +
                ",\"chatter\":" + (chatter ? "true" : "false") + ",\"child\":" + (child ? "true" : "false") +
                ",\"feeling\":" + SpeechText.JsonString(feeling) + "}");
            // #endregion
            float saved = NeuralEngine.Expressiveness;
            NeuralEngine.Expressiveness = VoiceFeel.Exaggerate(feeling, child, saved);
            float rate = Speed * VoiceFeel.Rate(feeling, child);
            foreach (string chunk in chunks)
            {
                int id = engine.Request(chunk, key, gender, rate);
                if (id < 0)
                {
                    NeuralEngine.Expressiveness = saved;
                    Debug.LogWarning("NPC Voices: " + engine.Name + " did not take the line: " + engine.LastError);
                    return held;
                }
                waiting[id] = new Line
                {
                    Key = key,
                    Source = source,
                    HadSource = source != null,
                    RequestedAt = Time.realtimeSinceStartup,
                    Age = age,
                    Child = child,
                    Feeling = feeling,
                };
            }
            NeuralEngine.Expressiveness = saved;
            return held;
        }

        System.Collections.IEnumerator Cloud(string text, int seq, int generation, string key, string gender, int age, bool child, string feeling, Transform source, string held)
        {
            cloudPending++;
            yield return OpenRouterSpeech.Fetch(text, key, gender, age, child, feeling, source, this, generation, seq, held);
            cloudPending--;
        }

        /// <summary>A finished cloud piece. It waits until every piece before it has been queued.</summary>
        public bool DeliverCloud(string path, string key, Transform source, int age, bool child, string feeling, int seq, int generation)
        {
            if (generation != Generation)
                return true;
            // Reason: the service pads each piece with silence; cut off, the sentences of one answer follow each other like speech
            AudioClip clip = WavClip.Load(path, true);
            if (clip == null)
                return false;
            cloudHold[seq] = new Line
            {
                Key = key,
                Source = source,
                HadSource = source != null,
                Clip = clip,
                Age = age,
                Child = child,
                Feeling = feeling ?? "",
                Cloud = true,
            };
            AdvanceCloud();
            return true;
        }

        /// <summary>
        /// A cloud piece that will not come (the call failed, its file was unreadable, the free voice says it instead).
        /// Reason: its place in the line stayed empty for ever, so every later cloud piece waited behind it and
        /// nobody was heard until the next line that stops all speech (a talk reply) reset the count.
        /// </summary>
        public void SkipCloud(int seq, int generation)
        {
            if (generation != Generation)
                return;
            cloudSkipped.Add(seq);
            AdvanceCloud();
        }

        void AdvanceCloud()
        {
            while (true)
            {
                Line line;
                if (cloudHold.TryGetValue(cloudPlay, out line))
                {
                    cloudHold.Remove(cloudPlay);
                    ready.Enqueue(line);
                }
                else if (!cloudSkipped.Remove(cloudPlay))
                    break;
                cloudPlay++;
            }
        }

        // Reason: a safety net - if pieces are held but no request is on its way any more, the missing one will
        // never arrive, so the held ones are played in their order instead of staying silent.
        void ReleaseHeldCloud()
        {
            if (cloudHold.Count == 0 || cloudPending > 0)
                return;
            var order = new List<int>(cloudHold.Keys);
            order.Sort();
            Debug.Log("NPC Voices: " + order.Count + " held cloud piece(s) released (piece " + cloudPlay + " never came).");
            foreach (int seq in order)
                ready.Enqueue(cloudHold[seq]);
            cloudPlay = order[order.Count - 1] + 1;
            cloudHold.Clear();
            cloudSkipped.Clear();
        }

        public void StopAll()
        {
            Generation++;
            // #region agent log
            if (waiting.Count > 0 || ready.Count > 0)
                VoiceDebugLog.Write("B", "VoicePlayer.StopAll", "lines dropped by stop/interrupt", "{\"waiting\":" + waiting.Count + ",\"ready\":" + ready.Count + "}");
            // #endregion
            if (waiting.Count > 0 && speakingEngine != null)
                speakingEngine.CancelPending();
            waiting.Clear();
            while (ready.Count > 0)
                Destroy(ready.Dequeue().Clip);
            foreach (Line held in cloudHold.Values)
                if (held.Clip != null)
                    Destroy(held.Clip);
            cloudHold.Clear();
            cloudSkipped.Clear();
            cloudSeq = 0;
            cloudPlay = 0;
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

            ReleaseHeldCloud();
            if (current != null && current.isPlaying)
                return;
            FinishCurrent();
            if (ready.Count > 0)
                Play(ready.Dequeue());
        }

        TtsProcess CurrentEngine()
        {
            // Reason: the cloud choice still keeps Piper for street talk and for a failed request, without downloading it
            int choice = Engine == VoiceEngines.OpenRouterChoice ? VoiceEngines.PiperChoice : Engine;
            bool download = Engine != VoiceEngines.OpenRouterChoice && AutoDownload;
            TtsProcess engine = engines.Ensure(choice, Speed, download);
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
            current.pitch = VoiceFeel.Pitch(line.Key, line.Child, line.Age, line.Feeling, line.Cloud);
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
