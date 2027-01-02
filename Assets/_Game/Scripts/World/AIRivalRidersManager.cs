using RidersMobile.Player;
using RidersMobile.Rendering;
using UnityEngine;

namespace RidersMobile.World
{
    /// <summary>
    /// Spawns a lightweight pool of 6 autonomous AI freeriders carving down nearby
    /// mountain ridges, launching off cliff lips on ballistic arcs, and rocking distinct
    /// pro team jersey tints — zero PhysX Rigidbody/Collider overhead for rock-solid
    /// 60 FPS on mobile!
    /// </summary>
    public class AIRivalRidersManager : MonoBehaviour
    {
        private const int MaxRivals = 6;

        [Header("References")]
        [SerializeField] private Transform playerTransform;
        [SerializeField] private WorldStreamer worldStreamer;

        [Header("Visual Prefabs")]
        [SerializeField] private GameObject motoPrefab;
        [SerializeField] private GameObject bikePrefab;
        [SerializeField] private GameObject atvPrefab;
        [SerializeField] private GameObject hoverPrefab;
        [SerializeField] private GameObject riderPrefab;
        [SerializeField] private RuntimeAnimatorController riderController;
        [SerializeField] private Material riderMaterial;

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
        }

        private readonly RivalAgent[] agents = new RivalAgent[MaxRivals];
        private MapId activeBiome = MapId.AlpinePeaks;
        private bool spawned;
        private bool subscribed;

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
            if (worldStreamer == null) worldStreamer = FindFirstObjectByType<WorldStreamer>();
            if (playerTransform == null)
            {
                GearSwitcher gs = FindFirstObjectByType<GearSwitcher>();
                if (gs != null) playerTransform = gs.transform;
            }
        }

        private void OnEnable()
        {
            if (worldStreamer != null && !subscribed)
            {
                worldStreamer.OnMapInitialized += HandleMapChanged;
                subscribed = true;
            }
        }

        private void Start()
        {
            if (worldStreamer != null) activeBiome = worldStreamer.ActiveMapId;
            SpawnPool();
        }

        private void OnDisable()
        {
            if (worldStreamer != null && subscribed)
            {
                worldStreamer.OnMapInitialized -= HandleMapChanged;
                subscribed = false;
            }
        }

        private void HandleMapChanged(MapId newMap)
        {
            activeBiome = newMap;
            if (spawned && playerTransform != null)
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
                if (riderPrefab != null)
                {
                    GameObject r = Instantiate(riderPrefab, root.transform);
                    r.name = "rider_character";
                    r.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                    foreach (Collider c in r.GetComponentsInChildren<Collider>(true)) Destroy(c);

                    MaterialPropertyBlock mpb = new MaterialPropertyBlock();
                    mpb.SetColor("_BaseColor", TeamTints[i % TeamTints.Length]);
                    foreach (Renderer ren in r.GetComponentsInChildren<Renderer>(true))
                    {
                        if (riderMaterial != null) ren.sharedMaterial = riderMaterial;
                        ren.SetPropertyBlock(mpb);
                    }
                    riderTf = r.transform;
                    rAnim = r.GetComponentInChildren<Animator>(true);
                    if (rAnim != null && riderController != null)
                    {
                        rAnim.runtimeAnimatorController = riderController;
                        rAnim.applyRootMotion = false;
                        rAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    }
                }

                RiderAnimationDriver driver = root.AddComponent<RiderAnimationDriver>();
                driver.Configure(rAnim, riderTf,
                    g == GearType.MountainBike ? veh.transform : null,
                    g == GearType.Hoverboard ? veh.transform : null,
                    demoMode: true, showroomGear: g, showroomSpeed: 12f);
                if (g == GearType.DirtMoto) driver.SetExtraVehicleRoots(veh.transform, null);
                else if (g == GearType.TrailATV) driver.SetExtraVehicleRoots(null, veh.transform);

                agents[i] = new RivalAgent
                {
                    root = root,
                    gear = g,
                    speed = 13.5f + (i % 4) * 2.2f,
                    weaveFreq = 0.38f + (i % 3) * 0.14f,
                    weavePhase = i * 1.4f,
                    weaveAmp = 14f + (i % 3) * 6f
                };
                RepositionAhead(agents[i], i);
            }
            spawned = true;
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

            GraphicsQualityTier tier = GraphicsQualityManager.Instance != null
                ? GraphicsQualityManager.Instance.QualityTier
                : GraphicsQualityTier.High;
            int activeMax = tier == GraphicsQualityTier.Ultra ? MaxRivals : (tier == GraphicsQualityTier.Performance ? 2 : 5);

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

                // Keep rivals naturally populating the mountain around the player
                float distSqr = (a.pos - pPos).sqrMagnitude;
                if (distSqr > 260f * 260f || (pPos.z - a.pos.z) > 130f)
                {
                    RepositionAhead(a, i);
                }

                float steerYaw = Mathf.Sin(t * a.weaveFreq + a.weavePhase) * a.weaveAmp * dt;
                a.yawDeg += steerYaw;
                Vector3 fwdXZ = new Vector3(Mathf.Sin(a.yawDeg * Mathf.Deg2Rad), 0f, Mathf.Cos(a.yawDeg * Mathf.Deg2Rad));
                a.pos += fwdXZ * (a.speed * dt);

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
