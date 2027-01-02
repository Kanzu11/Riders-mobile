using System;
using RidersMobile.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RidersMobile.Player
{
    public class GraphicsQualityManager : MonoBehaviour
    {
        private const string QualityTierPrefKey = "RidersMobile_QualityTier";
        private const string MotionBlurPrefKey = "RidersMobile_MotionBlurLevel";

        public static GraphicsQualityManager Instance { get; private set; }

        [Header("Serialized URP SSAO Features (IL2CPP-Safe)")]
        [SerializeField] private ScriptableRendererFeature[] ssaoFeatures;

        public GraphicsQualityTier QualityTier { get; private set; } = GraphicsQualityTier.High;
        public MotionBlurLevel MotionBlurSetting { get; private set; } = MotionBlurLevel.High;
        public bool IsHighQuality => QualityTier != GraphicsQualityTier.Performance;

        public float ParticleDensityMultiplier
        {
            get
            {
                switch (QualityTier)
                {
                    case GraphicsQualityTier.Ultra: return 1.35f;
                    case GraphicsQualityTier.Performance: return 0.45f;
                    default: return 1.0f;
                }
            }
        }

        public event Action<bool> OnQualityChanged;
        public event Action<GraphicsQualityTier> OnQualityTierChanged;
        public event Action<MotionBlurLevel> OnMotionBlurChanged;

        public void Configure(ScriptableRendererFeature[] features)
        {
            ssaoFeatures = features;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            QualityTier = (GraphicsQualityTier)Mathf.Clamp(
                PlayerPrefs.GetInt(QualityTierPrefKey, (int)GraphicsQualityTier.High), 0, 2);
            MotionBlurSetting = (MotionBlurLevel)Mathf.Clamp(
                PlayerPrefs.GetInt(MotionBlurPrefKey, (int)MotionBlurLevel.High), 0, 2);
            ApplyQuality();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void SetQualityTier(GraphicsQualityTier tier)
        {
            QualityTier = tier;
            PlayerPrefs.SetInt(QualityTierPrefKey, (int)tier);

            // Sync sensible Motion Blur default when switching to Performance (unless user already turned it Off)
            if (tier == GraphicsQualityTier.Performance && MotionBlurSetting == MotionBlurLevel.High)
            {
                MotionBlurSetting = MotionBlurLevel.Low;
                PlayerPrefs.SetInt(MotionBlurPrefKey, (int)MotionBlurSetting);
                OnMotionBlurChanged?.Invoke(MotionBlurSetting);
            }
            else if (tier != GraphicsQualityTier.Performance && MotionBlurSetting == MotionBlurLevel.Low)
            {
                MotionBlurSetting = MotionBlurLevel.High;
                PlayerPrefs.SetInt(MotionBlurPrefKey, (int)MotionBlurSetting);
                OnMotionBlurChanged?.Invoke(MotionBlurSetting);
            }

            PlayerPrefs.Save();
            ApplyQuality();
            OnQualityTierChanged?.Invoke(QualityTier);
            OnQualityChanged?.Invoke(IsHighQuality);
        }

        public void CycleQualityTier()
        {
            GraphicsQualityTier next;
            switch (QualityTier)
            {
                case GraphicsQualityTier.Ultra: next = GraphicsQualityTier.Performance; break;
                case GraphicsQualityTier.Performance: next = GraphicsQualityTier.High; break;
                default: next = GraphicsQualityTier.Ultra; break;
            }
            SetQualityTier(next);
        }

        public void SetMotionBlurLevel(MotionBlurLevel level)
        {
            MotionBlurSetting = level;
            PlayerPrefs.SetInt(MotionBlurPrefKey, (int)level);
            PlayerPrefs.Save();
            OnMotionBlurChanged?.Invoke(MotionBlurSetting);
        }

        public void CycleMotionBlurLevel()
        {
            MotionBlurLevel next;
            switch (MotionBlurSetting)
            {
                case MotionBlurLevel.Off: next = MotionBlurLevel.Low; break;
                case MotionBlurLevel.Low: next = MotionBlurLevel.High; break;
                default: next = MotionBlurLevel.Off; break;
            }
            SetMotionBlurLevel(next);
        }

        public void SetHighQuality(bool highQuality)
        {
            SetQualityTier(highQuality ? GraphicsQualityTier.High : GraphicsQualityTier.Performance);
        }

        public void ToggleQuality()
        {
            CycleQualityTier();
        }

        public static string GetTierLabel(GraphicsQualityTier tier)
        {
            switch (tier)
            {
                case GraphicsQualityTier.Ultra: return "GRAPHICS: ULTRA";
                case GraphicsQualityTier.Performance: return "GRAPHICS: PERFORMANCE";
                default: return "GRAPHICS: HIGH";
            }
        }

        public static string GetMotionBlurLabel(MotionBlurLevel level)
        {
            switch (level)
            {
                case MotionBlurLevel.Off: return "MOTION BLUR: OFF";
                case MotionBlurLevel.Low: return "MOTION BLUR: LOW";
                default: return "MOTION BLUR: HIGH";
            }
        }

        private float avgFrameDt = 1f / 60f;
        private float dynamicRenderScale = 1.0f;
        private float nextGovCheckTime;

        private void Update()
        {
            if (QualityTier != GraphicsQualityTier.High || Time.timeScale < 0.5f) return;
            float dt = Time.unscaledDeltaTime;
            if (dt > 0.25f) return;
            avgFrameDt = Mathf.Lerp(avgFrameDt, dt, 0.05f);
            if (Time.unscaledTime < nextGovCheckTime) return;
            nextGovCheckTime = Time.unscaledTime + 0.6f;

            UniversalRenderPipelineAsset rp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (rp == null) return;

            if (avgFrameDt > 1f / 52f && dynamicRenderScale > 0.85f)
            {
                dynamicRenderScale = Mathf.Max(0.85f, dynamicRenderScale - 0.05f);
                rp.renderScale = dynamicRenderScale;
            }
            else if (avgFrameDt < 1f / 57.5f && dynamicRenderScale < 1.0f)
            {
                dynamicRenderScale = Mathf.Min(1.0f, dynamicRenderScale + 0.05f);
                rp.renderScale = dynamicRenderScale;
            }
        }

        private void ApplyQuality()
        {
            bool enableSsao = QualityTier != GraphicsQualityTier.Performance;
            if (ssaoFeatures != null)
            {
                for (int i = 0; i < ssaoFeatures.Length; i++)
                {
                    ScriptableRendererFeature feature = ssaoFeatures[i];
                    if (feature != null)
                    {
                        feature.SetActive(enableSsao);
                    }
                }
            }

            UniversalRenderPipelineAsset rp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (rp != null)
            {
                switch (QualityTier)
                {
                    case GraphicsQualityTier.Ultra:
                        rp.renderScale = 1.0f;
                        rp.msaaSampleCount = 4;
                        rp.shadowDistance = 145f;
                        break;
                    case GraphicsQualityTier.Performance:
                        rp.renderScale = 0.85f;
                        rp.msaaSampleCount = 1;
                        rp.shadowDistance = 65f;
                        break;
                    default:
                        rp.renderScale = 1.0f;
                        rp.msaaSampleCount = 2;
                        rp.shadowDistance = 115f;
                        break;
                }
            }
        }
    }
}
