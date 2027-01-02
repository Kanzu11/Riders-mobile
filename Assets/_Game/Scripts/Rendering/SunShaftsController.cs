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
        [SerializeField] private RectTransform anamorphicStreakRect;
        [SerializeField] private Image anamorphicStreakImage;
        [SerializeField] private RectTransform[] ghostRects;
        [SerializeField] private Image[] ghostImages;

        [Header("Tuning")]
        [SerializeField] private float maxAlpha = 0.28f;
        [SerializeField] private float raySpinDegPerSec = 4.5f;
        [SerializeField] private float occlusionCheckInterval = 0.12f;

        private static readonly float[] GhostFactors = { -0.35f, -0.75f, 0.52f };

        private float currentAlpha;
        private float nextOcclusionTime;
        private bool isSunOccluded;

        public void Configure(
            Camera cam,
            Light sun,
            RectTransform overlayRect,
            Image overlayImg,
            RectTransform streakRect = null,
            Image streakImg = null,
            RectTransform[] ghosts = null,
            Image[] ghostImgs = null)
        {
            targetCamera = cam;
            directionalSun = sun;
            shaftOverlayRect = overlayRect;
            shaftOverlayImage = overlayImg;
            anamorphicStreakRect = streakRect;
            anamorphicStreakImage = streakImg;
            ghostRects = ghosts;
            ghostImages = ghostImgs;
        }

        private void Awake()
        {
            if (targetCamera == null) targetCamera = Camera.main;
            if (directionalSun == null) directionalSun = RenderSettings.sun;
            DisableImage(shaftOverlayImage);
            DisableImage(anamorphicStreakImage);
            if (ghostImages != null)
            {
                for (int i = 0; i < ghostImages.Length; i++) DisableImage(ghostImages[i]);
            }
        }

        private static void DisableImage(Image img)
        {
            if (img == null) return;
            Color c = img.color;
            c.a = 0f;
            img.color = c;
            img.raycastTarget = false;
            img.enabled = false;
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
                if (anamorphicStreakImage != null) anamorphicStreakImage.enabled = false;
                if (ghostImages != null)
                {
                    for (int i = 0; i < ghostImages.Length; i++)
                        if (ghostImages[i] != null) ghostImages[i].enabled = false;
                }
                return;
            }

            Vector3 sunDir = -directionalSun.transform.forward;
            float alignment = Vector3.Dot(targetCamera.transform.forward, sunDir);
            float viewFade = Mathf.Clamp01((alignment - 0.28f) / 0.65f);
            viewFade = viewFade * viewFade * (3f - 2f * viewFade);

            if (viewFade > 0.02f && Time.unscaledTime >= nextOcclusionTime)
            {
                nextOcclusionTime = Time.unscaledTime + occlusionCheckInterval;
                isSunOccluded = Physics.Raycast(targetCamera.transform.position, sunDir, 450f, ~0, QueryTriggerInteraction.Ignore);
            }

            float tierScale = tier == GraphicsQualityTier.Ultra ? 1.25f : 1.0f;
            float targetAlpha = isSunOccluded ? 0f : viewFade * maxAlpha * tierScale;
            currentAlpha = Mathf.Lerp(currentAlpha, targetAlpha, Mathf.Clamp01(Time.unscaledDeltaTime * 6f));

            bool visible = currentAlpha > 0.005f;
            shaftOverlayImage.enabled = visible;
            if (anamorphicStreakImage != null) anamorphicStreakImage.enabled = visible;
            if (ghostImages != null)
            {
                for (int i = 0; i < ghostImages.Length; i++)
                    if (ghostImages[i] != null) ghostImages[i].enabled = visible;
            }
            if (!visible) return;

            Vector3 screenPos = targetCamera.WorldToViewportPoint(targetCamera.transform.position + sunDir * 500f);
            Vector2 sunVP = new Vector2(screenPos.x, screenPos.y);
            shaftOverlayRect.anchorMin = sunVP;
            shaftOverlayRect.anchorMax = sunVP;
            shaftOverlayRect.anchoredPosition = Vector2.zero;
            shaftOverlayRect.Rotate(0f, 0f, raySpinDegPerSec * Time.unscaledDeltaTime);

            Color sunCol = directionalSun.color;
            shaftOverlayImage.color = new Color(sunCol.r, sunCol.g, sunCol.b, currentAlpha);

            if (anamorphicStreakRect != null && anamorphicStreakImage != null)
            {
                anamorphicStreakRect.anchorMin = sunVP;
                anamorphicStreakRect.anchorMax = sunVP;
                anamorphicStreakRect.anchoredPosition = Vector2.zero;
                anamorphicStreakImage.color = new Color(sunCol.r * 1.05f, sunCol.g * 0.98f, sunCol.b * 0.85f, currentAlpha * 0.95f);
            }

            if (ghostRects != null && ghostImages != null)
            {
                Vector2 toCenter = new Vector2(0.5f, 0.5f) - sunVP;
                for (int i = 0; i < ghostRects.Length && i < ghostImages.Length; i++)
                {
                    if (ghostRects[i] == null || ghostImages[i] == null) continue;
                    float f = i < GhostFactors.Length ? GhostFactors[i] : (-0.25f * (i + 1));
                    Vector2 gVP = new Vector2(0.5f, 0.5f) + toCenter * f;
                    ghostRects[i].anchorMin = gVP;
                    ghostRects[i].anchorMax = gVP;
                    ghostRects[i].anchoredPosition = Vector2.zero;
                    float tint = i == 1 ? 0.55f : 0.95f;
                    ghostImages[i].color = new Color(sunCol.r, sunCol.g * tint, sunCol.b * (i == 0 ? 1.15f : 0.9f), currentAlpha * (0.48f - i * 0.10f));
                }
            }
        }
    }
}
