using System;
using System.Collections;
using System.Collections.Generic;
using RidersMobile.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RidersMobile.World
{
    [Serializable]
    public class WorldChunkDescriptor
    {
        public string sceneName;
        public int chunkIndex;
        public Vector3 boundsCenter;
        public float loadRadius = 310f;
        public float unloadRadius = 410f;
    }

    [Serializable]
    public class MapWorldDefinition
    {
        public MapId mapId;
        public string displayName;
        public Vector3 peakSpawnPosition;
        public Vector3 peakSpawnEuler;
        public Color skyBackgroundColor = new Color(0.56f, 0.74f, 0.94f, 1f);
        public Material skyboxMaterial;
        public Color fogColor = new Color(0.76f, 0.86f, 0.96f, 1f);
        public float fogStartDistance = 160f;
        public float fogEndDistance = 640f;
        public float fogDensity = 0.0019f;
        public Vector3 sunEulerAngles = new Vector3(40f, -32f, 0f);
        public Color sunLightColor = new Color(1.0f, 0.96f, 0.90f, 1f);
        public float sunIntensity = 1.45f;
        public Color ambientLightColor = new Color(0.55f, 0.64f, 0.78f, 1f);
        public List<WorldChunkDescriptor> chunks = new List<WorldChunkDescriptor>();
    }

    public class WorldStreamer : MonoBehaviour
    {
        public static WorldStreamer Instance { get; private set; }

        [Header("Scene References")]
        [SerializeField] private Transform playerTransform;
        [SerializeField] private Rigidbody playerRb;
        [SerializeField] private GearSwitcher gearSwitcher;
        [SerializeField] private TrickSystem trickSystem;
        [SerializeField] private Light directionalSun;
        [SerializeField] private Camera mainCamera;

        [Header("Streaming Settings")]
        [SerializeField] private float checkInterval = 0.20f;
        [SerializeField] private float velocityLookAheadSeconds = 1.25f;
        [SerializeField] private float unusedAssetsCooldown = 10f;
        [SerializeField] private List<MapWorldDefinition> maps = new List<MapWorldDefinition>();

        public MapId ActiveMapId { get; private set; }
        public string ActiveMapDisplayName => activeMap != null ? activeMap.displayName : "ALPINE PEAKS";
        public int LoadedChunkCount => loadedScenes.Count;
        public int TotalChunkCount => activeMap != null && activeMap.chunks != null ? activeMap.chunks.Count : 0;
        public bool IsInitialLoadComplete { get; private set; }

        public event Action<MapId> OnMapInitialized;
        public event Action<int, int> OnChunkCountChanged;

        private MapWorldDefinition activeMap;
        private readonly HashSet<string> loadedScenes = new HashSet<string>();
        private readonly HashSet<string> loadingScenes = new HashSet<string>();
        private readonly HashSet<string> unloadingScenes = new HashSet<string>();

        private float nextCheckTime;
        private float lastUnusedCleanupTime = -999f;
        private bool pendingUnusedCleanup;
        private Coroutine teleportRoutine;

        public void Configure(
            Transform player,
            Rigidbody rb,
            GearSwitcher switcher,
            TrickSystem tricks,
            Light sun,
            Camera cam,
            List<MapWorldDefinition> mapDefinitions)
        {
            playerTransform = player;
            playerRb = rb;
            gearSwitcher = switcher;
            trickSystem = tricks;
            directionalSun = sun;
            mainCamera = cam;
            maps = mapDefinitions ?? new List<MapWorldDefinition>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;

            if (gearSwitcher == null) gearSwitcher = FindFirstObjectByType<GearSwitcher>();
            if (trickSystem == null) trickSystem = FindFirstObjectByType<TrickSystem>();
            if (playerTransform == null && gearSwitcher != null) playerTransform = gearSwitcher.transform;
            if (playerRb == null && playerTransform != null) playerRb = playerTransform.GetComponent<Rigidbody>();
            if (mainCamera == null) mainCamera = Camera.main;
        }

        private void Start()
        {
            MapId chosenMap = GameSessionConfig.SelectedMap;
            InitializeMap(chosenMap);
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void InitializeMap(MapId mapId)
        {
            activeMap = FindMapDefinition(mapId);
            if (activeMap == null && maps.Count > 0)
            {
                activeMap = maps[0];
            }

            if (activeMap == null)
            {
                Debug.LogError("[WorldStreamer] No MapWorldDefinition configured!");
                return;
            }

            ActiveMapId = activeMap.mapId;
            ApplyMapAtmosphere(activeMap);

            if (gearSwitcher != null)
            {
                gearSwitcher.SetGearImmediate(GameSessionConfig.SelectedStartingGear);
            }

            IsInitialLoadComplete = false;
            OnMapInitialized?.Invoke(ActiveMapId);
            TeleportPlayerToPeak();
        }

        private MapWorldDefinition FindMapDefinition(MapId mapId)
        {
            for (int i = 0; i < maps.Count; i++)
            {
                if (maps[i] != null && maps[i].mapId == mapId)
                {
                    return maps[i];
                }
            }
            return null;
        }

        private void ApplyMapAtmosphere(MapWorldDefinition map)
        {
            if (map.skyboxMaterial != null)
            {
                RenderSettings.skybox = map.skyboxMaterial;
            }

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = map.fogColor;
            RenderSettings.fogDensity = map.fogDensity > 0.0001f ? map.fogDensity : 0.0019f;

            if (directionalSun != null)
            {
                directionalSun.transform.rotation = Quaternion.Euler(map.sunEulerAngles);
                directionalSun.color = map.sunLightColor;
                directionalSun.intensity = map.sunIntensity;
                RenderSettings.sun = directionalSun;
            }

            if (mainCamera != null)
            {
                mainCamera.clearFlags = map.skyboxMaterial != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
                mainCamera.backgroundColor = map.skyBackgroundColor;
            }

            if (map.skyboxMaterial != null)
            {
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox;
                RenderSettings.ambientIntensity = 1.0f;
                RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Skybox;
                RenderSettings.defaultReflectionResolution = 128;
                RenderSettings.reflectionIntensity = 1.0f;
                DynamicGI.UpdateEnvironment();
                ReflectionProbe probe = FindFirstObjectByType<ReflectionProbe>();
                if (probe != null) probe.RenderProbe();
            }
            else
            {
                RenderSettings.ambientLight = map.ambientLightColor;
            }
        }

        public void TeleportPlayerToPeak()
        {
            if (activeMap == null)
            {
                return;
            }

            Quaternion peakRot = Quaternion.Euler(activeMap.peakSpawnEuler);
            if (teleportRoutine != null)
            {
                StopCoroutine(teleportRoutine);
            }

            teleportRoutine = StartCoroutine(TeleportPlayerToPoseRoutine(
                activeMap.peakSpawnPosition,
                peakRot,
                isSummitReset: true));
        }

        private IEnumerator TeleportPlayerToPoseRoutine(Vector3 targetPos, Quaternion targetRot, bool isSummitReset)
        {
            if (playerRb != null)
            {
                playerRb.linearVelocity = Vector3.zero;
                playerRb.angularVelocity = Vector3.zero;
                playerRb.isKinematic = true;
                playerRb.position = targetPos;
                playerRb.rotation = targetRot;
            }

            if (playerTransform != null)
            {
                playerTransform.SetPositionAndRotation(targetPos, targetRot);
            }

            if (trickSystem != null)
            {
                if (isSummitReset)
                {
                    trickSystem.SetSummitPose(targetPos, targetRot, respawnNow: false);
                }
                else
                {
                    trickSystem.SetSafeCheckpoint(targetPos, targetRot);
                }
            }

            // Ensure closest chunk and all chunks within loadRadius of targetPos are loaded before releasing physics
            WorldChunkDescriptor primaryChunk = FindClosestChunk(targetPos);
            if (primaryChunk != null)
            {
                RequestChunkLoad(primaryChunk.sceneName);
            }

            EvaluateChunksAround(targetPos);

            // Wait for the primary chunk scene to finish additive loading
            if (primaryChunk != null)
            {
                float timeout = 12f;
                float elapsed = 0f;
                while (!loadedScenes.Contains(primaryChunk.sceneName) && elapsed < timeout)
                {
                    elapsed += Time.unscaledDeltaTime;
                    yield return null;
                }
            }

            // Wait a fixed physics tick so PhysX registers all newly streamed colliders
            yield return new WaitForFixedUpdate();

            if (playerRb != null)
            {
                playerRb.position = targetPos;
                playerRb.rotation = targetRot;
                playerRb.isKinematic = false;
                playerRb.angularVelocity = Vector3.zero;
                playerRb.linearVelocity = (targetRot * Vector3.forward) * 4.5f;
            }

            if (playerTransform != null)
            {
                playerTransform.SetPositionAndRotation(targetPos, targetRot);
            }

            IsInitialLoadComplete = true;
            teleportRoutine = null;
        }

        private void Update()
        {
            if (activeMap == null || playerTransform == null || !IsInitialLoadComplete)
            {
                return;
            }

            if (Time.unscaledTime >= nextCheckTime)
            {
                nextCheckTime = Time.unscaledTime + checkInterval;
                Vector3 velocity = playerRb != null ? playerRb.linearVelocity : Vector3.zero;
                Vector3 focusPos = playerTransform.position + velocity * velocityLookAheadSeconds;
                EvaluateChunksAround(focusPos);
            }

            if (pendingUnusedCleanup &&
                unloadingScenes.Count == 0 &&
                Time.unscaledTime - lastUnusedCleanupTime >= unusedAssetsCooldown)
            {
                pendingUnusedCleanup = false;
                lastUnusedCleanupTime = Time.unscaledTime;
                Resources.UnloadUnusedAssets();
            }
        }

        private void EvaluateChunksAround(Vector3 focusPos)
        {
            if (activeMap == null || activeMap.chunks == null || activeMap.chunks.Count == 0)
            {
                return;
            }

            WorldChunkDescriptor closest = FindClosestChunk(focusPos);

            for (int i = 0; i < activeMap.chunks.Count; i++)
            {
                WorldChunkDescriptor chunk = activeMap.chunks[i];
                if (chunk == null || string.IsNullOrEmpty(chunk.sceneName))
                {
                    continue;
                }

                float dist = Vector3.Distance(focusPos, chunk.boundsCenter);
                bool shouldKeepClosest = closest != null && chunk.sceneName == closest.sceneName;

                if (shouldKeepClosest || dist <= chunk.loadRadius)
                {
                    RequestChunkLoad(chunk.sceneName);
                }
                else if (dist > chunk.unloadRadius)
                {
                    RequestChunkUnload(chunk.sceneName);
                }
            }
        }

        private WorldChunkDescriptor FindClosestChunk(Vector3 position)
        {
            if (activeMap == null || activeMap.chunks == null || activeMap.chunks.Count == 0)
            {
                return null;
            }

            WorldChunkDescriptor best = null;
            float bestDistSqr = float.MaxValue;

            for (int i = 0; i < activeMap.chunks.Count; i++)
            {
                WorldChunkDescriptor chunk = activeMap.chunks[i];
                if (chunk == null || string.IsNullOrEmpty(chunk.sceneName))
                {
                    continue;
                }

                float distSqr = (position - chunk.boundsCenter).sqrMagnitude;
                if (distSqr < bestDistSqr)
                {
                    bestDistSqr = distSqr;
                    best = chunk;
                }
            }

            return best;
        }

        private void RequestChunkLoad(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName) ||
                loadedScenes.Contains(sceneName) ||
                loadingScenes.Contains(sceneName) ||
                unloadingScenes.Contains(sceneName))
            {
                return;
            }

            Scene existing = SceneManager.GetSceneByName(sceneName);
            if (existing.IsValid() && existing.isLoaded)
            {
                loadedScenes.Add(sceneName);
                OnChunkCountChanged?.Invoke(loadedScenes.Count, TotalChunkCount);
                return;
            }

            StartCoroutine(LoadChunkRoutine(sceneName));
        }

        private IEnumerator LoadChunkRoutine(string sceneName)
        {
            loadingScenes.Add(sceneName);
            AsyncOperation op = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
            if (op == null)
            {
                loadingScenes.Remove(sceneName);
                Debug.LogWarning($"[WorldStreamer] Could not load chunk scene '{sceneName}'. Ensure it is in Build Settings.");
                yield break;
            }

            while (!op.isDone)
            {
                yield return null;
            }

            loadingScenes.Remove(sceneName);
            loadedScenes.Add(sceneName);
            OnChunkCountChanged?.Invoke(loadedScenes.Count, TotalChunkCount);
        }

        private void RequestChunkUnload(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName) ||
                !loadedScenes.Contains(sceneName) ||
                unloadingScenes.Contains(sceneName) ||
                loadingScenes.Contains(sceneName))
            {
                return;
            }

            StartCoroutine(UnloadChunkRoutine(sceneName));
        }

        private IEnumerator UnloadChunkRoutine(string sceneName)
        {
            unloadingScenes.Add(sceneName);
            loadedScenes.Remove(sceneName);
            OnChunkCountChanged?.Invoke(loadedScenes.Count, TotalChunkCount);

            Scene scene = SceneManager.GetSceneByName(sceneName);
            if (scene.IsValid() && scene.isLoaded)
            {
                AsyncOperation op = SceneManager.UnloadSceneAsync(scene);
                if (op != null)
                {
                    while (!op.isDone)
                    {
                        yield return null;
                    }
                }
            }

            unloadingScenes.Remove(sceneName);
            pendingUnusedCleanup = true;
        }
    }
}
