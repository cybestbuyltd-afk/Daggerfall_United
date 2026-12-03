// Project:         Daggerfall Unity
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Notes:           Test help: "-packcheck" on the command line (with "-continue") reports in Player.log what the
//                  built-in packs really gave the running game, saves pictures and quits.

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.Game.Utility
{
    /// <summary>
    /// Started with "-packcheck" (together with "-continue", which loads the most recent save). Once the save is
    /// in, it writes lines "Pack check: ..." to the log: the packs in load order with the number of files each
    /// one really supplies (the rest is overridden by a pack above it), the enemies the game now knows and the
    /// names of the new ones, and one new enemy put in front of the player with the picture it is drawn with.
    /// Pictures "pack-view.png" and "pack-enemy.png" go to "UiShots". Nothing is saved.
    /// Reason: that a pack file is loaded says little; what counts is what reaches the game.
    /// </summary>
    public class LaunchPackCheck : MonoBehaviour
    {
        public const string Switch = "-packcheck";
        /// <summary>With the main switch: before the game starts its mods, changes to the other DREAM style the
        /// way the start screen does (packs let go and loaded again), so that path is checked in the game too.</summary>
        public const string SwapSwitch = "-packswap";

        bool loaded;
        float lookPitch = float.NaN;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (!SceneControl.HasLaunchArg(Switch))
                return;
            if (SceneControl.HasLaunchArg(SwapSwitch) && ModManager.Instance != null)
            {
                SettingsManager settings = DaggerfallUnity.Settings;
                settings.DreamStyle = settings.DreamStyle == BuiltInPacks.Style90s ? BuiltInPacks.StyleRemaster : BuiltInPacks.Style90s;
                Debug.LogFormat("Pack check: style changed to {0} before the game starts, packs reloaded: {1}",
                    BuiltInPacks.DreamStyleFolder, ModManager.Instance.ReloadBuiltInPacks());
            }
            GameObject go = new GameObject("Pack Check");
            DontDestroyOnLoad(go);
            go.AddComponent<LaunchPackCheck>();
        }

        void OnEnable()
        {
            SaveLoadManager.OnLoad += OnLoad;
        }

        void OnDisable()
        {
            SaveLoadManager.OnLoad -= OnLoad;
        }

        void OnLoad(SaveData_v1 saveData)
        {
            if (loaded)
                return;
            loaded = true;
            StartCoroutine(Check());
        }

        IEnumerator Check()
        {
            string folder = Path.Combine(Application.persistentDataPath, "UiShots");
            Directory.CreateDirectory(folder);

            // The world and its textures need a moment after the load
            yield return new WaitForSecondsRealtime(8f);

            ReportPacks();
            ReportTavern();
            ReportModels();
            ReportWindows();
            int[] custom = ReportEnemies();
            ReportGrass();

            // Ground cover is underfoot; the view has to tilt down to show it
            lookPitch = 50f;
            yield return new WaitForSecondsRealtime(0.4f);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "pack-grass.png"));
            yield return new WaitForSecondsRealtime(0.6f);
            lookPitch = float.NaN;

            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "pack-view.png"));
            yield return new WaitForSecondsRealtime(0.8f);

            if (custom.Length > 0)
            {
                GameObject enemy = PlaceEnemy(custom[custom.Length / 2]);
                yield return new WaitForSecondsRealtime(2.5f);
                ReportEnemy(enemy);
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, "pack-enemy.png"));
                yield return new WaitForSecondsRealtime(0.8f);
            }

            Debug.Log("Pack check: done");
            Application.Quit();
        }

        // Reason: the game only turns the view from mouse input, which an unattended window never gets
        void LateUpdate()
        {
            if (float.IsNaN(lookPitch) || !GameManager.HasInstance || !GameManager.Instance.MainCamera)
                return;
            Transform view = GameManager.Instance.MainCamera.transform;
            Vector3 angles = view.localEulerAngles;
            view.localEulerAngles = new Vector3(lookPitch, angles.y, angles.z);
        }

        // The detail layers on the ground the player stands on: Real Grass writes these when it is running
        static void ReportGrass()
        {
            Transform player = GameManager.Instance.StreamingWorld.PlayerTerrainTransform;
            Terrain terrain = player != null ? player.GetComponentInChildren<Terrain>() : null;
            DetailPrototype[] details = terrain != null && terrain.terrainData != null ? terrain.terrainData.detailPrototypes : null;
            if (details == null || details.Length == 0)
            {
                Debug.Log("Pack check: terrain details none");
                return;
            }
            string names = string.Empty;
            for (int i = 0; i < details.Length; i++)
            {
                UnityEngine.Object proto = details[i].prototype != null ? (UnityEngine.Object)details[i].prototype : details[i].prototypeTexture;
                names += " " + (proto != null ? proto.name : "?");
            }
            Debug.LogFormat("Pack check: terrain details {0}:{1}", details.Length, names);
        }

        // Each built-in pack, lowest first: how many files it holds and how many of them the game takes from it
        static void ReportPacks()
        {
            Mod[] mods = ModManager.Instance.GetAllMods(true);
            List<HashSet<string>> names = new List<HashSet<string>>();
            foreach (Mod mod in mods)
            {
                HashSet<string> set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                if (!mod.IsCore && mod.AssetBundle != null)
                {
                    foreach (string path in mod.AssetNames)
                        set.Add(Path.GetFileName(path));
                }
                names.Add(set);
            }

            for (int i = 0; i < mods.Length; i++)
            {
                if (!mods[i].IsBuiltIn || mods[i].IsCore)
                    continue;
                int hidden = 0;
                Dictionary<string, int> by = new Dictionary<string, int>();
                foreach (string name in names[i])
                {
                    // Reason: the game asks the mods from the top of the load order down; the first that has it wins
                    for (int above = mods.Length - 1; above > i; above--)
                    {
                        if (!names[above].Contains(name))
                            continue;
                        hidden++;
                        int count;
                        by.TryGetValue(mods[above].Title, out count);
                        by[mods[above].Title] = count + 1;
                        break;
                    }
                }
                string who = string.Empty;
                foreach (KeyValuePair<string, int> pair in by)
                    who += string.Format(" [{0}: {1}]", pair.Key, pair.Value);
                Debug.LogFormat("Pack check: {0,3} {1} | files {2}, used {3}, overridden {4}{5}",
                    mods[i].LoadPriority, mods[i].Title, names[i].Count, names[i].Count - hidden, hidden, who);
            }
        }

        // Reason: one tavern the pack names, read through the same call the game uses when it builds a block.
        static void ReportTavern()
        {
            DaggerfallWorkshop.Utility.AssetInjection.BuildingReplacementData data;
            bool found = DaggerfallWorkshop.Utility.AssetInjection.WorldDataReplacement.GetBuildingReplacementData("TVRNAM09.RMB", 361, 1, out data);
            int outside = 0, inside = 0;
            if (found && data.RmbSubRecord.Exterior.Block3dObjectRecords != null)
                outside = data.RmbSubRecord.Exterior.Block3dObjectRecords.Length;
            if (found && data.RmbSubRecord.Interior.Block3dObjectRecords != null)
                inside = data.RmbSubRecord.Interior.Block3dObjectRecords.Length;
            Debug.LogFormat("Pack check: tavern TVRNAM09.RMB-361-building1 {0}",
                found ? "loaded type " + data.BuildingType + " quality " + data.Quality + " outside " + outside + " inside " + inside : "NOT FOUND");
        }

        // Reason: one model id the pack names, read through the same lookup the game uses when it draws a model.
        static void ReportModels()
        {
            int packs = 0, named = 0;
            string sample = "none";
            bool loaded = false;
            foreach (Mod mod in ModManager.Instance.GetAllMods(true))
            {
                if (!mod.IsBuiltIn || mod.AssetNames == null)
                    continue;
                if (!string.Equals(Path.GetFileName(mod.DirPath), BuiltInPacks.ModelsFolder, StringComparison.OrdinalIgnoreCase))
                    continue;
                packs++;
                foreach (string path in mod.AssetNames)
                {
                    string name = Path.GetFileNameWithoutExtension(path);
                    if (name.Length < 4 || name.Length > 6)
                        continue;
                    bool digits = true;
                    for (int i = 0; i < name.Length; i++)
                        if (name[i] < '0' || name[i] > '9') { digits = false; break; }
                    if (!digits)
                        continue;
                    named++;
                    if (loaded)
                        continue;
                    GameObject go;
                    if (ModManager.Instance.TryGetAsset(name, false, out go) && go != null)
                    {
                        loaded = true;
                        sample = name;
                    }
                }
            }
            Debug.LogFormat("Pack check: handpainted packs {0}, model names {1}, first model {2}", packs, named, loaded ? sample + " loaded" : "NOT FOUND");
        }

        // Reason: the glass version of one rebuilt tavern, plus one texture from the pack, both through the game's own lookups.
        static void ReportWindows()
        {
            DaggerfallWorkshop.Utility.AssetInjection.BuildingReplacementData data;
            bool found = DaggerfallWorkshop.Utility.AssetInjection.WorldDataReplacement.GetBuildingReplacementData("TVRNAM09.RMB", 361, 0, out data);
            int inside = 0;
            if (found && data.RmbSubRecord.Interior.Block3dObjectRecords != null)
                inside = data.RmbSubRecord.Interior.Block3dObjectRecords.Length;
            int packs = 0, tried = 0;
            string sample = "NOT FOUND";
            foreach (Mod mod in ModManager.Instance.GetAllMods(true))
            {
                if (!mod.IsBuiltIn || mod.AssetNames == null)
                    continue;
                if (!string.Equals(Path.GetFileName(mod.DirPath), BuiltInPacks.WindowsFolder, StringComparison.OrdinalIgnoreCase))
                    continue;
                packs++;
                foreach (string path in mod.AssetNames)
                {
                    if (sample != "NOT FOUND" || tried > 40)
                        break;
                    string name = Path.GetFileNameWithoutExtension(path);
                    if (name.Length < 3)
                        continue;
                    tried++;
                    UnityEngine.Object asset;
                    if (ModManager.Instance.TryGetAsset(name, false, out asset) && asset != null)
                        sample = name + " loaded";
                }
            }
            Debug.LogFormat("Pack check: windows packs {0}, asset {1}, tavern patch building0 {2}",
                packs, sample, found ? "loaded inside " + inside : "NOT FOUND");
        }

        // The enemies the game knows; returns the ids of those that are not part of the classic game
        static int[] ReportEnemies()
        {
            List<int> custom = new List<int>();
            foreach (MobileEnemy enemy in EnemyBasics.Enemies)
            {
                if (!Enum.IsDefined(typeof(MobileTypes), (MobileTypes)enemy.ID))
                    custom.Add(enemy.ID);
            }
            string sample = string.Empty;
            for (int i = 0; i < custom.Count; i += Mathf.Max(1, custom.Count / 6))
                sample += string.Format(" {0}={1};", custom[i], TextManager.Instance.GetLocalizedEnemyName(custom[i]));
            Debug.LogFormat("Pack check: enemies known {0}, new {1}.{2}", EnemyBasics.Enemies.Length, custom.Count, sample);
            Debug.LogFormat("Pack check: text provider {0}", DaggerfallUnity.Instance.TextProvider.GetType().Name);
            ReportWallTexture();
            return custom.ToArray();
        }

        // Size of one classic wall texture as the game now gets it: tells the art styles apart
        static void ReportWallTexture()
        {
            const string name = "007_0-0";
            foreach (Mod mod in ModManager.Instance.EnumerateModsReverse())
            {
                if (mod.IsCore || mod.AssetBundle == null || !mod.HasAsset(name))
                    continue;
                Material material = mod.GetAsset<Material>(name);
                Texture texture = material != null ? material.mainTexture : null;
                Debug.LogFormat("Pack check: wall texture {0} comes from '{1}', {2}", name, mod.Title,
                    texture != null ? texture.width + "x" + texture.height : "no picture");
                return;
            }
            Debug.LogFormat("Pack check: wall texture {0} comes from the classic game files", name);
        }

        static GameObject PlaceEnemy(int id)
        {
            Transform player = GameManager.Instance.PlayerObject.transform;
            Transform view = GameManager.Instance.MainCamera.transform;
            Vector3 ahead = new Vector3(view.forward.x, 0, view.forward.z).normalized;
            // Reason: passive, so it stands still for its picture instead of running at the player
            GameObject go = GameObjectHelper.CreateEnemy("Pack check enemy", (MobileTypes)id, Vector3.zero,
                MobileGender.Unspecified, null, MobileReactions.Passive);
            go.transform.position = player.position + ahead * 3.5f;
            go.SetActive(true);
            return go;
        }

        static void ReportEnemy(GameObject go)
        {
            if (go == null)
            {
                Debug.Log("Pack check: FAIL the new enemy was not created");
                return;
            }
            DaggerfallEntityBehaviour behaviour = go.GetComponent<DaggerfallEntityBehaviour>();
            EnemyEntity entity = behaviour != null ? behaviour.Entity as EnemyEntity : null;
            MeshRenderer renderer = go.GetComponentInChildren<MeshRenderer>();
            Texture texture = renderer != null && renderer.sharedMaterial != null ? renderer.sharedMaterial.mainTexture : null;
            Debug.LogFormat("Pack check: placed '{0}' (id {1}, level {2}, health {3}), picture {4}",
                entity != null ? TextManager.Instance.GetLocalizedEnemyName(entity.MobileEnemy.ID) : "?",
                entity != null ? entity.MobileEnemy.ID : -1, entity != null ? entity.Level : -1,
                entity != null ? entity.MaxHealth : -1,
                texture != null ? string.Format("{0}x{1} '{2}'", texture.width, texture.height, texture.name) : "none: FAIL");
        }
    }
}
