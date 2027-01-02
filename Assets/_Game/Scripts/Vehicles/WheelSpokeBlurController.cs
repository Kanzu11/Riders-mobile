using UnityEngine;

namespace RidersMobile.Vehicles
{
    /// <summary>
    /// Fades translucent metallic spoke-blur discs into view at high wheel speeds
    /// (zero aliasing on spinning 29" MTB & Moto spokes, authentic GoPro motion sheen!).
    /// </summary>
    public class WheelSpokeBlurController : MonoBehaviour
    {
        [SerializeField] private Rigidbody vehicleRb;
        [SerializeField] private Renderer[] blurDiscRenderers;
        [SerializeField] private float fadeInSpeed = 9.0f;   // ~32 KM/H
        [SerializeField] private float fullBlurSpeed = 24.0f; // ~86 KM/H
        [SerializeField] private float maxAlpha = 0.26f;

        private MaterialPropertyBlock mpb;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        public void Configure(Rigidbody rb, Renderer[] discs)
        {
            vehicleRb = rb;
            blurDiscRenderers = discs;
        }

        private void Awake()
        {
            if (vehicleRb == null) vehicleRb = GetComponentInParent<Rigidbody>();
            mpb = new MaterialPropertyBlock();
        }

        private void LateUpdate()
        {
            if (blurDiscRenderers == null || blurDiscRenderers.Length == 0) return;
            if (mpb == null) mpb = new MaterialPropertyBlock();

            float alpha = vehicleRb == null
                ? 0.16f // Gentle sheen in Main Menu Showroom demo
                : Mathf.Clamp01((vehicleRb.linearVelocity.magnitude - fadeInSpeed) / Mathf.Max(0.1f, fullBlurSpeed - fadeInSpeed)) * maxAlpha;

            Color c = new Color(0.82f, 0.86f, 0.92f, alpha);
            for (int i = 0; i < blurDiscRenderers.Length; i++)
            {
                Renderer r = blurDiscRenderers[i];
                if (r == null) continue;
                r.enabled = alpha > 0.01f;
                if (r.enabled)
                {
                    r.GetPropertyBlock(mpb);
                    mpb.SetColor(BaseColorId, c);
                    r.SetPropertyBlock(mpb);
                }
            }
        }
    }
}
