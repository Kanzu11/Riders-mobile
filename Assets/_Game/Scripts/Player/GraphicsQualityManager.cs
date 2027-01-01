using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace RidersMobile.Player
{
    public class GraphicsQualityManager : MonoBehaviour
    {
        private const string HighQualityPrefKey = "RidersMobile_HighQualityGraphics";

        public static GraphicsQualityManager Instance { get; private set; }

        [Header("Serialized URP SSAO Features (IL2CPP-Safe)")]
        [SerializeField] private ScriptableRendererFeature[] ssaoFeatures;

        public bool IsHighQuality { get; private set; } = true;
        public event Action<bool> OnQualityChanged;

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
            IsHighQuality = PlayerPrefs.GetInt(HighQualityPrefKey, 1) == 1;
            ApplyQuality();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void SetHighQuality(bool highQuality)
        {
            IsHighQuality = highQuality;
            PlayerPrefs.SetInt(HighQualityPrefKey, highQuality ? 1 : 0);
            PlayerPrefs.Save();
            ApplyQuality();
            OnQualityChanged?.Invoke(IsHighQuality);
        }

        public void ToggleQuality()
        {
            SetHighQuality(!IsHighQuality);
        }

        private void ApplyQuality()
        {
            if (ssaoFeatures == null)
            {
                return;
            }

            for (int i = 0; i < ssaoFeatures.Length; i++)
            {
                ScriptableRendererFeature feature = ssaoFeatures[i];
                if (feature != null)
                {
                    feature.SetActive(IsHighQuality);
                }
            }
        }
    }
}
