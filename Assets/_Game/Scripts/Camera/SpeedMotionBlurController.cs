using RidersMobile.Player;
using RidersMobile.Rendering;
using RidersMobile.UI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RidersMobile.CameraFX
{
    public class SpeedMotionBlurController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Rigidbody playerRb;
        [SerializeField] private TrickSystem trickSystem;
        [SerializeField] private Volume postProcessVolume;

        [Header("Speed Thresholds (m/s)")]
        [SerializeField] private float blurStartSpeed = 12.5f;
        [SerializeField] private float blurFullSpeed = 26f;

        [Header("URP Volume Motion Blur")]
        [SerializeField] private float maxVolumeIntensityHigh = 0.55f;
        [SerializeField] private float maxVolumeIntensityLow = 0.28f;

        [Header("Center-Clear Radial Speed Blur")]
        [SerializeField] private float maxRadialStrengthHigh = 0.11f;
        [SerializeField] private float maxRadialStrengthLow = 0.055f;
        [SerializeField] private float boostDiveSurgeMultiplier = 1.35f;
        [SerializeField] private float hardTurnReductionFactor = 0.28f;
        [SerializeField] private float responseRate = 7.5f;

        private MotionBlur volumeMotionBlur;
        private ChromaticAberration volumeChroma;
        private float currentVolumeIntensity;
        private float currentRadialIntensity;
        private float currentChromaIntensity;
        private float wipeoutSuppressUntil = -999f;
        private Vector2 currentCenter = new Vector2(0.5f, 0.52f);
        private bool subscribed;

        public void Configure(Rigidbody rb, TrickSystem tricks, Volume volume)
        {
            Unsubscribe();
            playerRb = rb;
            trickSystem = tricks;
            postProcessVolume = volume;
            ResolveVolumeOverride();
            Subscribe();
        }

        private void Awake()
        {
            if (playerRb == null)
            {
                GearSwitcher gs = FindFirstObjectByType<GearSwitcher>();
                if (gs != null) playerRb = gs.GetComponent<Rigidbody>();
            }
            if (trickSystem == null) trickSystem = FindFirstObjectByType<TrickSystem>();
            if (postProcessVolume == null) postProcessVolume = FindFirstObjectByType<Volume>();
            ResolveVolumeOverride();
        }

        private void OnEnable()
        {
            Subscribe();
        }

        private void OnDisable()
        {
            Unsubscribe();
            ResetBlurImmediate();
        }

        private void OnDestroy()
        {
            Unsubscribe();
            ResetBlurImmediate();
        }

        private void Subscribe()
        {
            if (subscribed || trickSystem == null) return;
            trickSystem.OnWipeout += HandleWipeout;
            subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!subscribed || trickSystem == null)
            {
                subscribed = false;
                return;
            }
            trickSystem.OnWipeout -= HandleWipeout;
            subscribed = false;
        }

        private void HandleWipeout(string _)
        {
            wipeoutSuppressUntil = Time.unscaledTime + 0.55f;
        }

        private void ResolveVolumeOverride()
        {
            if (postProcessVolume == null) return;
            VolumeProfile prof = Application.isPlaying ? postProcessVolume.profile : postProcessVolume.sharedProfile;
            if (prof != null)
            {
                prof.TryGet(out volumeMotionBlur);
                if (volumeMotionBlur != null)
                {
                    volumeMotionBlur.mode.overrideState = true;
                    volumeMotionBlur.mode.value = MotionBlurMode.CameraOnly;
                    volumeMotionBlur.quality.overrideState = true;
                    volumeMotionBlur.quality.value = MotionBlurQuality.Low;
                    volumeMotionBlur.clamp.overrideState = true;
                    volumeMotionBlur.clamp.value = 0.05f;
                    volumeMotionBlur.intensity.overrideState = true;
                }
                prof.TryGet(out volumeChroma);
                if (volumeChroma != null)
                {
                    volumeChroma.intensity.overrideState = true;
                }
            }
        }

        private void LateUpdate()
        {
            MotionBlurLevel level = GraphicsQualityManager.Instance != null
                ? GraphicsQualityManager.Instance.MotionBlurSetting
                : (MotionBlurLevel)PlayerPrefs.GetInt("RidersMobile_MotionBlurLevel", (int)MotionBlurLevel.High);

            bool paused = Time.timeScale < 0.05f;
            bool wipedOut = Time.unscaledTime < wipeoutSuppressUntil;

            if (paused || wipedOut || level == MotionBlurLevel.Off || playerRb == null)
            {
                if (paused)
                {
                    ResetBlurImmediate();
                }
                else
                {
                    DecayToZero();
                }
                return;
            }

            Vector3 vel = playerRb.linearVelocity;
            float speed = vel.magnitude;
            float speedT = Mathf.Clamp01((speed - blurStartSpeed) / Mathf.Max(1f, blurFullSpeed - blurStartSpeed));
            speedT = speedT * speedT * (3f - 2f * speedT); // smoothstep

            MobileInputManager input = MobileInputManager.Instance;
            bool boosting = input != null && input.BoostHeld;
            float steer = input != null ? input.MoveInput.x : 0f;
            bool fastDive = vel.y < -11f && trickSystem != null && trickSystem.IsAirborne;

            float surge = (boosting || fastDive) ? boostDiveSurgeMultiplier : 1f;
            float turnScale = Mathf.Lerp(1f, 1f - hardTurnReductionFactor, Mathf.Clamp01(Mathf.Abs(steer)));

            float targetVol = (level == MotionBlurLevel.High ? maxVolumeIntensityHigh : maxVolumeIntensityLow)
                            * speedT * Mathf.Lerp(1f, surge, 0.45f) * turnScale;
            float targetRad = (level == MotionBlurLevel.High ? maxRadialStrengthHigh : maxRadialStrengthLow)
                            * speedT * surge * turnScale;

            float dt = Time.unscaledDeltaTime;
            currentVolumeIntensity = Mathf.Lerp(currentVolumeIntensity, Mathf.Clamp(targetVol, 0f, 0.65f), Mathf.Clamp01(responseRate * dt));
            currentRadialIntensity = Mathf.Lerp(currentRadialIntensity, Mathf.Clamp(targetRad, 0f, 0.16f), Mathf.Clamp01(responseRate * dt));
            float targetChroma = speedT * (boosting ? 0.18f : 0.09f) * (level == MotionBlurLevel.High ? 1f : 0.45f);
            currentChromaIntensity = Mathf.Lerp(currentChromaIntensity, targetChroma, Mathf.Clamp01(responseRate * dt));

            Vector2 desiredCenter = new Vector2(0.5f + steer * 0.04f, 0.52f);
            currentCenter = Vector2.Lerp(currentCenter, desiredCenter, Mathf.Clamp01(6f * dt));

            ApplyBlurValues();
        }

        private void DecayToZero()
        {
            float dt = Time.unscaledDeltaTime;
            currentVolumeIntensity = Mathf.Lerp(currentVolumeIntensity, 0f, Mathf.Clamp01(10f * dt));
            currentRadialIntensity = Mathf.Lerp(currentRadialIntensity, 0f, Mathf.Clamp01(10f * dt));
            currentChromaIntensity = Mathf.Lerp(currentChromaIntensity, 0f, Mathf.Clamp01(10f * dt));
            if (currentVolumeIntensity < 0.002f) currentVolumeIntensity = 0f;
            if (currentRadialIntensity < 0.001f) currentRadialIntensity = 0f;
            if (currentChromaIntensity < 0.002f) currentChromaIntensity = 0f;
            ApplyBlurValues();
        }

        private void ResetBlurImmediate()
        {
            currentVolumeIntensity = 0f;
            currentRadialIntensity = 0f;
            currentChromaIntensity = 0f;
            ApplyBlurValues();
        }

        private void ApplyBlurValues()
        {
            if (volumeMotionBlur != null)
            {
                volumeMotionBlur.active = currentVolumeIntensity > 0.002f;
                volumeMotionBlur.intensity.value = currentVolumeIntensity;
            }
            if (volumeChroma != null)
            {
                volumeChroma.active = currentChromaIntensity > 0.002f;
                volumeChroma.intensity.value = currentChromaIntensity;
            }

            RadialSpeedBlurFeature.RuntimeIntensity = currentRadialIntensity;
            RadialSpeedBlurFeature.RuntimeCenter = currentCenter;
        }
    }
}
