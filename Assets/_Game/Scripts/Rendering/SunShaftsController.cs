using RidersMobile.Player;
using UnityEngine;
using UnityEngine.UI;

namespace RidersMobile.Rendering
{
    /// <summary>
    /// Lightweight screen-space sun halo and god-ray flare overlay aligned to
    /// the active directional sun. Fades smoothly when facing away or occluded,
    /// and disables cleanly on Performance quality tier.
    /// </summary>
    public class SunShaftsController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Camera targetCamera;
        [SerializeField] private Light directionalSun;
        [SerializeField] private RectTransform shaftOverlayRect;
        [SerializeField] private Image shaftOverlayImage;

        [Header("Tuning")]
        [SerializeField] private float maxAlpha = 0.24f;
        [SerializeField] private float raySpinDegPerSec = 4.5f;
        [SerializeField] private float occlusionCheckInterval = 0.12f;

        private float currentAlpha;
        private float nextOcclusionTime;
        private bool isSunOccluded;

        public void Configure(Camera cam, Light sun, RectTransform overlayRect, Image overlayImg)
        {
            targetCamera = cam;
            directionalSun = sun;
            shaftOverlayRect = overlayRect;
            shaftOverlayImage = overlayImg;
        }

        private void Awake()
        {
            if (targetCamera == null) targetCamera = Camera.main;
            if (directionalSun == null) directionalSun = RenderSettings.sun;
            if (shaftOverlayImage != null)
            {
                Color c = shaftOverlayImage.color;
                c.a = 0f;
                shaftOverlayImage.color = c;
                shaftOverlayImage.raycastTarget = false;
            }
        }

        private void LateUpdate()
        {
            if (shaftOverlayRect == null || shaftOverlayImage == null)
            {
                return;
            }

            GraphicsQualityTier tier = GraphicsQualityManager.Instance != null
                ? GraphicsQualityManager.Instance.QualityTier
                : GraphicsQualityTier.High;

            if (tier == GraphicsQualityTier.Performance || targetCamera == null || directionalSun == null)
            {
                currentAlpha = 0f;
                shaftOverlayImage.enabled = false;
                return;
            }

            Vector3 sunDir = -directionalSun.transform.forward;
            float alignment = Vector3.Dot(targetCamera.transform.forward, sunDir);
            float viewFade = Mathf.Clamp01((alignment - 0.35f) / 0.60f);
            viewFade = viewFade * viewFade * (3f - 2f * viewFade);

            if (viewFade > 0.02f && Time.unscaledTime >= nextOcclusionTime)
            {
                nextOcclusionTime = Time.unscaledTime + occlusionCheckInterval;
                isSunOccluded = Physics.Raycast(targetCamera.transform.position, sunDir, 450f, ~0, QueryTriggerInteraction.Ignore);
            }

            float tierScale = tier == GraphicsQualityTier.Ultra ? 1.25f : 1.0f;
            float targetAlpha = isSunOccluded ? 0f : viewFade * maxAlpha * tierScale;
            currentAlpha = Mathf.Lerp(currentAlpha, targetAlpha, Mathf.Clamp01(Time.unscaledDeltaTime * 6f));

            shaftOverlayImage.enabled = currentAlpha > 0.005f;
            if (!shaftOverlayImage.enabled)
            {
                return;
            }

            Vector3 screenPos = targetCamera.WorldToViewportPoint(targetCamera.transform.position + sunDir * 500f);
            shaftOverlayRect.anchorMin = new Vector2(screenPos.x, screenPos.y);
            shaftOverlayRect.anchorMax = new Vector2(screenPos.x, screenPos.y);
            shaftOverlayRect.anchoredPosition = Vector2.zero;
            shaftOverlayRect.Rotate(0f, 0f, raySpinDegPerSec * Time.unscaledDeltaTime);

            Color sunCol = directionalSun.color;
            shaftOverlayImage.color = new Color(sunCol.r, sunCol.g, sunCol.b, currentAlpha);
        }
    }
}
