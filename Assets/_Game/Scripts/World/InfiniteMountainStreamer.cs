using System.Collections.Generic;
using RidersMobile.Player;
using UnityEngine;

namespace RidersMobile.World
{
    /// <summary>
    /// Low-consumption infinite downhill mountain streamer beyond z = 780m.
    /// Reuses a 3-slot ring buffer of pre-allocated meshes and pooled props
    /// with zero per-frame GC allocations, time-slicing vertex generation
    /// across 4 frames (~16 Z rows/frame) and keeping a trailing safety net
    /// below the player.
    /// </summary>
    public class InfiniteMountainStreamer : MonoBehaviour
    {
        private const int SlotCount = 3;
        private const float StartZ = 780f;
        private const float SegmentLength = 196f;
        private const int XSegs = 72;
        private const int ZSegs = 64;
        private const int RowsPerBuildSlice = 16;
        private const int PropsPerSlot = 16;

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
            public GameObject ramp;
            public float zStart;
            public float zEnd;
            public bool active;
            public bool isBuilding;
            public int buildRowCursor;
            public int stageIndex;
        }

        private readonly TerrainSlot[] slots = new TerrainSlot[SlotCount];
        private int[] sharedTriangles;
        private float furthestGeneratedZ = StartZ;
        private int nextStageIndex;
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
            if (trickSystem != null)
            {
                trickSystem.OnSummitReset += ResetInfiniteRun;
            }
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
            if (trickSystem != null)
            {
                trickSystem.OnSummitReset -= ResetInfiniteRun;
            }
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
                    sharedTriangles[t++] = v00;
                    sharedTriangles[t++] = v01;
                    sharedTriangles[t++] = v10;
                    sharedTriangles[t++] = v10;
                    sharedTriangles[t++] = v01;
                    sharedTriangles[t++] = v11;
                }
            }

            for (int s = 0; s < SlotCount; s++)
            {
                GameObject go = new GameObject($"InfiniteChunk_Slot{s}");
                go.transform.SetParent(transform, false);

                MeshFilter mf = go.AddComponent<MeshFilter>();
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                MeshCollider mc = go.AddComponent<MeshCollider>();
                mc.sharedMaterial = zeroFrictionMaterial;
                mc.convex = false;

                Mesh mesh = new Mesh
                {
                    name = $"InfiniteSlot_{s}_Mesh",
                    indexFormat = UnityEngine.Rendering.IndexFormat.UInt16
                };
                mesh.MarkDynamic();

                GameObject ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ramp.name = $"InfiniteRampVisual_{s}";
                ramp.transform.SetParent(go.transform, false);
                Collider rc = ramp.GetComponent<Collider>();
                if (rc != null) Destroy(rc); // Visual marker only: terrain MeshCollider handles snag-free launch!
                ramp.SetActive(false);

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
                    props = new GameObject[PropsPerSlot],
                    ramp = ramp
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
            furthestGeneratedZ = StartZ;
            nextStageIndex = 0;

            for (int i = 0; i < SlotCount; i++)
            {
                slots[i].active = false;
                slots[i].isBuilding = false;
                slots[i].root.SetActive(false);
                RebuildSlotPropsForBiome(slots[i]);
            }

            // Pre-warm first 2 slots synchronously only when player is near end; otherwise time-slice seamlessly!
            BeginSlotBuild(slots[0], StartZ, nextStageIndex++);
            FinishSlotImmediate(slots[0]);
            furthestGeneratedZ = slots[0].zEnd;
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
                float safeFloorY = Mathf.Min(pPos.y, terrainY) - 140f;
                trailingOobCollider.transform.position = new Vector3(pPos.x, safeFloorY, pPos.z);
            }

            // Advance any in-progress time-sliced slot rebuild
            bool anyBuilding = false;
            for (int i = 0; i < SlotCount; i++)
            {
                if (slots[i].isBuilding)
                {
                    StepSlotBuild(slots[i], RowsPerBuildSlice);
                    anyBuilding = true;
                    break;
                }
            }

            // Trigger next infinite segment when player is within 420m of the furthest generated edge
            if (!anyBuilding && pPos.z + 420f >= furthestGeneratedZ)
            {
                TerrainSlot recyclable = FindRecyclableSlot(pPos.z);
                if (recyclable != null)
                {
                    BeginSlotBuild(recyclable, furthestGeneratedZ, nextStageIndex++);
                    furthestGeneratedZ = recyclable.zEnd;
                }
            }
        }

        private TerrainSlot FindRecyclableSlot(float playerZ)
        {
            TerrainSlot oldest = null;
            float oldestZ = float.MaxValue;

            for (int i = 0; i < SlotCount; i++)
            {
                if (!slots[i].active) return slots[i];
                if (slots[i].zEnd < playerZ - 220f && slots[i].zStart < oldestZ)
                {
                    oldestZ = slots[i].zStart;
                    oldest = slots[i];
                }
            }
            return oldest;
        }

        private void BeginSlotBuild(TerrainSlot slot, float zStart, int stageIdx)
        {
            slot.zStart = zStart;
            slot.zEnd = zStart + SegmentLength;
            slot.stageIndex = stageIdx;
            slot.buildRowCursor = 0;
            slot.isBuilding = true;
            slot.active = true;
            slot.renderer.sharedMaterial = GetActiveTerrainMat();
            slot.root.SetActive(true);
        }

        private void FinishSlotImmediate(TerrainSlot slot)
        {
            while (slot.isBuilding)
            {
                StepSlotBuild(slot, ZSegs + 1);
            }
        }

        private void StepSlotBuild(TerrainSlot slot, int maxRows)
        {
            int vx = XSegs + 1;
            int endRow = Mathf.Min(ZSegs + 1, slot.buildRowCursor + maxRows);

            for (int iz = slot.buildRowCursor; iz < endRow; iz++)
            {
                float tz = iz / (float)ZSegs;
                float worldZ = Mathf.Lerp(slot.zStart, slot.zEnd, tz);
                float cx = ProceduralBiomeTerrain.EvaluateCorridorCenterX(activeBiome, worldZ);

                for (int ix = 0; ix < vx; ix++)
                {
                    float tx = ix / (float)XSegs;
                    float worldX = Mathf.Lerp(-ProceduralBiomeTerrain.HalfWidth, ProceduralBiomeTerrain.HalfWidth, tx);

                    float h = ProceduralBiomeTerrain.EvaluateHeight(activeBiome, worldX, worldZ);
                    Vector3 n = ProceduralBiomeTerrain.EvaluateNormal(activeBiome, worldX, worldZ);
                    float slope = 1f - Mathf.Clamp01(n.y);
                    float d = Mathf.Abs(worldX - cx);
                    float cliffG = Mathf.Clamp01((slope - 0.18f) / 0.26f);
                    float trailB = (1f - Mathf.Clamp01((d - 5.5f) / 7f)) * (1f - cliffG);
                    float primaryR = Mathf.Max(0f, 1f - cliffG - trailB);
                    float ao = Mathf.Clamp(1f - slope * 0.22f, 0.35f, 1f);

                    int idx = iz * vx + ix;
                    slot.vertices[idx] = new Vector3(worldX, h, worldZ);
                    slot.normals[idx] = n;
                    slot.uvs[idx] = new Vector2(worldX * 0.085f, worldZ * 0.085f);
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

                ScatterPooledProps(slot);
                PlaceOptionalStageRamp(slot);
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

        private void ScatterPooledProps(TerrainSlot slot)
        {
            int seed = slot.stageIndex * 31;
            for (int i = 0; i < slot.props.Length; i++)
            {
                GameObject prop = slot.props[i];
                if (prop == null) continue;
                float t = (i + 0.5f) / slot.props.Length;
                float wz = Mathf.Lerp(slot.zStart + 10f, slot.zEnd - 10f, t);
                float cx = ProceduralBiomeTerrain.EvaluateCorridorCenterX(activeBiome, wz);
                float side = (i % 2 == 0) ? -1f : 1f;
                float dist = 20f + ((seed + i * 7) % 16);
                float wx = Mathf.Clamp(cx + side * dist, -ProceduralBiomeTerrain.HalfWidth + 8f, ProceduralBiomeTerrain.HalfWidth - 8f);
                ProceduralBiomeTerrain.EvaluatePoint(activeBiome, wx, wz, out Vector3 p, out _);
                prop.transform.SetPositionAndRotation(p + new Vector3(0f, -0.2f, 0f), Quaternion.Euler(0f, (seed + i * 53) % 360, 0f));
                float s = 1.6f + ((seed + i * 19) % 10) * 0.09f;
                prop.transform.localScale = Vector3.one * s;
                prop.SetActive(true);
            }
        }

        private void PlaceOptionalStageRamp(TerrainSlot slot)
        {
            if (slot.ramp == null) return;
            // Place a fun kicker ramp every second endless segment
            bool showRamp = (slot.stageIndex % 2) == 1;
            slot.ramp.SetActive(showRamp);
            if (!showRamp) return;

            float rStartZ = slot.zStart + SegmentLength * 0.42f;
            float rEndZ = rStartZ + 16f;
            float cx = ProceduralBiomeTerrain.EvaluateCorridorCenterX(activeBiome, rStartZ);
            ProceduralBiomeTerrain.EvaluatePoint(activeBiome, cx, rStartZ, out Vector3 sPos, out _);
            ProceduralBiomeTerrain.EvaluatePoint(activeBiome, cx, rEndZ, out Vector3 ePos, out _);
            Vector3 lip = ePos + Vector3.up * 1.6f;
            Vector3 vec = lip - sPos;
            Quaternion rot = Quaternion.LookRotation(vec.normalized, Vector3.up);
            slot.ramp.transform.SetPositionAndRotation((sPos + lip) * 0.5f - (rot * Vector3.up) * 1.5f, rot);
            slot.ramp.transform.localScale = new Vector3(18f, 3.0f, vec.magnitude);
            Renderer rr = slot.ramp.GetComponent<Renderer>();
            if (rr != null) rr.sharedMaterial = GetActiveRampMat();
        }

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

        private Material GetActiveRampMat()
        {
            switch (activeBiome)
            {
                case MapId.RedCanyon: return canyonRampMat;
                case MapId.PineValley: return pineRampMat;
                default: return alpineRampMat;
            }
        }
    }
}
