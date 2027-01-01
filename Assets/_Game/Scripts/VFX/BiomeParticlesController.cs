using RidersMobile.Player;
using RidersMobile.Rendering;
using RidersMobile.World;
using UnityEngine;

namespace RidersMobile.VFX
{
    /// <summary>
    /// Player/camera-anchored ambient atmospheric particle rig:
    /// - Alpine Peaks: wind-driven snow flurries & blowing spindrift
    /// - Red Canyon: sunlit airborne terracotta dust motes & sand wisps
    /// - Pine Valley: floating sunlit pine pollen, needles & misty haze
    /// Scales smoothly with GraphicsQualityManager tiers.
    /// </summary>
    public class BiomeParticlesController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform followCamera;
        [SerializeField] private WorldStreamer worldStreamer;
        [SerializeField] private ParticleSystem primaryAmbientParticles;
        [SerializeField] private ParticleSystem secondaryWispParticles;

        [Header("Follow Offset")]
        [SerializeField] private float forwardOffset = 14f;
        [SerializeField] private float verticalOffset = 5f;

        private bool subscribed;

        public void Configure(
            Transform cam,
            WorldStreamer streamer,
            ParticleSystem primary,
            ParticleSystem secondary)
        {
            Unsubscribe();
            followCamera = cam;
            worldStreamer = streamer;
            primaryAmbientParticles = primary;
            secondaryWispParticles = secondary;
            Subscribe();
        }

        private void Awake()
        {
            if (followCamera == null && Camera.main != null) followCamera = Camera.main.transform;
            if (worldStreamer == null) worldStreamer = FindFirstObjectByType<WorldStreamer>();
        }

        private void OnEnable()
        {
            Subscribe();
        }

        private void Start()
        {
            ApplyBiomeStyle(worldStreamer != null ? worldStreamer.ActiveMapId : MapId.AlpinePeaks);
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void Subscribe()
        {
            if (subscribed) return;
            if (worldStreamer != null) worldStreamer.OnMapInitialized += ApplyBiomeStyle;
            if (GraphicsQualityManager.Instance != null) GraphicsQualityManager.Instance.OnQualityChanged += HandleQualityChanged;
            subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!subscribed) return;
            if (worldStreamer != null) worldStreamer.OnMapInitialized -= ApplyBiomeStyle;
            if (GraphicsQualityManager.Instance != null) GraphicsQualityManager.Instance.OnQualityChanged -= HandleQualityChanged;
            subscribed = false;
        }

        private void HandleQualityChanged(bool _)
        {
            ApplyBiomeStyle(worldStreamer != null ? worldStreamer.ActiveMapId : MapId.AlpinePeaks);
        }

        private void LateUpdate()
        {
            if (followCamera == null)
            {
                if (Camera.main != null) followCamera = Camera.main.transform;
                else return;
            }

            transform.position = followCamera.position + followCamera.forward * forwardOffset + Vector3.up * verticalOffset;
        }

        public void ApplyBiomeStyle(MapId mapId)
        {
            float qScale = GraphicsQualityManager.Instance != null
                ? GraphicsQualityManager.Instance.ParticleDensityMultiplier
                : 1.0f;

            Color primaryColor;
            Color secondaryColor;
            float primaryRate;
            float secondaryRate;
            Vector3 driftVel;
            float primarySize;

            switch (mapId)
            {
                case MapId.RedCanyon:
                    primaryColor = new Color(0.96f, 0.58f, 0.34f, 0.55f); // sunlit terracotta dust motes
                    secondaryColor = new Color(0.92f, 0.54f, 0.30f, 0.22f); // desert sand wisps
                    primaryRate = 28f * qScale;
                    secondaryRate = 10f * qScale;
                    driftVel = new Vector3(-3.2f, 0.25f, -1.8f);
                    primarySize = 0.16f;
                    break;
                case MapId.PineValley:
                    primaryColor = new Color(0.84f, 0.94f, 0.44f, 0.52f); // sunlit pine pollen & tiny needles
                    secondaryColor = new Color(0.76f, 0.88f, 0.84f, 0.16f); // cool misty valley wisps
                    primaryRate = 24f * qScale;
                    secondaryRate = 8f * qScale;
                    driftVel = new Vector3(1.1f, -0.35f, 0.6f);
                    primarySize = 0.14f;
                    break;
                default: // AlpinePeaks
                    primaryColor = new Color(0.95f, 0.98f, 1.00f, 0.78f); // wind-driven snow flurries
                    secondaryColor = new Color(0.86f, 0.94f, 1.00f, 0.26f); // spindrift wisps
                    primaryRate = 55f * qScale;
                    secondaryRate = 16f * qScale;
                    driftVel = new Vector3(-4.5f, -2.4f, -2.5f);
                    primarySize = 0.22f;
                    break;
            }

            if (primaryAmbientParticles != null)
            {
                var main = primaryAmbientParticles.main;
                main.startColor = primaryColor;
                main.startSize = primarySize;
                var emission = primaryAmbientParticles.emission;
                emission.rateOverTime = primaryRate;
                var vel = primaryAmbientParticles.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.World;
                vel.x = driftVel.x;
                vel.y = driftVel.y;
                vel.z = driftVel.z;
            }

            if (secondaryWispParticles != null)
            {
                var main = secondaryWispParticles.main;
                main.startColor = secondaryColor;
                var emission = secondaryWispParticles.emission;
                emission.rateOverTime = secondaryRate;
            }
        }
    }
}
