using System.Reflection;
using DaggerfallWorkshop.Game;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.Weather;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility.ModSupport;
using DaggerfallWorkshop.Utility;
using UnityEngine;

namespace DaggerfallWorkshop.Game.Weather
{
    public sealed class EnhancedSnow : MonoBehaviour
    {
        private const float SpawnCellSize = 24f;
        private const float DownhillLifetime = 9f;
        private const float CoverageWidth = 450f;
        private const float MinimumScreenSize = 0.0015f;
        private const float WideEmissionRate = 1800f;
        private const int WideParticleLimit = 65000;
        private const float NearbyEmissionRate = 350f;
        private const float NearbyWidth = 96f;
        private const float FastTravelSpeed = 6f;
        private const float MinimumSpawnHeight = 78f;
        private const float MaximumSpawnHeight = 102f;

        private Terrain[] terrains;
        private float nextTerrainRefresh;
        private float snowStartupTime;
        private bool prefillOnArrival;
        private float wideBudget;
        private float nearbyBudget;
        private int wideSpawnIndex;
        private int nearbySpawnIndex;
        private Vector3 spawnAnchor;
        private Vector2 spawnBlend;

        private GameObject snowRoot;
        private PlayerWeather gateOwner;
        private const string TransparentWindowsGuid = "0dc0cb46-44bc-4efa-8f80-0c73fda8ae8d";
        private Mod transparentWindows;
        private bool checkedTransparentWindows;
        private PropertyInfo windowInstanceProperty;
        private FieldInfo windowSnowField;
        private FieldInfo windowClipField;
        private Object boundWindowInstance;
        private GameObject weatherGate;
        private Transform originalSnowParent;
        private Vector3 originalSnowLocalPosition;
        private Quaternion originalSnowLocalRotation;
        private Vector3 originalSnowLocalScale;
        private ParticleSystem adjustedSystem;
        private ParticleSystem.MinMaxCurve originalLifetime;
        private Vector3 originalShapeScale;
        private Vector3 expandedShapeScale;
        private bool lifetimeChanged;
        private bool shapeChanged;
        private ParticleSystemRenderer snowRenderer;
        private float originalMinimumSize;
        private ParticleSystem.MinMaxCurve originalEmissionRate;
        private int originalParticleLimit;
        private bool emissionChanged;
        private bool originalLifetimeColorEnabled;
        private ParticleSystemSimulationSpace originalSimulationSpace;
        private Transform originalCustomSpace;
        private ParticleSystemCullingMode originalCullingMode;

        static EnhancedSnow live;

        // Reason: the pack script does not compile here. This starts the one snowfall, or removes it when the pack is off.
        public static void Apply(bool on)
        {
            if (!on)
            {
                if (live != null)
                    Destroy(live.gameObject);
                return;
            }
            if (live != null)
                return;
            GameObject root = new GameObject("Enhanced Snow Effects");
            DontDestroyOnLoad(root);
            live = root.AddComponent<EnhancedSnow>();
        }
        private void OnEnable()
        {
            FloatingOrigin.OnPositionUpdate += ShiftFlakes;
            SaveLoadManager.OnLoad += QueueSnowPrefill;
            PlayerEnterExit.OnTransitionExterior += QueueExteriorPrefill;
            PlayerEnterExit.OnTransitionDungeonExterior += QueueExteriorPrefill;
            DaggerfallTravelPopUp.OnPostFastTravel += QueueArrivalPrefill;
        }

        private void QueueSnowPrefill(SaveData_v1 saveData)
        {
            prefillOnArrival = saveData.playerData.playerPosition.weather == WeatherType.Snow;
        }

        private void QueueExteriorPrefill(PlayerEnterExit.TransitionEventArgs args)
        {
            QueueArrivalPrefill();
        }

        private void QueueArrivalPrefill()
        {
            prefillOnArrival = true;
            terrains = null;
        }

        private void LateUpdate()
        {
            var game = GameManager.Instance;
            var manager = game && game.IsReady ? game.WeatherManager : null;
            var weather = manager ? manager.PlayerWeather : null;
            var currentRoot = weather && weather == gateOwner && weather.SnowParticles == weatherGate
                ? snowRoot : weather ? weather.SnowParticles : null;
            if (currentRoot != snowRoot)
            {
                RestoreSnow();
                snowRoot = currentRoot;
                var snow = snowRoot ? snowRoot.GetComponent<ParticleSystem>() : null;
                if (snow)
                {
                    ConfigureSnow(snow);
                    if (emissionChanged)
                    {
                        gateOwner = weather;
                        weatherGate = new GameObject("Patched Snow Weather Gate");
                        weatherGate.transform.SetParent(transform, false);
                        weatherGate.SetActive(snowRoot.activeSelf);
                        weather.SnowParticles = weatherGate;
                        BindTransparentWindows();

                        Transform snowTransform = snowRoot.transform;
                        originalSnowParent = snowTransform.parent;
                        originalSnowLocalPosition = snowTransform.localPosition;
                        originalSnowLocalRotation = snowTransform.localRotation;
                        originalSnowLocalScale = snowTransform.localScale;
                        snowTransform.SetParent(transform, true);
                    }
                }
            }

            var player = weather ? game.PlayerEnterExit : null;
            var saves = SaveLoadManager.Instance;
            bool loading = saves && saves.LoadInProgress;
            bool inside = player && player.IsPlayerInside;
            bool outdoors = player && !inside && !loading;
            bool windowSnow = inside && !loading && player.IsPlayerInsideBuilding &&
                weather.WeatherType == WeatherType.Snow && HasWindowSnowShield();
            if (inside && !windowSnow)
                prefillOnArrival = false;

            bool emit = weatherGate && snowRoot && adjustedSystem &&
                ((outdoors && weatherGate.activeSelf) || windowSnow);
            var world = outdoors || windowSnow ? game.StreamingWorld : null;
            bool arrivalReady = world && !world.IsInit && game.IsPlayingGame();
            if (prefillOnArrival && arrivalReady && weather.WeatherType != WeatherType.Snow)
                prefillOnArrival = false;

            bool playing = emit && game.IsPlayingGame();
            if (weatherGate && snowRoot && adjustedSystem && snowRoot.activeSelf != emit)
            {
                if (!emit)
                    adjustedSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                snowRoot.SetActive(emit);
            }

            if (playing && !adjustedSystem.isPlaying)
                adjustedSystem.Play(false);

            if (!emit)
            {
                wideBudget = nearbyBudget = snowStartupTime = 0f;
                terrains = null;
            }

            if (!playing || (prefillOnArrival && !arrivalReady))
                return;

            if (terrains == null || Time.unscaledTime >= nextTerrainRefresh)
            {
                terrains = Terrain.activeTerrains;
                nextTerrainRefresh = Time.unscaledTime + 0.5f;
            }

            UpdateSpawnAnchor(player.transform.position);
            if (prefillOnArrival && terrains.Length > 0)
            {
                prefillOnArrival = false;
                adjustedSystem.Clear(true);
                wideBudget = nearbyBudget = 0f;
                snowStartupTime = 2f;
                EmitSnow(ref wideBudget, ref wideSpawnIndex, WideEmissionRate * 12f, CoverageWidth, false, true);
                EmitSnow(ref nearbyBudget, ref nearbySpawnIndex, NearbyEmissionRate * 9f, NearbyWidth, true, true);
            }

            float emissionStep = Mathf.Min(Time.deltaTime, 1f / 30f);
            snowStartupTime = Mathf.Min(snowStartupTime + emissionStep, 2f);
            float spawnStep = emissionStep * Mathf.Lerp(0.2f, 1f, snowStartupTime * 0.5f);
            EmitSnow(ref wideBudget, ref wideSpawnIndex, WideEmissionRate * spawnStep, CoverageWidth, false);
            var controller = game.PlayerController;
            Vector3 velocity = controller ? controller.velocity : Vector3.zero;
            velocity.y = 0f;
            bool movingFast = velocity.sqrMagnitude >= FastTravelSpeed * FastTravelSpeed;
            EmitSnow(ref nearbyBudget, ref nearbySpawnIndex, NearbyEmissionRate * spawnStep, NearbyWidth,
                true, false, movingFast);
        }

        private void BindTransparentWindows()
        {
            if (!checkedTransparentWindows && ModManager.Instance != null)
            {
                checkedTransparentWindows = true;
                transparentWindows = ModManager.Instance.GetModFromGUID(TransparentWindowsGuid);
                if (transparentWindows != null && transparentWindows.Enabled)
                {
                    var type = transparentWindows.GetCompiledType("TransparentWindowsModMod.TransparentWindowsMod");
                    if (type != null)
                    {
                        const BindingFlags fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                        windowInstanceProperty = type.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
                        windowSnowField = type.GetField("SnowParticles", fields);
                        windowClipField = type.GetField("ClipBox", fields);
                    }
                }
            }

            if (windowInstanceProperty == null || windowSnowField == null || windowClipField == null)
                return;

            var instance = windowInstanceProperty.GetValue(null, null) as Object;
            if (!instance || !snowRoot)
                return;

            if ((windowSnowField.GetValue(instance) as GameObject) != snowRoot)
                windowSnowField.SetValue(instance, snowRoot);
            boundWindowInstance = instance;
        }

        private bool HasWindowSnowShield()
        {
            if (!adjustedSystem || !weatherGate)
                return false;

            if (!boundWindowInstance)
                BindTransparentWindows();

            if (!boundWindowInstance || transparentWindows == null || !transparentWindows.Enabled)
                return false;

            var clip = windowClipField.GetValue(boundWindowInstance) as GameObject;
            if (!clip || !clip.activeInHierarchy)
                return false;

            var trigger = adjustedSystem.trigger;
            var shield = trigger.enabled ? trigger.GetCollider(0) : null;
            return shield && shield.gameObject == clip &&
                trigger.inside == ParticleSystemOverlapAction.Kill &&
                trigger.enter == ParticleSystemOverlapAction.Kill;
        }

        private void UpdateSpawnAnchor(Vector3 emitterPosition)
        {
            Vector3 relative = (emitterPosition - transform.position) / SpawnCellSize;
            float cellX = Mathf.Floor(relative.x);
            float cellZ = Mathf.Floor(relative.z);
            spawnAnchor = transform.position + new Vector3(cellX * SpawnCellSize, 0f, cellZ * SpawnCellSize);
            spawnBlend = new Vector2(relative.x - cellX, relative.z - cellZ);
        }

        private void ConfigureSnow(ParticleSystem snow)
        {
            adjustedSystem = snow;
            var main = snow.main;
            originalSimulationSpace = main.simulationSpace;
            originalCustomSpace = main.customSimulationSpace;
            originalCullingMode = main.cullingMode;
            snow.Clear(false);
            main.customSimulationSpace = transform;
            main.simulationSpace = ParticleSystemSimulationSpace.Custom;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;

            originalLifetime = main.startLifetime;
            lifetimeChanged = originalLifetime.mode == ParticleSystemCurveMode.Constant &&
                originalLifetime.constant < DownhillLifetime;
            if (lifetimeChanged)
                main.startLifetime = DownhillLifetime;

            var shape = snow.shape;
            shapeChanged = shape.enabled && shape.shapeType == ParticleSystemShapeType.Box;
            if (shapeChanged)
            {
                originalShapeScale = shape.scale;
                expandedShapeScale = new Vector3(
                    Mathf.Max(originalShapeScale.x, CoverageWidth),
                    originalShapeScale.y,
                    Mathf.Max(originalShapeScale.z, CoverageWidth));
                shape.scale = expandedShapeScale;
            }

            snowRenderer = snow.GetComponent<ParticleSystemRenderer>();
            if (snowRenderer)
            {
                originalMinimumSize = snowRenderer.minParticleSize;
                snowRenderer.minParticleSize = Mathf.Max(originalMinimumSize,
                    Mathf.Min(MinimumScreenSize, snowRenderer.maxParticleSize));
            }

            var emission = snow.emission;
            originalEmissionRate = emission.rateOverTime;
            originalParticleLimit = main.maxParticles;
            emissionChanged = shapeChanged && emission.enabled &&
                originalEmissionRate.mode == ParticleSystemCurveMode.Constant &&
                originalEmissionRate.constant > 0f &&
                originalEmissionRate.constant <= WideEmissionRate;
            if (emissionChanged)
            {
                emission.rateOverTime = 0f;
                // Stock snow fades before expiry. Keep terrain-aware flakes visible until impact.
                var lifetimeColor = snow.colorOverLifetime;
                originalLifetimeColorEnabled = lifetimeColor.enabled;
                lifetimeColor.enabled = false;
                main.maxParticles = Mathf.Max(originalParticleLimit, WideParticleLimit);
            }

            Debug.Log("[Patched Snow] Downhill lifetime and distant snow coverage applied. Terrain-aware emission: " + emissionChanged);
        }

        private void EmitSnow(ref float budget, ref int spawnIndex, float flakesThisFrame, float width, bool nearby, bool prefill = false, bool movingFast = false)
        {
            budget += flakesThisFrame;
            int count = (int)budget;
            budget -= count;

            float radius = width * 0.5f;
            const int sectors = 32;
            const int bands = 4;
            const int cellCount = sectors * bands;

            for (int i = 0; i < count; i++)
            {
                // Blend emission between four fixed grid anchors without restarting any particles.
                float x = Random.value < spawnBlend.x ? SpawnCellSize : 0f;
                float z = Random.value < spawnBlend.y ? SpawnCellSize : 0f;
                // Cycle through equal-area sectors and bands, with jitter inside each.
                int cell = spawnIndex * 37 % cellCount;
                bool nearGroundFlake = nearby && movingFast && spawnIndex % 3 != 0;
                bool lowNearbyFlake = nearby && spawnIndex % 3 == 0;
                spawnIndex = (spawnIndex + 1) % (cellCount * 3);
                float angle = (cell % sectors + Random.value) * (2f * Mathf.PI / sectors);
                float distance = radius * Mathf.Sqrt((cell / sectors + Random.value) / bands);
                Vector3 center = spawnAnchor + new Vector3(x, 0f, z);
                Vector3 direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector3 position = center + direction * distance;
                float height = nearGroundFlake
                    ? Random.Range(2f, 8f)
                    : lowNearbyFlake
                        ? Random.Range(12f, 35f)
                        : Random.Range(nearby ? MinimumSpawnHeight : 50f, MaximumSpawnHeight);
                float remainingFall = prefill ? Random.Range(0.02f, 1f) : 1f;
                float fallHeight = height * remainingFall;
                if (!TryPlaceAboveTerrain(ref position, fallHeight))
                {
                    // Keep the direction represented if only the far terrain is unloaded.
                    if (nearby)
                        continue;

                    position = center + direction * (distance * 0.55f);
                    if (!TryPlaceAboveTerrain(ref position, fallHeight))
                        continue;
                }

                // Emit into the stock system so flakes retain its material, motion and collisions.
                var flake = new ParticleSystem.EmitParams();
                flake.position = transform.InverseTransformPoint(position);
                // Allow extra descent time beyond the previous 22-unit spawn height.
                flake.startLifetime = DownhillLifetime + Mathf.Max(0f, fallHeight - 22f) / 5f;
                if (prefill || nearGroundFlake)
                    flake.velocity = Vector3.down * 6f;
                adjustedSystem.Emit(flake, 1);
            }
        }

        private bool TryPlaceAboveTerrain(ref Vector3 position, float height)
        {
            foreach (Terrain terrain in terrains)
            {
                if (!terrain || !terrain.isActiveAndEnabled || !terrain.terrainData)
                    continue;

                Vector3 origin = terrain.GetPosition();
                Vector3 size = terrain.terrainData.size;
                if (position.x < origin.x || position.x > origin.x + size.x ||
                    position.z < origin.z || position.z > origin.z + size.z)
                    continue;

                position.y = origin.y + terrain.SampleHeight(position) + height;
                return true;
            }

            return false;
        }

        private void ShiftFlakes(Vector3 offset)
        {
            transform.position += offset;
        }

        private void OnDisable()
        {
            if (live == this)
                live = null;
            FloatingOrigin.OnPositionUpdate -= ShiftFlakes;
            SaveLoadManager.OnLoad -= QueueSnowPrefill;
            PlayerEnterExit.OnTransitionExterior -= QueueExteriorPrefill;
            PlayerEnterExit.OnTransitionDungeonExterior -= QueueExteriorPrefill;
            DaggerfallTravelPopUp.OnPostFastTravel -= QueueArrivalPrefill;
            prefillOnArrival = false;
            RestoreSnow();
            snowRoot = null;
        }

        private void RestoreSnow()
        {
            if (weatherGate)
            {
                bool restoreWeatherReference = gateOwner && gateOwner.SnowParticles == weatherGate;
                if (restoreWeatherReference)
                    gateOwner.SnowParticles = snowRoot;

                if (snowRoot)
                {
                    if (originalSnowParent)
                    {
                        Transform snowTransform = snowRoot.transform;
                        snowTransform.SetParent(originalSnowParent, false);
                        snowTransform.localPosition = originalSnowLocalPosition;
                        snowTransform.localRotation = originalSnowLocalRotation;
                        snowTransform.localScale = originalSnowLocalScale;
                        snowRoot.SetActive(restoreWeatherReference && weatherGate.activeSelf);
                    }
                    else
                    {
                        snowRoot.SetActive(false);
                        Destroy(snowRoot);
                    }
                }

                originalSnowParent = null;
                Destroy(weatherGate);
                weatherGate = null;
                gateOwner = null;
            }

            if (!adjustedSystem)
                return;

            var main = adjustedSystem.main;
            var lifetime = main.startLifetime;
            if (lifetimeChanged && lifetime.mode == ParticleSystemCurveMode.Constant &&
                lifetime.constant == DownhillLifetime)
                main.startLifetime = originalLifetime;

            var shape = adjustedSystem.shape;
            if (shapeChanged && shape.scale == expandedShapeScale)
                shape.scale = originalShapeScale;

            if (snowRenderer && originalMinimumSize < MinimumScreenSize &&
                snowRenderer.minParticleSize == Mathf.Min(MinimumScreenSize, snowRenderer.maxParticleSize))
                snowRenderer.minParticleSize = originalMinimumSize;

            if (emissionChanged)
            {
                var lifetimeColor = adjustedSystem.colorOverLifetime;
                if (!lifetimeColor.enabled)
                    lifetimeColor.enabled = originalLifetimeColorEnabled;

                var emission = adjustedSystem.emission;
                var rate = emission.rateOverTime;
                if (rate.mode == ParticleSystemCurveMode.Constant && rate.constant == 0f)
                    emission.rateOverTime = originalEmissionRate;
                if (originalParticleLimit < WideParticleLimit && main.maxParticles == WideParticleLimit)
                    main.maxParticles = originalParticleLimit;
            }

            if (main.simulationSpace == ParticleSystemSimulationSpace.Custom &&
                main.customSimulationSpace == transform)
            {
                adjustedSystem.Clear(false);
                main.simulationSpace = originalSimulationSpace;
                main.customSimulationSpace = originalCustomSpace;
            }

            if (main.cullingMode == ParticleSystemCullingMode.AlwaysSimulate)
                main.cullingMode = originalCullingMode;

            adjustedSystem = null;
        }
    }
}
