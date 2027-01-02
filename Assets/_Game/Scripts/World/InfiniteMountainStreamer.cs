using System.Collections.Generic;
using RidersMobile.Player;
using UnityEngine;

namespace RidersMobile.World
{
    /// <summary>
    /// True 360° omnidirectional infinite mountain streamer using a 5x5 ring-buffer
    /// grid pool (25 pre-allocated tiles covering ~980m x 980m around the player in
    /// North/South/East/West directions!). Zero per-frame GC allocations, time-sliced
    /// vertex generation (16 rows/frame), deterministic dense GLB tree & rock scattering,
    /// and watertight overlap around the hero Chunk0..3 corridor.
    /// </summary>
    public class InfiniteMountainStreamer : MonoBehaviour
    {
        private const int GridRadius = 2;
        private const int GridDim = GridRadius * 2 + 1; // 5x5 = 25 tiles
        private const int SlotCount = GridDim * GridDim;
        private const float TileSize = 196f;
        private const float TileOverlap = 2.0f;
        private const int XSegs = 44;
        private const int ZSegs = 44;
        private const int RowsPerBuildSlice = 16;
        private const int PropsPerSlot = 24;

        [Header("References")]
        [SerializeField] private Transform playerTransform;
        [SerializeField] private WorldStreamer worldStreamer;
        [SerializeField] private TrickSystem trickSystem;
        [SerializeField] private PhysicsMaterial zeroFrictionMaterial;
        [SerializeField] private Material alpineTerrainMat;
        [SerializeField] private Material canyonTerrainMat;
        [SerializeField] private Material pineTerrainMat;
        [SerializeField] private Material alpineRampMat;
        [SerializeField] private Material canyonRampMat;
        [SerializeField] private Material pineRampMat;
        [SerializeField] private Material contactShadowMat;

        [Header("Pooled Prop Prefabs")]
        [SerializeField] private GameObject pineTreeGreenPrefab;
        [SerializeField] private GameObject pineTreeSnowyPrefab;
        [SerializeField] private GameObject rockAlpinePrefab;
        [SerializeField] private GameObject rockCanyonPrefab;

        [Header("Safety Net")]
        [SerializeField] private BoxCollider trailingOobCollider;

        private sealed class TerrainSlot
        {
            public GameObject root;
            public Mesh mesh;
            public MeshRenderer renderer;
            public MeshCollider collider;
            public Vector3[] vertices;
            public Vector3[] normals;
            public Vector2[] uvs;
            public Color[] colors;
            public GameObject[] props;
            public int cellX;
            public int cellZ;
            public bool active;
            public bool isBuilding;
            public int buildRowCursor;
        }

        private readonly TerrainSlot[] slots = new TerrainSlot[SlotCount];
        private readonly Dictionary<long, TerrainSlot> activeMap = new Dictionary<long, TerrainSlot>(SlotCount);
        private int[] sharedTriangles;
        private MapId activeBiome = MapId.AlpinePeaks;
        private bool poolInitialized;
        private bool subscribed;

        public void Configure(
            Transform player,
            WorldStreamer streamer,
            TrickSystem tricks,
            PhysicsMaterial zeroFriction,
            Material alpineMat, Material canyonMat, Material pineMat,
            Material alpRamp, Material canRamp, Material pinRamp,
            Material shadowMat,
            GameObject treeGreen, GameObject treeSnowy, GameObject rockAlp, GameObject rockCan)
        {
            playerTransform = player;
            worldStreamer = streamer;
            trickSystem = tricks;
            zeroFrictionMaterial = zeroFriction;
            alpineTerrainMat = alpineMat;
            canyonTerrainMat = canyonMat;
            pineTerrainMat = pineMat;
            alpineRampMat = alpRamp;
            canyonRampMat = canRamp;
            pineRampMat = pinRamp;
            contactShadowMat = shadowMat;
            pineTreeGreenPrefab = treeGreen;
            pineTreeSnowyPrefab = treeSnowy;
            rockAlpinePrefab = rockAlp;
            rockCanyonPrefab = rockCan;
        }

        private void Awake()
        {
            if (worldStreamer == null) worldStreamer = FindFirstObjectByType<WorldStreamer>();
            if (trickSystem == null) trickSystem = FindFirstObjectByType<TrickSystem>();
            if (playerTransform == null && trickSystem != null) playerTransform = trickSystem.transform;
        }

        private void OnEnable()
        {
            if (worldStreamer != null && !subscribed)
            {
                worldStreamer.OnMapInitialized += HandleMapChanged;
                subscribed = true;
            }
            if (trickSystem != null) trickSystem.OnSummitReset += ResetInfiniteRun;
        }

        private void Start()
        {
            if (worldStreamer != null) activeBiome = worldStreamer.ActiveMapId;
            EnsurePool();
            ResetInfiniteRun();
        }

        private void OnDisable()
        {
            if (worldStreamer != null && subscribed)
            {
                worldStreamer.OnMapInitialized -= HandleMapChanged;
                subscribed = false;
            }
            if (trickSystem != null) trickSystem.OnSummitReset -= ResetInfiniteRun;
        }

        private void HandleMapChanged(MapId newMap)
        {
            activeBiome = newMap;
            EnsurePool();
            ResetInfiniteRun();
        }

        private void EnsurePool()
        {
            if (poolInitialized) return;

            int vx = XSegs + 1;
            int vz = ZSegs + 1;
            int vertCount = vx * vz;

            sharedTriangles = new int[XSegs * ZSegs * 6];
            int t = 0;
            for (int iz = 0; iz < ZSegs; iz++)
            {
                for (int ix = 0; ix < XSegs; ix++)
                {
                    int v00 = iz * vx + ix;
                    int v10 = v00 + 1;
                    int v01 = v00 + vx;
                    int v11 = v01 + 1;
                    sharedTriangles[t++] = v00; sharedTriangles[t++] = v01; sharedTriangles[t++] = v10;
                    sharedTriangles[t++] = v10; sharedTriangles[t++] = v01; sharedTriangles[t++] = v11;
                }
            }

            for (int s = 0; s < SlotCount; s++)
            {
                GameObject go = new GameObject($"OmniTile_Slot{s}");
                go.transform.SetParent(transform, false);

                MeshFilter mf = go.AddComponent<MeshFilter>();
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                MeshCollider mc = go.AddComponent<MeshCollider>();
                mc.sharedMaterial = zeroFrictionMaterial;
                mc.convex = false;

                Mesh mesh = new Mesh
                {
                    name = $"OmniSlot_{s}_Mesh",
                    indexFormat = UnityEngine.Rendering.IndexFormat.UInt16
                };
                mesh.MarkDynamic();

                slots[s] = new TerrainSlot
                {
                    root = go,
                    mesh = mesh,
                    renderer = mr,
                    collider = mc,
                    vertices = new Vector3[vertCount],
                    normals = new Vector3[vertCount],
                    uvs = new Vector2[vertCount],
                    colors = new Color[vertCount],
                    props = new GameObject[PropsPerSlot]
                };
                mf.sharedMesh = mesh;
                go.SetActive(false);
            }

            if (trailingOobCollider == null)
            {
                GameObject oobGo = new GameObject("InfiniteSafetyNet_OOB");
                oobGo.transform.SetParent(transform, false);
                oobGo.transform.position = new Vector3(0f, -500f, 0f);
                trailingOobCollider = oobGo.AddComponent<BoxCollider>();
                trailingOobCollider.isTrigger = true;
                trailingOobCollider.size = new Vector3(2400f, 40f, 2400f);
                oobGo.AddComponent<OutOfBoundsZone>();
            }

            poolInitialized = true;
        }

        public void ResetInfiniteRun()
        {
            if (!poolInitialized) return;
            activeMap.Clear();

            for (int i = 0; i < SlotCount; i++)
            {
                slots[i].active = false;
                slots[i].isBuilding = false;
                slots[i].root.SetActive(false);
                RebuildSlotPropsForBiome(slots[i]);
            }

            // Immediately pre-warm neighboring outer tiles around summit so 360° horizon is full from frame 1!
            if (playerTransform != null)
            {
                int ccx = Mathf.FloorToInt(playerTransform.position.x / TileSize);
                int ccz = Mathf.FloorToInt(playerTransform.position.z / TileSize);
                for (int dz = -1; dz <= 1; dz++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int cx = ccx + dx;
                        int cz = ccz + dz;
                        if (IsStrictlyInsideHeroStaticChunks(cx, cz)) continue;
                        TerrainSlot free = FindFreeOrFarthestSlot(ccx, ccz);
                        if (free != null)
                        {
                            BeginSlotBuild(free, cx, cz);
                            FinishSlotImmediate(free);
                        }
                    }
                }
            }
        }

        private void Update()
        {
            if (!poolInitialized || playerTransform == null)
            {
                if (playerTransform == null && trickSystem != null) playerTransform = trickSystem.transform;
                return;
            }

            Vector3 pPos = playerTransform.position;

            // ALWAYS keep trailing safety net 140m below terrain & player so mid-mountain descents NEVER trigger false OOB wipeouts!
            if (trailingOobCollider != null)
            {
                float terrainY = ProceduralBiomeTerrain.EvaluateHeight(activeBiome, pPos.x, pPos.z);
                trailingOobCollider.transform.position = new Vector3(pPos.x, Mathf.Min(pPos.y, terrainY) - 140f, pPos.z);
            }

            // Step any active time-sliced tile rebuild (max 1 tile per frame for rock-solid 60 FPS)
            for (int i = 0; i < SlotCount; i++)
            {
                if (slots[i].isBuilding)
                {
                    StepSlotBuild(slots[i], RowsPerBuildSlice);
                    return;
                }
            }

            // Queue closest missing tile inside the 5x5 grid around player (North/South/East/West!)
            int ccx = Mathf.FloorToInt(pPos.x / TileSize);
            int ccz = Mathf.FloorToInt(pPos.z / TileSize);

            int bestDx = 0, bestDz = 0, bestDistSq = int.MaxValue;
            bool needBuild = false;

            for (int dz = -GridRadius; dz <= GridRadius; dz++)
            {
                for (int dx = -GridRadius; dx <= GridRadius; dx++)
                {
                    int cx = ccx + dx;
                    int cz = ccz + dz;
                    if (IsStrictlyInsideHeroStaticChunks(cx, cz)) continue;
                    long key = PackCellKey(cx, cz);
                    if (activeMap.ContainsKey(key)) continue;

                    int dSq = dx * dx + dz * dz;
                    if (dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        bestDx = cx;
                        bestDz = cz;
                        needBuild = true;
                    }
                }
            }

            if (needBuild)
            {
                TerrainSlot recyclable = FindFreeOrFarthestSlot(ccx, ccz);
                if (recyclable != null)
                {
                    BeginSlotBuild(recyclable, bestDx, bestDz);
                }
            }
        }

        private bool IsStrictlyInsideHeroStaticChunks(int cellX, int cellZ)
        {
            if (worldStreamer == null || worldStreamer.LoadedChunkCount == 0) return false;
            float x0 = cellX * TileSize;
            float x1 = x0 + TileSize;
            float z0 = cellZ * TileSize;
            float z1 = z0 + TileSize;
            // Static chunks cover X in [-300, +300], Z in [-18, +780]
            return x0 >= -298f && x1 <= 298f && z0 >= -16f && z1 <= 778f;
        }

        private TerrainSlot FindFreeOrFarthestSlot(int ccx, int ccz)
        {
            TerrainSlot farthest = null;
            int maxDistSq = -1;
            for (int i = 0; i < SlotCount; i++)
            {
                if (!slots[i].active) return slots[i];
                int dx = slots[i].cellX - ccx;
                int dz = slots[i].cellZ - ccz;
                int dSq = dx * dx + dz * dz;
                if (dSq > maxDistSq)
                {
                    maxDistSq = dSq;
                    farthest = slots[i];
                }
            }
            return farthest;
        }

        private void BeginSlotBuild(TerrainSlot slot, int cellX, int cellZ)
        {
            if (slot.active) activeMap.Remove(PackCellKey(slot.cellX, slot.cellZ));

            slot.cellX = cellX;
            slot.cellZ = cellZ;
            slot.buildRowCursor = 0;
            slot.isBuilding = true;
            slot.active = true;
            slot.renderer.sharedMaterial = GetActiveTerrainMat();
            slot.root.SetActive(true);
            activeMap[PackCellKey(cellX, cellZ)] = slot;
        }

        private void FinishSlotImmediate(TerrainSlot slot)
        {
            while (slot.isBuilding) StepSlotBuild(slot, ZSegs + 1);
        }

        private void StepSlotBuild(TerrainSlot slot, int maxRows)
        {
            int vx = XSegs + 1;
            float xStart = slot.cellX * TileSize - TileOverlap;
            float xEnd = (slot.cellX + 1) * TileSize + TileOverlap;
            float zStart = slot.cellZ * TileSize - TileOverlap;
            float zEnd = (slot.cellZ + 1) * TileSize + TileOverlap;

            int endRow = Mathf.Min(ZSegs + 1, slot.buildRowCursor + maxRows);

            for (int iz = slot.buildRowCursor; iz < endRow; iz++)
            {
                float worldZ = Mathf.Lerp(zStart, zEnd, iz / (float)ZSegs);
                float cx = ProceduralBiomeTerrain.EvaluateCorridorCenterX(activeBiome, worldZ);

                for (int ix = 0; ix < vx; ix++)
                {
                    float worldX = Mathf.Lerp(xStart, xEnd, ix / (float)XSegs);
                    float h = ProceduralBiomeTerrain.EvaluateHeight(activeBiome, worldX, worldZ);
                    Vector3 n = ProceduralBiomeTerrain.EvaluateNormal(activeBiome, worldX, worldZ);
                    float slope = 1f - Mathf.Clamp01(n.y);
                    float d = Mathf.Abs(worldX - cx);
                    float cliffG = Mathf.Clamp01((slope - 0.22f) / 0.28f);
                    float trailB = (1f - Mathf.Clamp01((d - 6f) / 8f)) * (1f - cliffG) * (Mathf.Abs(worldX) < 120f ? 1f : 0f);
                    float primaryR = Mathf.Max(0f, 1f - cliffG - trailB);
                    float ao = Mathf.Clamp(1f - slope * 0.22f, 0.36f, 1f);

                    int idx = iz * vx + ix;
                    slot.vertices[idx] = new Vector3(worldX, h, worldZ);
                    slot.normals[idx] = n;
                    slot.uvs[idx] = new Vector2(worldX * 0.06f, worldZ * 0.06f);
                    slot.colors[idx] = new Color(primaryR, cliffG, trailB, ao);
                }
            }

            slot.buildRowCursor = endRow;
            if (slot.buildRowCursor >= ZSegs + 1)
            {
                slot.isBuilding = false;
                slot.mesh.Clear();
                slot.mesh.vertices = slot.vertices;
                slot.mesh.normals = slot.normals;
                slot.mesh.uv = slot.uvs;
                slot.mesh.colors = slot.colors;
                slot.mesh.triangles = sharedTriangles;
                slot.mesh.RecalculateBounds();

                slot.collider.sharedMesh = null;
                slot.collider.sharedMesh = slot.mesh;

                ScatterPooledProps(slot, xStart, xEnd, zStart, zEnd);
            }
        }

        private void RebuildSlotPropsForBiome(TerrainSlot slot)
        {
            for (int i = 0; i < slot.props.Length; i++)
            {
                if (slot.props[i] != null)
                {
                    Destroy(slot.props[i]);
                    slot.props[i] = null;
                }
            }
            for (int i = 0; i < slot.props.Length; i++)
            {
                GameObject prefab = ChoosePropPrefab(i);
                if (prefab == null) continue;
                GameObject inst = Instantiate(prefab, slot.root.transform);
                inst.SetActive(false);
                slot.props[i] = inst;
            }
        }

        private void ScatterPooledProps(TerrainSlot slot, float xStart, float xEnd, float zStart, float zEnd)
        {
            int seed = (slot.cellX * 73856093) ^ (slot.cellZ * 19349663);
            for (int i = 0; i < slot.props.Length; i++)
            {
                GameObject prop = slot.props[i];
                if (prop == null) continue;
                unchecked
                {
                    uint h = (uint)((seed + i * 2654435761) ^ ((seed + i) >> 11));
                    float tx = (h & 255u) / 255f;
                    float tz = ((h >> 8) & 255u) / 255f;
                    float wx = Mathf.Lerp(xStart + 10f, xEnd - 10f, tx);
                    float wz = Mathf.Lerp(zStart + 10f, zEnd - 10f, tz);
                    ProceduralBiomeTerrain.EvaluatePoint(activeBiome, wx, wz, out Vector3 p, out Vector3 n);
                    if (n.y < 0.72f) { prop.SetActive(false); continue; }
                    float yaw = ((h >> 16) & 255u) / 255f * 360f;
                    float s = 1.65f + ((h >> 24) & 15u) * 0.12f;
                    prop.transform.SetPositionAndRotation(p + new Vector3(0f, -0.25f, 0f), Quaternion.Euler(0f, yaw, 0f));
                    prop.transform.localScale = Vector3.one * s;
                    prop.SetActive(true);
                }
            }
        }

        private static long PackCellKey(int cx, int cz) => ((long)cx << 32) | (uint)cz;

        private GameObject ChoosePropPrefab(int index)
        {
            switch (activeBiome)
            {
                case MapId.RedCanyon: return rockCanyonPrefab;
                case MapId.PineValley: return (index % 4 == 0 && rockAlpinePrefab != null) ? rockAlpinePrefab : pineTreeGreenPrefab;
                default: return (index % 3 == 0 && rockAlpinePrefab != null) ? rockAlpinePrefab : pineTreeSnowyPrefab;
            }
        }

        private Material GetActiveTerrainMat()
        {
            switch (activeBiome)
            {
                case MapId.RedCanyon: return canyonTerrainMat;
                case MapId.PineValley: return pineTerrainMat;
                default: return alpineTerrainMat;
            }
        }
    }
}
