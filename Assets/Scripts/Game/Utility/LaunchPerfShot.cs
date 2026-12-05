// Test help: "-perfshot" with "-loadsave N" measures where the time goes: the steps of starting the game, the
// steps of loading the save, the frame time while standing in the loaded place, what each NPC Minds system
// costs per frame, and how much faster a frame is when the scripts of one mod are switched off for a few
// seconds (they are switched on again). Nothing is saved.
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.Utility.ModSupport;

namespace DaggerfallWorkshop.Game.Utility
{
    public partial class LaunchPerfShot : MonoBehaviour
    {
        public const string Switch = "-perfshot";
        const float Settle = 1f, Look = 5f;

        static readonly string[] frameMethods = { "Update", "LateUpdate", "FixedUpdate", "OnGUI", "OnRenderObject", "OnPreRender", "OnPostRender", "OnWillRenderObject" };

        bool loaded;
        float avg, low, worst;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (!SceneControl.HasLaunchArg(Switch))
                return;
            PerfLog.Stamp("scene ready");
            GameObject go = new GameObject("Perf Shot");
            DontDestroyOnLoad(go);
            go.AddComponent<LaunchPerfShot>();
        }

        void OnEnable() { SaveLoadManager.OnLoad += OnLoad; }
        void OnDisable() { SaveLoadManager.OnLoad -= OnLoad; }

        void OnLoad(SaveData_v1 saveData)
        {
            if (loaded)
                return;
            loaded = true;
            StartCoroutine(Run());
        }

        /// <summary>Average frame, the slowest 1 in 100 frames, and the single slowest frame, in milliseconds.</summary>
        IEnumerator Frames(float seconds)
        {
            var times = new List<float>();
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until)
            {
                yield return null;
                times.Add(Time.unscaledDeltaTime * 1000f);
            }
            times.Sort();
            float sum = 0f;
            foreach (float t in times)
                sum += t;
            avg = times.Count > 0 ? sum / times.Count : 0f;
            low = times.Count > 0 ? times[Mathf.Min(times.Count - 1, (int)(times.Count * 0.99f))] : 0f;
            worst = times.Count > 0 ? times[times.Count - 1] : 0f;
        }

        string Shown()
        {
            return avg.ToString("0.00") + "ms (" + (avg > 0f ? 1000f / avg : 0f).ToString("0") + " fps), 1-in-100 " + low.ToString("0.0") + "ms, slowest " + worst.ToString("0") + "ms";
        }

        static string FrameWork(System.Type type)
        {
            string found = "";
            foreach (string name in frameMethods)
                for (System.Type t = type; t != null && t != typeof(MonoBehaviour); t = t.BaseType)
                    if (t.GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly) != null)
                    {
                        found += (found.Length > 0 ? "+" : "") + name;
                        break;
                    }
            return found;
        }

        /// <summary>"523: Exterior 300, Weather 120, ..." - how many of these things hang under each top object.</summary>
        static string Under<T>(int depth) where T : Component
        {
            var count = new Dictionary<string, int>();
            int all = 0;
            foreach (T c in FindObjectsOfType<T>())
            {
                if (c == null || !c.gameObject.activeInHierarchy)
                    continue;
                all++;
                // Reason: the top object alone is often "Exterior"; one or two steps down names the owner.
                var chain = new List<Transform>();
                for (Transform t = c.transform; t != null; t = t.parent)
                    chain.Add(t);
                string name = "";
                for (int i = chain.Count - 1; i >= 0 && i >= chain.Count - depth; i--)
                    name += (name.Length > 0 ? "/" : "") + System.Text.RegularExpressions.Regex.Replace(chain[i].name, @"[\d\[\]\(\)=,\.\- ]+", "#");
                int n;
                count.TryGetValue(name, out n);
                count[name] = n + 1;
            }
            var rows = new List<KeyValuePair<string, int>>(count);
            rows.Sort((a, b) => b.Value.CompareTo(a.Value));
            string text = all + ":";
            for (int i = 0; i < rows.Count && i < 8; i++)
                text += " " + rows[i].Key + " " + rows[i].Value + ",";
            return text;
        }

        float lastBase;

        /// <summary>Switches one thing off for a few seconds and reports the frame time without it, next to the frame time just before.</summary>
        IEnumerator Without(string what, System.Action off, System.Action on)
        {
            yield return Frames(4f);
            lastBase = avg;
            off();
            yield return new WaitForSecondsRealtime(Settle);
            yield return Frames(Look);
            float without = avg;
            on();
            yield return new WaitForSecondsRealtime(Settle);
            Debug.Log("Perf without " + what + ": " + without.ToString("0.0") + "ms, with it " + lastBase.ToString("0.0") + "ms, costs " + (lastBase - without).ToString("0.0") + "ms");
        }

        static List<Behaviour> Named(string part)
        {
            var found = new List<Behaviour>();
            foreach (Behaviour b in FindObjectsOfType<Behaviour>())
                if (b != null && b.enabled && b.GetType().Name.Contains(part))
                    found.Add(b);
            return found;
        }

        static List<Renderer> RenderersUnder(string rootPart, bool particles)
        {
            var found = new List<Renderer>();
            foreach (Renderer r in FindObjectsOfType<Renderer>())
            {
                if (r == null || !r.enabled || (r is ParticleSystemRenderer) != particles)
                    continue;
                bool under = rootPart.Length == 0;
                for (Transform t = r.transform; t != null && !under; t = t.parent)
                    under = t.name.StartsWith(rootPart);
                if (under)
                    found.Add(r);
            }
            return found;
        }

        static void Set<T>(List<T> list, bool on) where T : Component
        {
            foreach (T c in list)
            {
                if (c == null)
                    continue;
                Renderer r = c as Renderer;
                Behaviour b = c as Behaviour;
                if (r != null) r.enabled = on;
                if (b != null) b.enabled = on;
            }
        }

        /// <summary>How the ground is set up, whether something keeps changing it, and what each of its settings costs.</summary>
        IEnumerator Ground(List<Terrain> terrains)
        {
            if (terrains.Count == 0)
                yield break;
            Terrain t0 = terrains[0];
            TerrainData d = t0.terrainData;
            Debug.Log("Perf ground: pieces=" + terrains.Count + " height points=" + d.heightmapResolution + " pixel error=" + t0.heightmapPixelError +
                      " instanced=" + t0.drawInstanced + " shadows=" + t0.shadowCastingMode + " base map distance=" + t0.basemapDistance.ToString("0") +
                      " layers=" + d.alphamapLayers + " paint size=" + d.alphamapResolution + " grass kinds=" + d.detailPrototypes.Length +
                      " grass grid=" + d.detailResolution + " grass density=" + t0.detailObjectDensity + " tree distance=" + t0.treeDistance.ToString("0") +
                      " trees=" + d.treeInstanceCount + " material=" + (t0.materialTemplate != null ? t0.materialTemplate.shader.name : "none") +
                      " draws trees and grass=" + t0.drawTreesAndFoliage);
            // Does anything keep changing the ground while the player stands still?
            int changes = 0;
            float strength = d.wavingGrassStrength, amount = d.wavingGrassAmount, speed = d.wavingGrassSpeed;
            Color tint = d.wavingGrassTint;
            float pixel = t0.heightmapPixelError, dist = t0.detailObjectDistance, density = t0.detailObjectDensity;
            for (int i = 0; i < 120; i++)
            {
                yield return null;
                TerrainData now = t0.terrainData;
                if (now != d || now.wavingGrassStrength != strength || now.wavingGrassAmount != amount || now.wavingGrassSpeed != speed || now.wavingGrassTint != tint ||
                    t0.heightmapPixelError != pixel || t0.detailObjectDistance != dist || t0.detailObjectDensity != density)
                {
                    changes++;
                    d = now;
                    strength = d.wavingGrassStrength; amount = d.wavingGrassAmount; speed = d.wavingGrassSpeed; tint = d.wavingGrassTint;
                    pixel = t0.heightmapPixelError; dist = t0.detailObjectDistance; density = t0.detailObjectDensity;
                }
            }
            Debug.Log("Perf ground changed while standing still: " + changes + " of 120 frames (wind strength=" + strength + " amount=" + amount + " speed=" + speed + ")");
            yield return Without("ground drawn the old way (instanced on)",
                () => { foreach (Terrain tr in terrains) if (tr != null) tr.drawInstanced = !tr.drawInstanced; },
                () => { foreach (Terrain tr in terrains) if (tr != null) tr.drawInstanced = !tr.drawInstanced; });
            yield return Without("fine ground shape (pixel error 40)",
                () => { foreach (Terrain tr in terrains) if (tr != null) tr.heightmapPixelError = 40f; },
                () => { foreach (Terrain tr in terrains) if (tr != null) tr.heightmapPixelError = pixel; });
            float baseDist = t0.basemapDistance;
            yield return Without("far ground paint (base map distance 0)",
                () => { foreach (Terrain tr in terrains) if (tr != null) tr.basemapDistance = 0f; },
                () => { foreach (Terrain tr in terrains) if (tr != null) tr.basemapDistance = baseDist; });
            yield return Without("ground trees and grass",
                () => { foreach (Terrain tr in terrains) if (tr != null) tr.drawTreesAndFoliage = false; },
                () => { foreach (Terrain tr in terrains) if (tr != null) tr.drawTreesAndFoliage = true; });
            UnityEngine.Rendering.ShadowCastingMode mode = t0.shadowCastingMode;
            yield return Without("ground shadows",
                () => { foreach (Terrain tr in terrains) if (tr != null) tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; },
                () => { foreach (Terrain tr in terrains) if (tr != null) tr.shadowCastingMode = mode; });
            // Only the nine pieces around the player.
            var far = new List<Terrain>();
            Vector3 me = GameManager.Instance.PlayerObject.transform.position;
            foreach (Terrain tr in terrains)
                if (tr != null && Vector3.Distance(tr.transform.position + tr.terrainData.size * 0.5f, me) > tr.terrainData.size.x * 1.6f)
                    far.Add(tr);
            yield return Without("far ground pieces x" + far.Count, () => Set(far, false), () => Set(far, true));
        }

        /// <summary>Stands still and switches parts of the picture off one at a time, all in one run, so they compare fairly.</summary>
        IEnumerator Soak(GameManager game)
        {
            SettingsManager s = DaggerfallUnity.Settings;
            string cams = "";
            foreach (Camera c in Camera.allCameras)
            {
                cams += " [" + c.name + " far=" + c.farClipPlane.ToString("0") + " path=" + c.actualRenderingPath + ":";
                foreach (Behaviour b in c.GetComponents<Behaviour>())
                    if (b.enabled)
                        cams += " " + b.GetType().Name;
                cams += "]";
            }
            Debug.Log("Perf settings: quality=" + QualitySettings.names[QualitySettings.GetQualityLevel()] + " terrain distance=" + s.TerrainDistance +
                      " shadows=" + QualitySettings.shadows + " shadow distance=" + QualitySettings.shadowDistance.ToString("0") + " exterior light shadows=" + s.ExteriorLightShadows +
                      " antialiasing=" + s.AntialiasingMethod + " ambient occlusion=" + s.AmbientOcclusionEnable + " bloom=" + s.BloomEnable + " retro=" + s.RetroRenderingMode +
                      " pixel lights=" + QualitySettings.pixelLightCount + " full screen=" + Screen.fullScreen + " focused=" + Application.isFocused +
                      " weather=" + game.WeatherManager.PlayerWeather.WeatherType + " cameras:" + cams);
            Debug.Log("Perf where particles are: " + Under<ParticleSystem>(4));
            Debug.Log("Perf where renderers are: " + Under<Renderer>(4));
            Debug.Log("Perf where lights are: " + Under<Light>(4));

            if (SceneControl.HasLaunchArg("-perftrees"))
            {
                yield return Trees(game);
                Debug.Log("Perf done");
                Application.Quit();
                yield break;
            }
            int w = Screen.width, h = Screen.height;
            yield return Without("half the screen size (the graphics card's share)", () => Screen.SetResolution(w / 2, h / 2, Screen.fullScreen), () => Screen.SetResolution(w, h, Screen.fullScreen));
            List<Renderer> parts = RenderersUnder("", true);
            yield return Without("particles drawn x" + parts.Count, () => Set(parts, false), () => Set(parts, true));
            var systems = new List<ParticleSystem>();
            foreach (ParticleSystem ps in FindObjectsOfType<ParticleSystem>())
                if (ps != null && ps.gameObject.activeSelf)
                    systems.Add(ps);
            yield return Without("particle objects at all x" + systems.Count,
                () => { foreach (ParticleSystem ps in systems) if (ps != null) ps.gameObject.SetActive(false); },
                () => { foreach (ParticleSystem ps in systems) if (ps != null) ps.gameObject.SetActive(true); });
            var lamps = new List<Light>();
            foreach (Light l in FindObjectsOfType<Light>())
                if (l != null && l.enabled && l.type != LightType.Directional)
                    lamps.Add(l);
            yield return Without("lamps and fires lit x" + lamps.Count, () => Set(lamps, false), () => Set(lamps, true));
            ShadowQuality shadows = QualitySettings.shadows;
            yield return Without("shadows", () => QualitySettings.shadows = ShadowQuality.Disable, () => QualitySettings.shadows = shadows);
            List<Behaviour> post = Named("PostProcess");
            yield return Without("screen effects x" + post.Count, () => Set(post, false), () => Set(post, true));
            List<Renderer> town = RenderersUnder("DaggerfallLocation", false);
            yield return Without("towns drawn x" + town.Count, () => Set(town, false), () => Set(town, true));
            List<Renderer> land = RenderersUnder("DaggerfallTerrain", false);
            yield return Without("land, trees and grass drawn x" + land.Count, () => Set(land, false), () => Set(land, true));
            var terrains = new List<Terrain>(FindObjectsOfType<Terrain>());
            yield return Without("ground itself x" + terrains.Count, () => Set(terrains, false), () => Set(terrains, true));
            float detail = terrains.Count > 0 ? terrains[0].detailObjectDistance : 0f;
            yield return Without("grass (detail distance " + detail.ToString("0") + ")",
                () => { foreach (Terrain tr in terrains) if (tr != null) tr.detailObjectDistance = 0f; },
                () => { foreach (Terrain tr in terrains) if (tr != null) tr.detailObjectDistance = detail; });
            yield return Ground(terrains);
            // The scripts of each mod, one mod at a time, each next to its own "before" reading.
            Mod[] mods = ModManager.Instance != null ? ModManager.Instance.GetAllMods() : new Mod[0];
            var groups = new Dictionary<string, List<MonoBehaviour>>();
            foreach (MonoBehaviour b in FindObjectsOfType<MonoBehaviour>())
            {
                if (b == null || b == this || !b.isActiveAndEnabled || FrameWork(b.GetType()).Length == 0)
                    continue;
                string owner = Owner(b.GetType(), mods);
                if (owner.Length == 0)
                    continue;
                if (!groups.ContainsKey(owner))
                    groups[owner] = new List<MonoBehaviour>();
                groups[owner].Add(b);
            }
            foreach (KeyValuePair<string, List<MonoBehaviour>> g in groups)
            {
                List<MonoBehaviour> list = g.Value;
                yield return Without("scripts of " + g.Key + " x" + list.Count, () => Set(list, false), () => Set(list, true));
            }
            var others = new List<Camera>();
            foreach (Camera c in Camera.allCameras)
                if (c != Camera.main && c.enabled)
                    others.Add(c);
            yield return Without("the second camera x" + others.Count, () => Set(others, false), () => Set(others, true));
            yield return Frames(10f);
            Debug.Log("Perf frame at the end: " + Shown());
            Debug.Log("Perf done");
            Application.Quit();
        }
        /// <summary>The mod a script belongs to, or "" for the game itself and Unity.</summary>
        static string Owner(System.Type type, Mod[] mods)
        {
            foreach (Mod mod in mods)
                if (mod != null && mod.Owns(type.Assembly))
                    return mod.Title;
            string space = type.Namespace ?? "";
            if (space.StartsWith("NpcMinds"))
                return "NPC Minds";
            if (space.StartsWith("DaggerfallWorkshop") || space.StartsWith("Unity") || space.StartsWith("DaggerfallConnect") || space.StartsWith("Wenzil"))
                return "";
            // Reason: code built into the game that is no part of Daggerfall Unity itself (built-in mods).
            return type.Assembly.GetName().Name == "Assembly-CSharp" ? (space.Length > 0 ? space : type.Name) + " (built in)" : "";
        }

        IEnumerator Run()
        {
            GameManager game = null;
            for (int i = 0; i < 120; i++)
            {
                game = GameManager.Instance;
                if (game != null && game.IsPlayingGame() && game.PlayerGPS != null && game.PlayerGPS.HasCurrentLocation)
                    break;
                yield return new WaitForSecondsRealtime(1f);
            }
            PerfLog.Stamp("playing");
            Debug.Log("Perf start-up moments: " + PerfLog.Stamps());
            Debug.Log("Perf start-up: " + PerfLog.Top("start", 6));
            Debug.Log("Perf mod compile: " + PerfLog.Top("compile", 12));
            Debug.Log("Perf mod start (menu): " + PerfLog.Top("loader Start", 12));
            Debug.Log("Perf mod start (game): " + PerfLog.Top("loader Game", 12));
            Debug.Log("Perf save load, before: " + PerfLog.Top("load start listener", 8));
            Debug.Log("Perf save load, after: " + PerfLog.Top("load end listener", 12));
            // Reason: the world keeps streaming in for a while after a load; measure the settled game.
            yield return new WaitForSecondsRealtime(25f);
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            yield return new WaitForSecondsRealtime(2f);

            int gc = System.GC.CollectionCount(0);
            NpcMinds.NpcTickCost.Clear();
            NpcMinds.NpcTickCost.On = true;
            yield return Frames(20f);
            NpcMinds.NpcTickCost.On = false;
            float baseline = avg;
            Debug.Log("Perf frame: " + Shown() + " memory clean-ups in 20 s=" + (System.GC.CollectionCount(0) - gc) +
                      " managed memory=" + (System.GC.GetTotalMemory(false) / 1048576) + "MB at=" + game.PlayerGPS.CurrentLocation.Name +
                      " screen=" + Screen.width + "x" + Screen.height);
            Debug.Log("Perf foliage tiles: " + TerrainFoliageCull.Tiles + " with trees=" + TerrainFoliageCull.Drawn);
            Debug.Log("Perf nature: " + PerfLog.Top("nature layout", 1) + " | " + PerfLog.Top("nature tree models", 1));
            if (SceneControl.HasLaunchArg("-perffast"))
            {
                string folder = @"C:\Users\cybes\DAGGERFALL\tools\_lw\shots";
                System.IO.Directory.CreateDirectory(folder);
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(folder, "perf.png"));
                yield return new WaitForSecondsRealtime(2f);
                // The other way, so the picture shows whether the trees around the town are still there.
                var ui = DaggerfallUI.UIManager;
                for (int n = 0; n < 6 && ui.TopWindow != null && ui.TopWindow.GetType().Name != "DaggerfallHUD"; n++)
                    ui.PopWindow();
                if (game.PlayerMouseLook != null)
                {
                    game.PlayerMouseLook.Yaw += 180f;
                    game.PlayerMouseLook.Pitch = 0f;
                }
                yield return new WaitForSecondsRealtime(1.5f);
                Debug.Log("Perf foliage after turning: tiles=" + TerrainFoliageCull.Tiles + " with trees=" + TerrainFoliageCull.Drawn);
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(folder, "perf2.png"));
                yield return new WaitForSecondsRealtime(2f);
                Debug.Log("Perf done");
                Application.Quit();
                yield break;
            }
            Debug.Log("Perf NPC Minds systems: " + NpcMinds.NpcTickCost.Report(10));

            int lights = 0, shadows = 0;
            foreach (Light l in FindObjectsOfType<Light>())
            {
                if (!l.isActiveAndEnabled)
                    continue;
                lights++;
                if (l.shadows != LightShadows.None)
                    shadows++;
            }
            Debug.Log("Perf scene: objects=" + FindObjectsOfType<Transform>().Length + " renderers=" + FindObjectsOfType<Renderer>().Length +
                      " lights=" + lights + " with shadows=" + shadows + " particle systems=" + FindObjectsOfType<ParticleSystem>().Length +
                      " scripts=" + FindObjectsOfType<MonoBehaviour>().Length);

            if (SceneControl.HasLaunchArg("-perfsoak"))
            {
                yield return Soak(game);
                yield break;
            }
            // The scripts of each mod, switched off for a few seconds.
            Mod[] mods = ModManager.Instance != null ? ModManager.Instance.GetAllMods() : new Mod[0];
            var groups = new Dictionary<string, List<MonoBehaviour>>();
            var work = new Dictionary<string, string>();
            foreach (MonoBehaviour b in FindObjectsOfType<MonoBehaviour>())
            {
                if (b == null || b == this || !b.isActiveAndEnabled)
                    continue;
                string does = FrameWork(b.GetType());
                if (does.Length == 0)
                    continue;
                string owner = Owner(b.GetType(), mods);
                if (owner.Length == 0)
                    continue;
                if (!groups.ContainsKey(owner))
                {
                    groups[owner] = new List<MonoBehaviour>();
                    work[owner] = "";
                }
                groups[owner].Add(b);
                if (does.Contains("OnGUI") && !work[owner].Contains("OnGUI"))
                    work[owner] += " OnGUI";
            }
            var rows = new List<KeyValuePair<string, float>>();
            foreach (KeyValuePair<string, List<MonoBehaviour>> g in groups)
            {
                foreach (MonoBehaviour b in g.Value)
                    if (b != null)
                        b.enabled = false;
                yield return new WaitForSecondsRealtime(Settle);
                yield return Frames(Look);
                foreach (MonoBehaviour b in g.Value)
                    if (b != null)
                        b.enabled = true;
                rows.Add(new KeyValuePair<string, float>(g.Key + " x" + g.Value.Count + work[g.Key], baseline - avg));
                yield return new WaitForSecondsRealtime(Settle);
            }
            rows.Sort((a, b) => b.Value.CompareTo(a.Value));
            string text = "";
            for (int i = 0; i < rows.Count; i++)
                text += (i > 0 ? "; " : "") + rows[i].Key + " " + rows[i].Value.ToString("0.00");
            Debug.Log("Perf ms saved per frame with a mod's scripts off (" + rows.Count + " groups): " + text);
            yield return Frames(10f);
            Debug.Log("Perf frame again (all on): " + Shown() + " first=" + baseline.ToString("0.00") + "ms");

            // Nothing drawn: what is left is the cost of scripts, physics and sound.
            var cameras = new List<Camera>();
            foreach (Camera c in Camera.allCameras)
                if (c.enabled)
                {
                    cameras.Add(c);
                    c.enabled = false;
                }
            yield return new WaitForSecondsRealtime(Settle);
            yield return Frames(Look);
            foreach (Camera c in cameras)
                c.enabled = true;
            Debug.Log("Perf frame with nothing drawn: " + Shown() + " cameras=" + cameras.Count);
            Debug.Log("Perf done");
            Application.Quit();
        }
    }
}
