using RidersMobile.VFX;
using UnityEngine;

namespace RidersMobile.World
{
    /// <summary>
    /// Scrolls giant soft cloud shadows across the entire 360° mountain range and
    /// smoothly cycles natural weather states (Clear Sun -> Drifting Clouds ->
    /// Alpine Squall / Sun-Shower wetness sheen) for cinematic lighting contrast.
    /// </summary>
    public class DynamicWeatherController : MonoBehaviour
    {
        [Header("Cloud Shadow Scroll")]
        [SerializeField] private Vector2 cloudDriftSpeed = new Vector2(0.011f, 0.007f);
        [SerializeField] private float cycleDurationSeconds = 75f;

        [Header("Optional References")]
        [SerializeField] private Light directionalSun;
        [SerializeField] private BiomeParticlesController biomeParticles;

        public string CurrentWeatherLabel { get; private set; } = "CLEAR SKY";
        public float CurrentWetness { get; private set; }

        private Vector2 cloudOffset;
        private float baseSunIntensity = 1.65f;
        private static readonly int CloudWindParamsId = Shader.PropertyToID("_CloudWindParams");

        private void Start()
        {
            if (directionalSun == null) directionalSun = RenderSettings.sun;
            if (directionalSun != null) baseSunIntensity = directionalSun.intensity;
            if (biomeParticles == null) biomeParticles = FindFirstObjectByType<BiomeParticlesController>();
        }

        private void OnDestroy()
        {
            Shader.SetGlobalVector(CloudWindParamsId, Vector4.zero);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            cloudOffset += cloudDriftSpeed * dt;

            // Smooth 3-stage natural mountain weather cycle
            float cycleT = Mathf.Repeat(Time.time / Mathf.Max(20f, cycleDurationSeconds), 1f);
            float cloudStrength;
            float wetness;
            if (cycleT < 0.35f)
            {
                CurrentWeatherLabel = "CLEAR GOLDEN SUN";
                cloudStrength = Mathf.Lerp(0.32f, 0.58f, cycleT / 0.35f);
                wetness = 0.06f;
            }
            else if (cycleT < 0.70f)
            {
                CurrentWeatherLabel = "DRIFTING CLOUDS";
                cloudStrength = Mathf.Lerp(0.58f, 0.85f, (cycleT - 0.35f) / 0.35f);
                wetness = Mathf.Lerp(0.08f, 0.28f, (cycleT - 0.35f) / 0.35f);
            }
            else
            {
                CurrentWeatherLabel = "ALPINE SQUALL";
                float u = (cycleT - 0.70f) / 0.30f;
                cloudStrength = Mathf.Lerp(0.85f, 0.34f, u);
                wetness = Mathf.Lerp(0.36f, 0.06f, u);
            }

            CurrentWetness = wetness;
            Shader.SetGlobalVector(CloudWindParamsId, new Vector4(cloudOffset.x, cloudOffset.y, cloudStrength, wetness));

            if (directionalSun != null)
            {
                float sunScale = Mathf.Lerp(1.06f, 0.82f, Mathf.Clamp01((cloudStrength - 0.32f) / 0.55f));
                directionalSun.intensity = Mathf.Lerp(directionalSun.intensity, baseSunIntensity * sunScale, dt * 1.5f);
            }
        }
    }
}
