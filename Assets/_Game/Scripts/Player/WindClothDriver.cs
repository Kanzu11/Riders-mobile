using RidersMobile.UI;
using UnityEngine;

namespace RidersMobile.Player
{
    /// <summary>
    /// Feeds live vehicle velocity and wind direction to URP_HeroClothWind on the
    /// rider and updates the global _RiderWorldPos shader vector so nearby GPU
    /// grass blades bend away beneath the wheels.
    /// </summary>
    public class WindClothDriver : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Rigidbody playerRb;
        [SerializeField] private Transform riderRoot;

        [Header("Wind Tuning")]
        [SerializeField] private bool showroomBreezeMode;
        [SerializeField] private float showroomWindSpeed = 7.5f;
        [SerializeField] private float maxWindSpeed = 28f;
        [SerializeField] private float ambientBreezeStrength = 0.16f;

        private Renderer[] riderRenderers;
        private MaterialPropertyBlock propBlock;
        private float smoothedStrength;

        private static readonly int WindDirOSId = Shader.PropertyToID("_RiderWindDirOS");
        private static readonly int WindStrengthId = Shader.PropertyToID("_RiderWindStrength");
        private static readonly int GlobalWindDirWSId = Shader.PropertyToID("_RiderWindDirWS");
        private static readonly int GlobalRiderWorldPosId = Shader.PropertyToID("_RiderWorldPos");

        public void Configure(Rigidbody rb, Transform rider, bool demoBreeze = false)
        {
            playerRb = rb;
            riderRoot = rider;
            showroomBreezeMode = demoBreeze;
            CacheRenderers();
        }

        private void Awake()
        {
            if (playerRb == null && !showroomBreezeMode) playerRb = GetComponent<Rigidbody>();
            CacheRenderers();
        }

        private void CacheRenderers()
        {
            propBlock = new MaterialPropertyBlock();
            if (riderRoot != null)
            {
                riderRenderers = riderRoot.GetComponentsInChildren<Renderer>(true);
            }
            else
            {
                Transform found = transform.Find("rider_character");
                if (found != null)
                {
                    riderRoot = found;
                    riderRenderers = found.GetComponentsInChildren<Renderer>(true);
                }
            }
        }

        private void LateUpdate()
        {
            if (riderRenderers == null || riderRenderers.Length == 0)
            {
                CacheRenderers();
                if (riderRenderers == null || riderRenderers.Length == 0) return;
            }

            Vector3 windDirWS;
            float speed;

            if (showroomBreezeMode)
            {
                float gust = 0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * 2.1f);
                speed = showroomWindSpeed * gust;
                Vector3 fwd = riderRoot != null ? riderRoot.forward : transform.forward;
                windDirWS = (-fwd + Vector3.right * Mathf.Sin(Time.unscaledTime * 0.7f) * 0.25f).normalized;
            }
            else
            {
                Vector3 vel = playerRb != null ? playerRb.linearVelocity : Vector3.zero;
                speed = vel.magnitude;
                bool boosting = MobileInputManager.Instance != null && MobileInputManager.Instance.BoostHeld;
                if (boosting) speed += 7f;
                windDirWS = speed > 1.2f ? (-vel.normalized) : (-transform.forward);
            }

            float targetStrength = Mathf.Clamp(
                ambientBreezeStrength + (speed / Mathf.Max(1f, maxWindSpeed)) * 1.15f,
                ambientBreezeStrength,
                1.65f);
            smoothedStrength = Mathf.Lerp(smoothedStrength, targetStrength, Mathf.Clamp01(Time.unscaledDeltaTime * 8f));

            Shader.SetGlobalVector(GlobalWindDirWSId, new Vector4(windDirWS.x, windDirWS.y, windDirWS.z, smoothedStrength));
            if (!showroomBreezeMode)
            {
                Vector3 wp = transform.position;
                Shader.SetGlobalVector(GlobalRiderWorldPosId, new Vector4(wp.x, wp.y, wp.z, 1.0f));
            }

            for (int i = 0; i < riderRenderers.Length; i++)
            {
                Renderer r = riderRenderers[i];
                if (r == null) continue;
                Vector3 windDirOS = r.transform.InverseTransformDirection(windDirWS);
                r.GetPropertyBlock(propBlock);
                propBlock.SetVector(WindDirOSId, new Vector4(windDirOS.x, windDirOS.y, windDirOS.z, 0f));
                propBlock.SetFloat(WindStrengthId, smoothedStrength);
                r.SetPropertyBlock(propBlock);
            }
        }
    }
}
