using RidersMobile.Player;
using RidersMobile.Rendering;
using UnityEngine;

namespace RidersMobile.World
{
    /// <summary>
    /// Renders ultra-dense 360° open-world forests (up to 1,023 trees + 512 boulders)
    /// AND tire-reactive wind-swaying 3D grass/scrub tufts (up to 2,046 tufts) around
    /// the player in just 4 GPU-instanced draw calls with zero per-frame GC allocations.
    /// </summary>
    public class DenseWorldFoliageRenderer : MonoBehaviour
    {
        public static DenseWorldFoliageRenderer Instance { get; private set; }

        private const int MaxBatch = 1023;
        private const float CellSnapMeters = 16f;

        [Header("Scene References")]
        [SerializeField] private Transform playerTransform;
        [SerializeField] private WorldStreamer worldStreamer;

        [Header("GPU-Instanced Meshes & Materials")]
        [SerializeField] private Mesh pineGreenMesh;
        [SerializeField] private Mesh pineSnowyMesh;
        [SerializeField] private Mesh boulderMesh;
        [SerializeField] private Mesh grassTuftMesh;
        [SerializeField] private Material pineGreenMat;
        [SerializeField] private Material pineSnowyMat;
        [SerializeField] private Material boulderMat;
        [SerializeField] private Material grassAlpineMat;
        [SerializeField] private Material grassCanyonMat;
        [SerializeField] private Material grassPineMat;

        private readonly Matrix4x4[] treeMatrices = new Matrix4x4[MaxBatch];
        private readonly Matrix4x4[] boulderMatrices = new Matrix4x4[MaxBatch];
        private readonly Matrix4x4[] grassBatchA = new Matrix4x4[MaxBatch];
        private readonly Matrix4x4[] grassBatchB = new Matrix4x4[MaxBatch];

        private int treeCount;
        private int boulderCount;
        private int grassCountA;
        private int grassCountB;
        private int lastCellX = int.MinValue;
        private int lastCellZ = int.MinValue;
        private MapId activeBiome = MapId.AlpinePeaks;
        private GraphicsQualityTier lastTier = (GraphicsQualityTier)(-1);
        private bool subscribed;

        public void Configure(
            Transform player, WorldStreamer streamer,
            Mesh pGreen, Mesh pSnowy, Mesh rock, Mesh grass,
            Material mGreen, Material mSnowy, Material mRock,
            Material mGrassAlp, Material mGrassCan, Material mGrassPine)
        {
            playerTransform = player;
            worldStreamer = streamer;
            pineGreenMesh = pGreen;
            pineSnowyMesh = pSnowy;
            boulderMesh = rock;
            grassTuftMesh = grass;
            pineGreenMat = mGreen;
            pineSnowyMat = mSnowy;
            boulderMat = mRock;
            grassAlpineMat = mGrassAlp;
            grassCanyonMat = mGrassCan;
            grassPineMat = mGrassPine;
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

        /// <summary>Zero-PhysX near-miss proximity check against GPU-instanced trees and boulders.</summary>
        public bool TryCheckNearTreeOrRock(Vector3 playerPos, float radius, out Vector3 obstaclePos, out bool isTree)
        {
            float rSqr = radius * radius;
            if (activeBiome != MapId.RedCanyon)
            {
                for (int i = 0; i < treeCount; i++)
                {
                    Vector3 tp = new Vector3(treeMatrices[i].m03, treeMatrices[i].m13, treeMatrices[i].m23);
                    float dx = tp.x - playerPos.x;
                    float dz = tp.z - playerPos.z;
                    float dy = Mathf.Abs(tp.y - playerPos.y);
                    if (dy < 6.0f && (dx * dx + dz * dz) <= rSqr)
                    {
                        obstaclePos = tp;
                        isTree = true;
                        return true;
                    }
                }
            }

            float rockRSqr = (radius + 0.8f) * (radius + 0.8f);
            for (int i = 0; i < boulderCount; i++)
            {
                Vector3 bp = new Vector3(boulderMatrices[i].m03, boulderMatrices[i].m13, boulderMatrices[i].m23);
                float dx = bp.x - playerPos.x;
                float dz = bp.z - playerPos.z;
                float dy = Mathf.Abs(bp.y - playerPos.y);
                if (dy < 4.5f && (dx * dx + dz * dz) <= rockRSqr)
                {
                    obstaclePos = bp;
                    isTree = false;
                    return true;
                }
            }

            obstaclePos = Vector3.zero;
            isTree = false;
            return false;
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
            RebuildBatches();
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
            lastCellX = int.MinValue;
            RebuildBatches();
        }

        private void LateUpdate()
        {
            if (playerTransform == null) return;
            Vector3 p = playerTransform.position;
            int cx = Mathf.FloorToInt(p.x / CellSnapMeters);
            int cz = Mathf.FloorToInt(p.z / CellSnapMeters);
            GraphicsQualityTier tier = GraphicsQualityManager.Instance != null
                ? GraphicsQualityManager.Instance.QualityTier
                : GraphicsQualityTier.High;

            if (cx != lastCellX || cz != lastCellZ || tier != lastTier)
            {
                lastCellX = cx;
                lastCellZ = cz;
                lastTier = tier;
                RebuildBatches();
            }

            // Issue ultra-cheap GPU-instanced draw calls
            Mesh treeMesh = activeBiome == MapId.PineValley ? pineGreenMesh : pineSnowyMesh;
            Material treeMat = activeBiome == MapId.PineValley ? pineGreenMat : pineSnowyMat;
            if (activeBiome != MapId.RedCanyon && treeMesh != null && treeMat != null && treeCount > 0)
            {
                Graphics.DrawMeshInstanced(treeMesh, 0, treeMat, treeMatrices, treeCount, null,
                    UnityEngine.Rendering.ShadowCastingMode.On, true);
            }

            if (boulderMesh != null && boulderMat != null && boulderCount > 0)
            {
                Graphics.DrawMeshInstanced(boulderMesh, 0, boulderMat, boulderMatrices, boulderCount, null,
                    UnityEngine.Rendering.ShadowCastingMode.On, true);
            }

            Material gMat = activeBiome == MapId.RedCanyon ? grassCanyonMat
                          : (activeBiome == MapId.PineValley ? grassPineMat : grassAlpineMat);
            if (grassTuftMesh != null && gMat != null)
            {
                if (grassCountA > 0)
                    Graphics.DrawMeshInstanced(grassTuftMesh, 0, gMat, grassBatchA, grassCountA, null,
                        UnityEngine.Rendering.ShadowCastingMode.Off, true);
                if (grassCountB > 0)
                    Graphics.DrawMeshInstanced(grassTuftMesh, 0, gMat, grassBatchB, grassCountB, null,
                        UnityEngine.Rendering.ShadowCastingMode.Off, true);
            }
        }

        private void RebuildBatches()
        {
            treeCount = 0;
            boulderCount = 0;
            grassCountA = 0;
            grassCountB = 0;
            if (playerTransform == null) return;

            GraphicsQualityTier tier = GraphicsQualityManager.Instance != null
                ? GraphicsQualityManager.Instance.QualityTier
                : GraphicsQualityTier.High;
            float densityMult = tier == GraphicsQualityTier.Ultra ? 1.0f : (tier == GraphicsQualityTier.Performance ? 0.30f : 0.72f);

            int maxTrees = Mathf.RoundToInt(980 * densityMult);
            int maxRocks = Mathf.RoundToInt(420 * densityMult);
            int maxGrass = Mathf.RoundToInt(1800 * densityMult);

            Vector3 p = playerTransform.position;
            float snapX = Mathf.Floor(p.x / CellSnapMeters) * CellSnapMeters;
            float snapZ = Mathf.Floor(p.z / CellSnapMeters) * CellSnapMeters;

            // 1. Dense 360° Forest Ring (24m..310m around player, deterministic world-grid hashes)
            const float treeCell = 18f;
            int tRad = 16;
            int gcx = Mathf.FloorToInt(snapX / treeCell);
            int gcz = Mathf.FloorToInt(snapZ / treeCell);
            for (int dz = -tRad; dz <= tRad && (treeCount < maxTrees || boulderCount < maxRocks); dz++)
            {
                for (int dx = -tRad; dx <= tRad; dx++)
                {
                    int cellX = gcx + dx;
                    int cellZ = gcz + dz;
                    uint h = Hash2(cellX, cellZ);
                    if ((h & 3u) == 0u) continue; // Organic clearings & meadows

                    float wx = cellX * treeCell + ((h >> 4) & 255u) / 255f * (treeCell * 0.85f);
                    float wz = cellZ * treeCell + ((h >> 12) & 255u) / 255f * (treeCell * 0.85f);
                    float distSqr = (wx - p.x) * (wx - p.x) + (wz - p.z) * (wz - p.z);
                    if (distSqr < 14f * 14f || distSqr > 310f * 310f) continue;

                    // Keep the main summit Time-Trial center lane uncluttered
                    if (wz > -22f && wz < 740f && Mathf.Abs(wx - ProceduralBiomeTerrain.EvaluateCorridorCenterX(activeBiome, wz)) < 20f)
                        continue;

                    ProceduralBiomeTerrain.EvaluatePoint(activeBiome, wx, wz, out Vector3 wp, out Vector3 n);
                    float yaw = ((h >> 20) & 255u) / 255f * 360f;
                    float scale = 0.82f + ((h >> 8) & 127u) / 127f * 0.72f;

                    bool placeRock = activeBiome == MapId.RedCanyon || (h & 7u) == 1u || n.y < 0.78f;
                    if (placeRock && boulderCount < maxRocks)
                    {
                        float rScale = scale * (activeBiome == MapId.RedCanyon ? 2.4f : 1.55f);
                        boulderMatrices[boulderCount++] = Matrix4x4.TRS(
                            wp + new Vector3(0f, -0.35f, 0f),
                            Quaternion.Euler(0f, yaw, 0f),
                            new Vector3(rScale * 1.15f, rScale * 0.88f, rScale));
                    }
                    else if (!placeRock && treeCount < maxTrees && n.y >= 0.78f)
                    {
                        float tScale = scale * (activeBiome == MapId.PineValley ? 1.25f : 1.05f);
                        treeMatrices[treeCount++] = Matrix4x4.TRS(
                            wp + new Vector3(0f, -0.25f, 0f),
                            Quaternion.Euler(0f, yaw, 0f),
                            Vector3.one * tScale);
                    }
                }
            }

            // 2. Tire-Reactive 3D Wind Grass / Canyon Scrub Ring (0m..52m)
            const float gStep = 2.6f;
            int gRad = 18;
            int ggx = Mathf.FloorToInt(p.x / gStep);
            int ggz = Mathf.FloorToInt(p.z / gStep);
            int totalGrass = 0;
            for (int dz = -gRad; dz <= gRad && totalGrass < maxGrass; dz++)
            {
                for (int dx = -gRad; dx <= gRad && totalGrass < maxGrass; dx++)
                {
                    int cx = ggx + dx;
                    int cz = ggz + dz;
                    uint h = Hash2(cx + 10007, cz - 20011);
                    if ((h & 3u) == 3u) continue;

                    float wx = cx * gStep + ((h >> 4) & 255u) / 255f * (gStep * 0.82f);
                    float wz = cz * gStep + ((h >> 12) & 255u) / 255f * (gStep * 0.82f);
                    if ((wx - p.x) * (wx - p.x) + (wz - p.z) * (wz - p.z) > 52f * 52f) continue;

                    ProceduralBiomeTerrain.EvaluatePoint(activeBiome, wx, wz, out Vector3 wp, out Vector3 n);
                    if (n.y < 0.72f) continue;

                    float yaw = ((h >> 20) & 255u) / 255f * 360f;
                    float gs = 0.75f + ((h >> 8) & 63u) / 63f * 0.85f;
                    Matrix4x4 mtx = Matrix4x4.TRS(
                        wp + new Vector3(0f, -0.04f, 0f),
                        Quaternion.Euler(0f, yaw, 0f),
                        new Vector3(gs, gs * (activeBiome == MapId.RedCanyon ? 0.65f : 1.05f), gs));

                    if (grassCountA < MaxBatch) grassBatchA[grassCountA++] = mtx;
                    else if (grassCountB < MaxBatch) grassBatchB[grassCountB++] = mtx;
                    totalGrass++;
                }
            }
        }

        private static uint Hash2(int x, int z)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + z * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return h ^ (h >> 16);
            }
        }
    }
}
