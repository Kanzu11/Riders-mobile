using RidersMobile.Player;
using UnityEngine;

namespace RidersMobile.World
{
    /// <summary>
    /// Spawns animated, distance-culled Mixamo festival spectators cheering around
    /// the Summit Start Lodge & Fire Pit, jump viewing ridges, and the Finish Bowl!
    /// </summary>
    public class SpectatorCrowdManager : MonoBehaviour
    {
        private const float ActiveDistance = 145f;

        [SerializeField] private Transform playerTransform;
        [SerializeField] private WorldStreamer worldStreamer;
        [SerializeField] private GameObject[] spectatorPrefabs;
        [SerializeField] private RuntimeAnimatorController spectatorController;

        private sealed class SpectatorAgent
        {
            public GameObject go;
            public Vector3 basePos;
            public float phase;
            public float cheerAmp;
        }

        private SpectatorAgent[] crowd;
        private MapId activeBiome = MapId.AlpinePeaks;
        private bool subscribed;

        public void Configure(Transform player, WorldStreamer streamer, GameObject[] prefabs, RuntimeAnimatorController ctrl)
        {
            playerTransform = player;
            worldStreamer = streamer;
            spectatorPrefabs = prefabs;
            spectatorController = ctrl;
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
            BuildCrowd();
        }

        private void OnDisable()
        {
            if (worldStreamer != null && subscribed)
            {
                worldStreamer.OnMapInitialized -= HandleMapChanged;
                subscribed = false;
            }
        }

        private void HandleMapChanged(MapId mapId)
        {
            activeBiome = mapId;
            RepositionAll();
        }

        private static readonly Vector2[] CrowdSpotsXZ =
        {
            // Summit Lodge & Campfire (6)
            new Vector2(-15.5f, 4.5f), new Vector2(-18.2f, 8.2f), new Vector2(-13.8f, 11.4f),
            new Vector2(-16.0f, -2.5f), new Vector2(14.5f, 3.0f), new Vector2(16.2f, 9.0f),
            // Cliff 1 & Mega Kicker 2 Viewing Ridges (4)
            new Vector2(-21.0f, 192.0f), new Vector2(21.5f, 195.0f),
            new Vector2(-23.0f, 391.0f), new Vector2(23.5f, 394.0f),
            // Valley Finish Bowl Festival Arena (8)
            new Vector2(-20.0f, 698.0f), new Vector2(-20.5f, 704.0f), new Vector2(-21.0f, 710.0f), new Vector2(-20.0f, 716.0f),
            new Vector2(20.0f, 698.0f), new Vector2(20.5f, 704.0f), new Vector2(21.0f, 710.0f), new Vector2(20.0f, 716.0f)
        };

        private void BuildCrowd()
        {
            if (spectatorPrefabs == null || spectatorPrefabs.Length == 0) return;
            crowd = new SpectatorAgent[CrowdSpotsXZ.Length];

            for (int i = 0; i < CrowdSpotsXZ.Length; i++)
            {
                GameObject pf = spectatorPrefabs[i % spectatorPrefabs.Length];
                if (pf == null) continue;

                GameObject go = Instantiate(pf, transform);
                go.name = $"Spectator_{i}";
                foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);

                Animator anim = go.GetComponentInChildren<Animator>(true);
                if (anim != null && spectatorController != null)
                {
                    anim.runtimeAnimatorController = spectatorController;
                    anim.applyRootMotion = false;
                    anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                    anim.speed = 0.88f + (i % 4) * 0.12f;
                }

                crowd[i] = new SpectatorAgent
                {
                    go = go,
                    phase = i * 1.13f,
                    cheerAmp = 0.08f + (i % 3) * 0.05f
                };
            }
            RepositionAll();
        }

        private void RepositionAll()
        {
            if (crowd == null) return;
            for (int i = 0; i < crowd.Length; i++)
            {
                SpectatorAgent s = crowd[i];
                if (s == null || s.go == null) continue;
                Vector2 spot = CrowdSpotsXZ[i];
                float cx = ProceduralBiomeTerrain.EvaluateCorridorCenterX(activeBiome, spot.y);
                ProceduralBiomeTerrain.EvaluatePoint(activeBiome, cx + spot.x, spot.y, out Vector3 gp, out _);
                s.basePos = gp;
                s.go.transform.position = gp;
            }
        }

        private void Update()
        {
            if (crowd == null || playerTransform == null) return;
            Vector3 pPos = playerTransform.position;
            float t = Time.time;
            float maxSqr = ActiveDistance * ActiveDistance;

            for (int i = 0; i < crowd.Length; i++)
            {
                SpectatorAgent s = crowd[i];
                if (s == null || s.go == null) continue;
                bool active = (s.basePos - pPos).sqrMagnitude <= maxSqr;
                if (s.go.activeSelf != active) s.go.SetActive(active);
                if (!active) continue;

                float bounce = Mathf.Abs(Mathf.Sin(t * 5.2f + s.phase)) * s.cheerAmp;
                s.go.transform.position = s.basePos + Vector3.up * bounce;

                Vector3 lookDir = pPos - s.basePos;
                lookDir.y = 0f;
                if (lookDir.sqrMagnitude > 0.25f)
                {
                    Quaternion targetRot = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
                    s.go.transform.rotation = Quaternion.Slerp(s.go.transform.rotation, targetRot, Time.deltaTime * 4f);
                }
            }
        }
    }
}
