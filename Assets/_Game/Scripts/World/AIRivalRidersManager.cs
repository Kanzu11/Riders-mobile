using RidersMobile.Audio;
using RidersMobile.Player;
using RidersMobile.Rendering;
using UnityEngine;

namespace RidersMobile.World
{
    /// <summary>
    /// Spawns a lightweight pool of 6 autonomous AI freeriders carving down nearby
    /// mountain ridges, launching off cliff lips on ballistic arcs, and rocking distinct
    /// pro team jersey tints — zero PhysX Rigidbody/Collider overhead for rock-solid
    /// 60 FPS on mobile! Supports Free-Roam ambient riding AND competitive Mass Rush mode.
    /// </summary>
    public class AIRivalRidersManager : MonoBehaviour
    {
        public static AIRivalRidersManager Instance { get; private set; }

        private const int MaxRivals = 6;
        private const float FinishLineZ = 706f;

        [Header("References")]
        [SerializeField] private Transform playerTransform;
        [SerializeField] private WorldStreamer worldStreamer;

        [Header("Visual Prefabs")]
        [SerializeField] private GameObject motoPrefab;
        [SerializeField] private GameObject bikePrefab;
        [SerializeField] private GameObject atvPrefab;
        [SerializeField] private GameObject hoverPrefab;
        [SerializeField] private GameObject riderPrefab;
        [SerializeField] private GameObject[] rivalCharacterPrefabs;
        [SerializeField] private RuntimeAnimatorController riderController;
        [SerializeField] private Material riderMaterial;

        public void SetRivalCharacterPrefabs(GameObject[] prefabs) => rivalCharacterPrefabs = prefabs;

        private sealed class RivalAgent
        {
            public GameObject root;
            public GearType gear;
            public Vector3 pos;
            public float yawDeg;
            public float speed;
            public float velY;
            public bool airborne;
            public float weaveFreq;
            public float weavePhase;
            public float weaveAmp;
            public float raceLaneOffset;
            public bool finishedRace;
        }

        private readonly RivalAgent[] agents = new RivalAgent[MaxRivals];
        private MapId activeBiome = MapId.AlpinePeaks;
        private bool spawned;
        private bool subscribed;
        private CheckpointSystem subscribedCheckpoint;

        public int ActiveRivalCount => spawned ? MaxRivals : 0;

        public bool TryGetRivalPosition(int index, out Vector3 pos)
        {
            if (spawned && index >= 0 && index < agents.Length && agents[index] != null && agents[index].root != null && agents[index].root.activeSelf)
            {
                pos = agents[index].pos;
                return true;
            }
            pos = Vector3.zero;
            return false;
        }

        /// <summary>Returns 1..7 live race standing against the 6 AI riders (based on downhill Z progress).</summary>
        public int GetPlayerRaceRank()
        {
            if (!spawned || playerTransform == null) return 1;
            float playerZ = playerTransform.position.z;
            int rank = 1;
            for (int i = 0; i < agents.Length; i++)
            {
                RivalAgent a = agents[i];
                if (a != null && a.root != null && a.root.activeSelf && a.pos.z > playerZ)
                {
                    rank++;
                }
            }
            return Mathf.Clamp(rank, 1, MaxRivals + 1);
        }

        private static readonly Color[] TeamTints =
        {
            new Color(1.00f, 0.25f, 0.20f),
            new Color(0.22f, 0.92f, 0.36f),
            new Color(0.14f, 0.86f, 1.00f),
            new Color(1.00f, 0.78f, 0.16f),
            new Color(0.72f, 0.34f, 1.00f),
            new Color(0.95f, 0.97f, 1.00f)
        };

        public void Configure(
            Transform player, WorldStreamer streamer,
            GameObject moto, GameObject bike, GameObject atv, GameObject hover,
            GameObject rider, RuntimeAnimatorController ctrl, Material rMat)
        {
            playerTransform = player;
            worldStreamer = streamer;
            motoPrefab = moto;
            bikePrefab = bike;
            atvPrefab = atv;
            hoverPrefab = hover;
            riderPrefab = rider;
            riderController = ctrl;
            riderMaterial = rMat;
        }

        private void Awake()
        {
            Instance = this;
            if (worldStreamer == null) worldStreamer = FindFirstObjectByType<WorldStreamer>();
            if (playerTransform == null)
            {
                GearSwitcher gs = FindFirstObjectByType<GearSwitcher>();
                if (gs != null) playerTransform = gs.transform;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void OnEnable()
        {
            if (worldStreamer != null && !subscribed)
            {
                worldStreamer.OnMapInitialized += HandleMapChanged;
                subscribed = true;
            }
            TrySubscribeCheckpoint();
        }

        private void Start()
        {
            if (worldStreamer != null) activeBiome = worldStreamer.ActiveMapId;
            TrySubscribeCheckpoint();
            SpawnPool();
        }

        private void OnDisable()
        {
            if (worldStreamer != null && subscribed)
            {
                worldStreamer.OnMapInitialized -= HandleMapChanged;
                subscribed = false;
            }
            if (subscribedCheckpoint != null)
            {
                subscribedCheckpoint.OnRunResetToPeak -= HandleResetToPeak;
                subscribedCheckpoint = null;
            }
        }

        private void TrySubscribeCheckpoint()
        {
            if (subscribedCheckpoint != null) return;
            if (CheckpointSystem.Instance != null)
            {
                subscribedCheckpoint = CheckpointSystem.Instance;
                subscribedCheckpoint.OnRunResetToPeak += HandleResetToPeak;
            }
        }

        private void HandleResetToPeak()
        {
            if (!spawned) return;
            if (GameSessionConfig.SelectedMode == GameMode.MassRush)
            {
                LineUpForMassRushStart();
            }
            else if (playerTransform != null)
            {
                for (int i = 0; i < agents.Length; i++) RepositionAhead(agents[i], i);
            }
        }

        private void HandleMapChanged(MapId newMap)
        {
            activeBiome = newMap;
            if (!spawned) return;
            if (GameSessionConfig.SelectedMode == GameMode.MassRush)
            {
                LineUpForMassRushStart();
            }
            else if (playerTransform != null)
            {
                for (int i = 0; i < agents.Length; i++) RepositionAhead(agents[i], i);
            }
        }

        private void SpawnPool()
        {
            if (spawned) return;
            GearType[] lineup = { GearType.DirtMoto, GearType.MountainBike, GearType.Hoverboard, GearType.TrailATV, GearType.DirtMoto, GearType.MountainBike };

            for (int i = 0; i < MaxRivals; i++)
            {
                GearType g = lineup[i % lineup.Length];
                GameObject vPrefab = g == GearType.DirtMoto ? motoPrefab
                                   : g == GearType.TrailATV ? atvPrefab
                                   : g == GearType.Hoverboard ? hoverPrefab : bikePrefab;
                if (vPrefab == null) continue;

                GameObject root = new GameObject($"AI_Rival_{i}_{g}");
                root.transform.SetParent(transform, false);

                GameObject veh = Instantiate(vPrefab, root.transform);
                veh.name = "Vehicle";
                veh.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                foreach (Collider c in veh.GetComponentsInChildren<Collider>(true)) Destroy(c);

                Transform riderTf = null;
                Animator rAnim = null;
                GameObject chosenRiderPf = (rivalCharacterPrefabs != null && rivalCharacterPrefabs.Length > 0 && rivalCharacterPrefabs[i % rivalCharacterPrefabs.Length] != null)
                    ? rivalCharacterPrefabs[i % rivalCharacterPrefabs.Length]
                    : riderPrefab;
                bool isMixamo = chosenRiderPf != null && chosenRiderPf != riderPrefab;
                if (chosenRiderPf != null)
                {
                    GameObject r = Instantiate(chosenRiderPf, root.transform);
                    r.name = isMixamo ? "ActiveMixamoRider" : "rider_character";
                    r.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                    foreach (Collider c in r.GetComponentsInChildren<Collider>(true)) Destroy(c);

                    MaterialPropertyBlock mpb = new MaterialPropertyBlock();
                    mpb.SetColor("_BaseColor", TeamTints[i % TeamTints.Length]);
                    foreach (Renderer ren in r.GetComponentsInChildren<Renderer>(true))
                    {
                        if (!isMixamo && riderMaterial != null) ren.sharedMaterial = riderMaterial;
                        ren.SetPropertyBlock(mpb);
                    }
                    riderTf = r.transform;
                    rAnim = r.GetComponentInChildren<Animator>(true);
                    if (rAnim != null)
                    {
                        if (!isMixamo && riderController != null)
                        {
                            rAnim.runtimeAnimatorController = riderController;
                            rAnim.applyRootMotion = false;
                            rAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                        }
                        else if (isMixamo)
                        {
                            rAnim.enabled = false;
                            rAnim = null;
                        }
                    }
                }

                RiderAnimationDriver driver = root.AddComponent<RiderAnimationDriver>();
                driver.Configure(rAnim, riderTf,
                    g == GearType.MountainBike ? veh.transform : null,
                    g == GearType.Hoverboard ? veh.transform : null,
                    demoMode: true, showroomGear: g, showroomSpeed: 12f);
                if (g == GearType.DirtMoto) driver.SetExtraVehicleRoots(veh.transform, null);
                else if (g == GearType.TrailATV) driver.SetExtraVehicleRoots(null, veh.transform);

                // Attach 3D Doppler spatial pass-by audio on the first 3 rivals
                if (i < 3)
                {
                    AudioSource dopplerSrc = root.AddComponent<AudioSource>();
                    WorldSpatialAudioEmitter emitter = root.AddComponent<WorldSpatialAudioEmitter>();
                    emitter.Configure(SpatialEmitterKind.RivalDoppler, volume: 0.34f, maxDist: 44f, doppler: 1.8f, pitch: 0.92f + i * 0.12f);
                    dopplerSrc.enabled = true;
                }

                float[] lanes = { -9.5f, -5.8f, -2.4f, 2.4f, 5.8f, 9.5f };
                agents[i] = new RivalAgent
                {
                    root = root,
                    gear = g,
                    speed = 15.2f + (i % 4) * 1.9f,
                    weaveFreq = 0.38f + (i % 3) * 0.14f,
                    weavePhase = i * 1.4f,
                    weaveAmp = 14f + (i % 3) * 6f,
                    raceLaneOffset = lanes[i % lanes.Length]
                };
                if (GameSessionConfig.SelectedMode == GameMode.MassRush)
                {
                    LineUpSingleForMassRush(agents[i], i);
                }
                else
                {
                    RepositionAhead(agents[i], i);
                }
            }
            spawned = true;
        }

        public void LineUpForMassRushStart()
        {
            for (int i = 0; i < agents.Length; i++)
            {
                if (agents[i] != null) LineUpSingleForMassRush(agents[i], i);
            }
        }

        private void LineUpSingleForMassRush(RivalAgent a, int index)
        {
            if (a == null) return;
            float z = -4.0f + (index / 2) * 3.5f;
            float cx = ProceduralBiomeTerrain.EvaluateCorridorCenterX(activeBiome, z);
            float x = cx + a.raceLaneOffset;
            ProceduralBiomeTerrain.EvaluatePoint(activeBiome, x, z, out Vector3 gPos, out Vector3 norm);
            a.pos = gPos;
            a.yawDeg = 0f;
            a.velY = 0f;
            a.airborne = false;
            a.finishedRace = false;
            Quaternion slopeRot = Quaternion.LookRotation(Vector3.ProjectOnPlane(Vector3.forward, norm).normalized, norm);
            a.root.SetActive(true);
            a.root.transform.SetPositionAndRotation(a.pos + Vector3.up * (a.gear == GearType.Hoverboard ? 0.35f : 0f), slopeRot);
        }

        private void RepositionAhead(RivalAgent a, int index)
        {
            if (a == null || playerTransform == null) return;
            Vector3 pPos = playerTransform.position;
            Vector3 pFwd = Vector3.ProjectOnPlane(playerTransform.forward, Vector3.up);
            if (pFwd.sqrMagnitude < 0.01f) pFwd = Vector3.forward;
            pFwd.Normalize();
            Vector3 pRight = Vector3.Cross(Vector3.up, pFwd).normalized;

            float side = (index % 2 == 0 ? -1f : 1f) * (10f + (index * 7) % 24);
            float fwdDist = 42f + (index * 19) % 85;
            Vector3 spawnXZ = pPos + pFwd * fwdDist + pRight * side;

            ProceduralBiomeTerrain.EvaluatePoint(activeBiome, spawnXZ.x, spawnXZ.z, out Vector3 groundPos, out _);
            a.pos = groundPos;
            a.yawDeg = Mathf.Atan2(pFwd.x, pFwd.z) * Mathf.Rad2Deg;
            a.velY = 0f;
            a.airborne = false;
            a.root.transform.position = a.pos;
        }

        private void Update()
        {
            if (!spawned || playerTransform == null) return;
            TrySubscribeCheckpoint();

            bool isMassRush = GameSessionConfig.SelectedMode == GameMode.MassRush;
            bool massRushWaiting = isMassRush && CheckpointSystem.Instance != null && !CheckpointSystem.Instance.IsTimerRunning && !CheckpointSystem.Instance.IsRunCompleted;

            GraphicsQualityTier tier = GraphicsQualityManager.Instance != null
                ? GraphicsQualityManager.Instance.QualityTier
                : GraphicsQualityTier.High;
            int activeMax = isMassRush ? MaxRivals
                          : (tier == GraphicsQualityTier.Ultra ? MaxRivals : (tier == GraphicsQualityTier.Performance ? 2 : 5));

            float dt = Time.deltaTime;
            float t = Time.time;
            Vector3 pPos = playerTransform.position;

            for (int i = 0; i < agents.Length; i++)
            {
                RivalAgent a = agents[i];
                if (a == null) continue;
                bool show = i < activeMax;
                if (a.root.activeSelf != show) a.root.SetActive(show);
                if (!show) continue;

                if (massRushWaiting)
                {
                    // Idle rev bounce at the summit starting line
                    ProceduralBiomeTerrain.EvaluatePoint(activeBiome, a.pos.x, a.pos.z, out Vector3 gIdle, out Vector3 nIdle);
                    float bob = Mathf.Sin(t * 14f + i) * 0.03f;
                    a.root.transform.position = gIdle + Vector3.up * ((a.gear == GearType.Hoverboard ? 0.35f : 0f) + bob);
                    continue;
                }

                if (isMassRush)
                {
                    if (a.finishedRace) continue;
                    // Steer smoothly along the racing corridor toward the finish line
                    float lookZ = a.pos.z + 18f;
                    float targetX = ProceduralBiomeTerrain.EvaluateCorridorCenterX(activeBiome, lookZ) + a.raceLaneOffset + Mathf.Sin(t * a.weaveFreq + a.weavePhase) * 2.2f;
                    float desiredYaw = Mathf.Atan2(targetX - a.pos.x, 18f) * Mathf.Rad2Deg;
                    a.yawDeg = Mathf.LerpAngle(a.yawDeg, desiredYaw, Mathf.Clamp01(dt * 4.5f));
                }
                else
                {
                    // Keep rivals naturally populating the mountain around the player
                    float distSqr = (a.pos - pPos).sqrMagnitude;
                    if (distSqr > 260f * 260f || (pPos.z - a.pos.z) > 130f)
                    {
                        RepositionAhead(a, i);
                    }
                    float steerYaw = Mathf.Sin(t * a.weaveFreq + a.weavePhase) * a.weaveAmp * dt;
                    a.yawDeg += steerYaw;
                }

                Vector3 fwdXZ = new Vector3(Mathf.Sin(a.yawDeg * Mathf.Deg2Rad), 0f, Mathf.Cos(a.yawDeg * Mathf.Deg2Rad));
                float moveSpeed = isMassRush ? a.speed * (1.0f + Mathf.Clamp((pPos.z - a.pos.z) * 0.004f, -0.14f, 0.22f)) : a.speed;
                a.pos += fwdXZ * (moveSpeed * dt);

                if (isMassRush && a.pos.z >= FinishLineZ + 12f)
                {
                    a.finishedRace = true;
                }

                ProceduralBiomeTerrain.EvaluatePoint(activeBiome, a.pos.x, a.pos.z, out Vector3 ground, out Vector3 norm);

                if (a.airborne)
                {
                    a.velY -= 19.0f * dt;
                    a.pos.y += a.velY * dt;
                    if (a.pos.y <= ground.y)
                    {
                        a.pos.y = ground.y;
                        a.velY = 0f;
                        a.airborne = false;
                    }
                }
                else
                {
                    float drop = a.pos.y - ground.y;
                    if (drop > 1.35f)
                    {
                        a.airborne = true;
                        a.velY = 1.5f; // Natural pop off cliff lip!
                    }
                    else
                    {
                        a.pos.y = ground.y;
                    }
                }

                Quaternion slopeRot = Quaternion.LookRotation(Vector3.ProjectOnPlane(fwdXZ, norm).normalized, norm);
                a.root.transform.SetPositionAndRotation(
                    a.pos + Vector3.up * (a.gear == GearType.Hoverboard ? 0.35f : 0.0f),
                    Quaternion.Slerp(a.root.transform.rotation, slopeRot, Mathf.Clamp01(dt * 8f)));
            }
        }
    }
}
