using RidersMobile.Player;
using RidersMobile.Rendering;
using UnityEngine;

namespace RidersMobile.World
{
    /// <summary>
    /// Maintains a lightweight 128x128 toroidal height/lip deformation texture
    /// (_TerrainDeformMap, mipChain=false for universal GLES3/Vulkan vertex LOD 0
    /// sampling) covering a 48m x 48m world window around the player. Grounded wheels
    /// and crashing ragdolls stamp sunken trenches (R) with raised snow/mud lips (G)
    /// directly into URP_BiomeTerrainPBR vertex & fragment shaders!
    /// </summary>
    public class SnowMudDeformationManager : MonoBehaviour
    {
        private const int TexSize = 128;
        private const float WorldSize = 48.0f;
        private const float TexelsPerMeter = TexSize / WorldSize;
        private const float UpdateIntervalSec = 0.04f; // Max 25 Hz CPU upload

        [SerializeField] private Transform playerTransform;
        [SerializeField] private GearSwitcher gearSwitcher;
        [SerializeField] private RagdollCrashController ragdollController;
        [SerializeField] private TrickSystem trickSystem;

        private Texture2D deformTex;
        private Color32[] pixels;
        private bool dirty;
        private float nextUploadTime;
        private int lastClearCenterX = int.MinValue;
        private int lastClearCenterZ = int.MinValue;
        private Vector3 lastStampPos;
        private bool hasLastStamp;
        private bool subscribed;

        private static readonly int DeformMapId = Shader.PropertyToID("_TerrainDeformMap");
        private static readonly int DeformWorldSizeId = Shader.PropertyToID("_DeformWorldSize");

        public void Configure(Transform player, GearSwitcher switcher, RagdollCrashController ragdoll, TrickSystem tricks)
        {
            playerTransform = player;
            gearSwitcher = switcher;
            ragdollController = ragdoll;
            trickSystem = tricks;
        }

        private void Awake()
        {
            if (gearSwitcher == null) gearSwitcher = FindFirstObjectByType<GearSwitcher>();
            if (playerTransform == null && gearSwitcher != null) playerTransform = gearSwitcher.transform;
            if (ragdollController == null && playerTransform != null) ragdollController = playerTransform.GetComponent<RagdollCrashController>();
            if (trickSystem == null && playerTransform != null) trickSystem = playerTransform.GetComponent<TrickSystem>();

            pixels = new Color32[TexSize * TexSize];
            deformTex = new Texture2D(TexSize, TexSize, TextureFormat.RGBA32, mipChain: false, linear: true)
            {
                name = "Runtime_TerrainDeformMap",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            ClearAll();
            Shader.SetGlobalTexture(DeformMapId, deformTex);
            Shader.SetGlobalFloat(DeformWorldSizeId, WorldSize);
        }

        private void OnEnable()
        {
            if (trickSystem != null && !subscribed)
            {
                trickSystem.OnSummitReset += ClearAll;
                subscribed = true;
            }
        }

        private void OnDisable()
        {
            if (trickSystem != null && subscribed)
            {
                trickSystem.OnSummitReset -= ClearAll;
                subscribed = false;
            }
        }

        private void OnDestroy()
        {
            Shader.SetGlobalFloat(DeformWorldSizeId, 0f);
            if (deformTex != null) Destroy(deformTex);
        }

        public void ClearAll()
        {
            if (pixels == null) return;
            Color32 zero = new Color32(0, 0, 0, 255);
            for (int i = 0; i < pixels.Length; i++) pixels[i] = zero;
            hasLastStamp = false;
            lastClearCenterX = int.MinValue;
            lastClearCenterZ = int.MinValue;
            deformTex.SetPixels32(pixels);
            deformTex.Apply(false);
            dirty = false;
        }

        private void LateUpdate()
        {
            if (playerTransform == null || deformTex == null) return;

            GraphicsQualityTier tier = GraphicsQualityManager.Instance != null
                ? GraphicsQualityManager.Instance.QualityTier
                : GraphicsQualityTier.High;
            if (tier == GraphicsQualityTier.Performance)
            {
                Shader.SetGlobalFloat(DeformWorldSizeId, 0f);
                return;
            }
            Shader.SetGlobalFloat(DeformWorldSizeId, WorldSize);

            Vector3 p = playerTransform.position;
            ClearFrontierBands(p.x, p.z);

            bool crashing = ragdollController != null && ragdollController.IsCrashing;
            var vehicle = gearSwitcher != null ? gearSwitcher.ActiveVehicle : null;
            bool isHover = gearSwitcher != null && gearSwitcher.CurrentGear == GearType.Hoverboard;
            bool grounded = crashing || (vehicle != null && vehicle.IsGrounded && !isHover);

            if (grounded)
            {
                if (!hasLastStamp || (p - lastStampPos).sqrMagnitude > 0.04f)
                {
                    Vector3 right = playerTransform.right;
                    bool isAtv = gearSwitcher != null && gearSwitcher.CurrentGear == GearType.TrailATV;
                    if (crashing)
                    {
                        StampLine(hasLastStamp ? lastStampPos : p, p, radiusMeters: 0.95f, depth: 235f);
                    }
                    else if (isAtv)
                    {
                        StampLine((hasLastStamp ? lastStampPos : p) - right * 0.55f, p - right * 0.55f, 0.36f, 195f);
                        StampLine((hasLastStamp ? lastStampPos : p) + right * 0.55f, p + right * 0.55f, 0.36f, 195f);
                    }
                    else
                    {
                        float r = gearSwitcher != null && gearSwitcher.CurrentGear == GearType.DirtMoto ? 0.32f : 0.24f;
                        StampLine(hasLastStamp ? lastStampPos : p, p, r, 185f);
                    }
                    lastStampPos = p;
                    hasLastStamp = true;
                    dirty = true;
                }
            }
            else
            {
                hasLastStamp = false;
            }

            if (dirty && Time.unscaledTime >= nextUploadTime)
            {
                nextUploadTime = Time.unscaledTime + UpdateIntervalSec;
                deformTex.SetPixels32(pixels);
                deformTex.Apply(false);
                dirty = false;
            }
        }

        private void ClearFrontierBands(float worldX, float worldZ)
        {
            int cx = Mathf.FloorToInt(worldX * TexelsPerMeter);
            int cz = Mathf.FloorToInt(worldZ * TexelsPerMeter);
            if (cx == lastClearCenterX && cz == lastClearCenterZ) return;

            int half = TexSize / 2;
            Color32 zero = new Color32(0, 0, 0, 255);
            for (int k = -2; k <= 2; k++)
            {
                int wx = WrapIndex(cx + half + k);
                int wz = WrapIndex(cz + half + k);
                for (int i = 0; i < TexSize; i++)
                {
                    pixels[i * TexSize + wx] = zero;
                    pixels[wz * TexSize + i] = zero;
                }
            }
            lastClearCenterX = cx;
            lastClearCenterZ = cz;
            dirty = true;
        }

        private void StampLine(Vector3 a, Vector3 b, float radiusMeters, float depth)
        {
            float dist = Vector3.Distance(a, b);
            int steps = Mathf.Clamp(Mathf.CeilToInt(dist / 0.22f), 1, 12);
            for (int s = 0; s <= steps; s++)
            {
                Vector3 pt = Vector3.Lerp(a, b, s / (float)steps);
                StampDisc(pt.x, pt.z, radiusMeters, depth);
            }
        }

        private void StampDisc(float worldX, float worldZ, float radiusMeters, float depth)
        {
            int cx = Mathf.FloorToInt(worldX * TexelsPerMeter);
            int cz = Mathf.FloorToInt(worldZ * TexelsPerMeter);
            int radTex = Mathf.CeilToInt((radiusMeters + 0.35f) * TexelsPerMeter);

            for (int dz = -radTex; dz <= radTex; dz++)
            {
                int tz = WrapIndex(cz + dz);
                int row = tz * TexSize;
                for (int dx = -radTex; dx <= radTex; dx++)
                {
                    float dMeters = Mathf.Sqrt(dx * dx + dz * dz) / TexelsPerMeter;
                    int tx = WrapIndex(cx + dx);
                    int idx = row + tx;
                    Color32 cur = pixels[idx];

                    if (dMeters <= radiusMeters)
                    {
                        float t = 1f - (dMeters / radiusMeters);
                        byte newR = (byte)Mathf.Clamp(Mathf.Max(cur.r, depth * (0.45f + 0.55f * t)), 0, 255);
                        cur.r = newR;
                    }
                    else if (dMeters <= radiusMeters + 0.38f)
                    {
                        float lipT = Mathf.Sin(((dMeters - radiusMeters) / 0.38f) * Mathf.PI);
                        byte newG = (byte)Mathf.Clamp(Mathf.Max(cur.g, lipT * 190f), 0, 255);
                        cur.g = newG;
                    }
                    pixels[idx] = cur;
                }
            }
        }

        private static int WrapIndex(int v)
        {
            int m = v % TexSize;
            return m < 0 ? m + TexSize : m;
        }
    }
}
