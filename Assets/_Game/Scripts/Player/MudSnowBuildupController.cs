using RidersMobile.Rendering;
using RidersMobile.World;
using UnityEngine;

namespace RidersMobile.Player
{
    /// <summary>
    /// Progressively accumulates biome-matched snow frost, wet forest mud, or
    /// terracotta canyon dust on the rider's boots, shins, and lower jersey as
    /// you ride hard off-road, and washes it clean when crossing reflective water
    /// patches or resetting to the summit.
    /// </summary>
    public class MudSnowBuildupController : MonoBehaviour
    {
        [SerializeField] private Rigidbody playerRb;
        [SerializeField] private GearSwitcher gearSwitcher;
        [SerializeField] private TrickSystem trickSystem;
        [SerializeField] private Transform riderRoot;

        public float GrimeAmount { get; private set; }

        private Renderer[] riderRenderers;
        private MaterialPropertyBlock propBlock;
        private WorldStreamer worldStreamer;
        private MobilePlanarReflection[] waterPatches;
        private float nextWaterScanTime;
        private bool subscribed;

        private static readonly int GrimeAmountId = Shader.PropertyToID("_GrimeAmount");
        private static readonly int GrimeColorId = Shader.PropertyToID("_GrimeColor");

        private static readonly Color AlpineSnowColor = new Color(0.92f, 0.96f, 1.00f, 1f);
        private static readonly Color CanyonDustColor = new Color(0.76f, 0.44f, 0.25f, 1f);
        private static readonly Color PineMudColor = new Color(0.24f, 0.17f, 0.11f, 1f);

        public void Configure(Rigidbody rb, GearSwitcher switcher, TrickSystem tricks, Transform rider)
        {
            playerRb = rb;
            gearSwitcher = switcher;
            trickSystem = tricks;
            riderRoot = rider;
            CacheRenderers();
        }

        private void Awake()
        {
            if (playerRb == null) playerRb = GetComponent<Rigidbody>();
            if (gearSwitcher == null) gearSwitcher = GetComponent<GearSwitcher>();
            if (trickSystem == null) trickSystem = GetComponent<TrickSystem>();
            if (riderRoot == null) riderRoot = transform.Find("rider_character");
            worldStreamer = FindFirstObjectByType<WorldStreamer>();
            CacheRenderers();
        }

        private void OnEnable()
        {
            if (trickSystem != null && !subscribed)
            {
                trickSystem.OnSummitReset += HandleWashClean;
                subscribed = true;
            }
        }

        private void OnDisable()
        {
            if (trickSystem != null && subscribed)
            {
                trickSystem.OnSummitReset -= HandleWashClean;
                subscribed = false;
            }
        }

        private void HandleWashClean()
        {
            GrimeAmount = 0f;
            PushToRenderers();
        }

        private void CacheRenderers()
        {
            propBlock = new MaterialPropertyBlock();
            if (riderRoot == null) riderRoot = transform.Find("rider_character");
            if (riderRoot != null) riderRenderers = riderRoot.GetComponentsInChildren<Renderer>(true);
        }

        private void Update()
        {
            if (playerRb == null || gearSwitcher == null) return;

            var vehicle = gearSwitcher.ActiveVehicle;
            bool isGrounded = vehicle != null && vehicle.IsGrounded;
            float speed = playerRb.linearVelocity.magnitude;

            if (isGrounded && gearSwitcher.CurrentGear != GearType.Hoverboard && speed > 3.0f)
            {
                float rate = Mathf.Lerp(0.012f, 0.036f, Mathf.Clamp01(speed / 24f));
                GrimeAmount = Mathf.Clamp(GrimeAmount + rate * Time.deltaTime, 0f, 0.82f);
            }

            // Refresh water patches occasionally and wash rider clean when splashing through water!
            if (Time.unscaledTime >= nextWaterScanTime)
            {
                nextWaterScanTime = Time.unscaledTime + 3.0f;
                waterPatches = FindObjectsByType<MobilePlanarReflection>(FindObjectsSortMode.None);
            }

            if (waterPatches != null && GrimeAmount > 0.05f)
            {
                Vector3 pos = transform.position;
                for (int i = 0; i < waterPatches.Length; i++)
                {
                    MobilePlanarReflection patch = waterPatches[i];
                    if (patch == null) continue;
                    if ((pos - patch.transform.position).sqrMagnitude < 14f * 14f)
                    {
                        GrimeAmount = Mathf.Max(0f, GrimeAmount - 0.85f * Time.deltaTime);
                        break;
                    }
                }
            }

            PushToRenderers();
        }

        private void PushToRenderers()
        {
            if (riderRenderers == null || riderRenderers.Length == 0)
            {
                CacheRenderers();
                if (riderRenderers == null || riderRenderers.Length == 0) return;
            }

            if (worldStreamer == null) worldStreamer = WorldStreamer.Instance;
            MapId biome = worldStreamer != null ? worldStreamer.ActiveMapId : MapId.AlpinePeaks;
            Color col = biome == MapId.RedCanyon ? CanyonDustColor
                      : (biome == MapId.PineValley ? PineMudColor : AlpineSnowColor);

            for (int i = 0; i < riderRenderers.Length; i++)
            {
                Renderer r = riderRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(propBlock);
                propBlock.SetFloat(GrimeAmountId, GrimeAmount);
                propBlock.SetColor(GrimeColorId, col);
                r.SetPropertyBlock(propBlock);
            }
        }
    }
}
