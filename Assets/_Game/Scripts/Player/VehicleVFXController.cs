using RidersMobile.UI;
using RidersMobile.Vehicles;
using RidersMobile.World;
using UnityEngine;

namespace RidersMobile.Player
{
    public class VehicleVFXController : MonoBehaviour
    {
        [Header("Core References")]
        [SerializeField] private Rigidbody playerRb;
        [SerializeField] private GearSwitcher gearSwitcher;
        [SerializeField] private TrickSystem trickSystem;
        [SerializeField] private ActionCamera actionCamera;
        [SerializeField] private WorldStreamer worldStreamer;

        [Header("Particle Systems")]
        [SerializeField] private ParticleSystem cameraWindStreaks;
        [SerializeField] private ParticleSystem groundSprayParticles;
        [SerializeField] private ParticleSystem gearSwitchBurstParticles;

        [Header("Hoverboard Glow & Trails")]
        [SerializeField] private Light hoverUnderglowLight;
        [SerializeField] private TrailRenderer leftThrusterTrail;
        [SerializeField] private TrailRenderer rightThrusterTrail;
        [SerializeField] private TrailRenderer bikeTireTrail;

        [Header("Grounded Contact AO Shadow")]
        [SerializeField] private Transform vehicleContactShadow;
        [SerializeField] private Renderer vehicleContactShadowRenderer;
        [SerializeField] private float contactShadowMaxHeight = 4.2f;

        [Header("Biome Spray Colors")]
        [SerializeField] private Color alpineSprayColor = new Color(0.92f, 0.96f, 1.00f, 0.85f);
        [SerializeField] private Color canyonSprayColor = new Color(0.89f, 0.47f, 0.27f, 0.85f);
        [SerializeField] private Color pineSprayColor = new Color(0.45f, 0.34f, 0.23f, 0.85f);

        private bool eventsSubscribed;
        private bool wasBoostHeld;
        private float startRealtime;
        private readonly RaycastHit[] shadowHits = new RaycastHit[6];
        private MaterialPropertyBlock shadowBlock;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        public void Configure(
            Rigidbody rb,
            GearSwitcher switcher,
            TrickSystem tricks,
            ActionCamera cam,
            WorldStreamer streamer,
            ParticleSystem windStreaks,
            ParticleSystem groundSpray,
            ParticleSystem switchBurst,
            Light underglow,
            TrailRenderer leftTrail,
            TrailRenderer rightTrail,
            TrailRenderer bikeTrail,
            Transform contactShadow = null,
            Renderer contactShadowRend = null)
        {
            UnsubscribeEvents();
            playerRb = rb;
            gearSwitcher = switcher;
            trickSystem = tricks;
            actionCamera = cam;
            worldStreamer = streamer;
            cameraWindStreaks = windStreaks;
            groundSprayParticles = groundSpray;
            gearSwitchBurstParticles = switchBurst;
            hoverUnderglowLight = underglow;
            leftThrusterTrail = leftTrail;
            rightThrusterTrail = rightTrail;
            bikeTireTrail = bikeTrail;
            vehicleContactShadow = contactShadow;
            vehicleContactShadowRenderer = contactShadowRend;
            SubscribeEvents();
        }

        public void SetCameraWindStreaks(ParticleSystem windStreaks)
        {
            cameraWindStreaks = windStreaks;
        }

        public void SetActionCameraAndStreamer(ActionCamera cam, WorldStreamer streamer)
        {
            UnsubscribeEvents();
            actionCamera = cam;
            worldStreamer = streamer;
            SubscribeEvents();
            UpdateBiomeSprayColor();
        }

        private void Awake()
        {
            startRealtime = Time.unscaledTime;
            ResolveReferences();
        }

        private void OnEnable()
        {
            SubscribeEvents();
        }

        private void Start()
        {
            ResolveReferences();
            SubscribeEvents();
            UpdateBiomeSprayColor();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        private void ResolveReferences()
        {
            if (gearSwitcher == null) gearSwitcher = GetComponent<GearSwitcher>();
            if (trickSystem == null) trickSystem = GetComponent<TrickSystem>();
            if (playerRb == null) playerRb = GetComponent<Rigidbody>();
            if (actionCamera == null) actionCamera = FindFirstObjectByType<ActionCamera>();
            if (worldStreamer == null) worldStreamer = FindFirstObjectByType<WorldStreamer>();
        }

        private void SubscribeEvents()
        {
            if (eventsSubscribed)
            {
                return;
            }

            if (gearSwitcher != null)
            {
                gearSwitcher.OnGearSwitched += HandleGearSwitched;
            }

            if (trickSystem != null)
            {
                trickSystem.OnTrickLanded += HandleTrickLanded;
                trickSystem.OnWipeout += HandleWipeout;
            }

            if (worldStreamer != null)
            {
                worldStreamer.OnMapInitialized += HandleMapInitialized;
            }

            eventsSubscribed = true;
        }

        private void UnsubscribeEvents()
        {
            if (!eventsSubscribed)
            {
                return;
            }

            if (gearSwitcher != null)
            {
                gearSwitcher.OnGearSwitched -= HandleGearSwitched;
            }

            if (trickSystem != null)
            {
                trickSystem.OnTrickLanded -= HandleTrickLanded;
                trickSystem.OnWipeout -= HandleWipeout;
            }

            if (worldStreamer != null)
            {
                worldStreamer.OnMapInitialized -= HandleMapInitialized;
            }

            eventsSubscribed = false;
        }

        private void Update()
        {
            if (playerRb == null)
            {
                return;
            }

            float speed = playerRb.linearVelocity.magnitude;
            GearType currentGear = gearSwitcher != null ? gearSwitcher.CurrentGear : GearType.MountainBike;
            ArcadeVehicleBase vehicle = gearSwitcher != null ? gearSwitcher.ActiveVehicle : null;
            bool isGrounded = vehicle != null && vehicle.IsGrounded;
            bool isHover = currentGear == GearType.Hoverboard;
            bool isBoosting = MobileInputManager.Instance != null && MobileInputManager.Instance.BoostHeld;

            if (isBoosting && !wasBoostHeld && actionCamera != null)
            {
                actionCamera.TriggerFovPunch(6.5f, 0.28f);
            }
            wasBoostHeld = isBoosting;

            // 1. Speed-reactive camera wind streaks
            if (cameraWindStreaks != null)
            {
                var emission = cameraWindStreaks.emission;
                float rate = speed > 18f ? Mathf.Lerp(0f, 36f, Mathf.Clamp01((speed - 18f) / 36f)) : 0f;
                emission.rateOverTime = rate;
            }

            // 2. Ground-contact spray particles
            if (groundSprayParticles != null)
            {
                var emission = groundSprayParticles.emission;
                bool emitSpray = isGrounded && speed > 4.5f;
                float steerBoost = MobileInputManager.Instance != null
                    ? Mathf.Abs(MobileInputManager.Instance.MoveInput.x) * 16f
                    : 0f;
                emission.rateOverTime = emitSpray
                    ? Mathf.Clamp(speed * 1.1f + steerBoost, 6f, 65f)
                    : 0f;
            }

            // 3. Hoverboard neon underglow + twin thruster trails
            if (hoverUnderglowLight != null)
            {
                hoverUnderglowLight.enabled = isHover;
                if (isHover)
                {
                    float pulse = isBoosting ? 5.2f + Mathf.Sin(Time.time * 24f) * 1.0f : 2.6f + Mathf.Sin(Time.time * 6f) * 0.4f;
                    hoverUnderglowLight.intensity = pulse;
                }
            }

            if (leftThrusterTrail != null)
            {
                leftThrusterTrail.emitting = isHover && (speed > 3f || isBoosting);
                leftThrusterTrail.widthMultiplier = isBoosting ? 0.30f : 0.16f;
            }

            if (rightThrusterTrail != null)
            {
                rightThrusterTrail.emitting = isHover && (speed > 3f || isBoosting);
                rightThrusterTrail.widthMultiplier = isBoosting ? 0.30f : 0.16f;
            }

            // 4. Bike rear tire carving trail
            if (bikeTireTrail != null)
            {
                bikeTireTrail.emitting = !isHover && isGrounded && speed > 8f;
            }
        }

        private void LateUpdate()
        {
            UpdateVehicleContactShadow();
        }

        private void UpdateVehicleContactShadow()
        {
            if (vehicleContactShadow == null || vehicleContactShadowRenderer == null)
            {
                return;
            }

            Vector3 origin = transform.position + Vector3.up * 0.55f;
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, shadowHits, contactShadowMaxHeight + 0.55f, ~0, QueryTriggerInteraction.Ignore);

            bool found = false;
            float bestDist = float.MaxValue;
            RaycastHit bestHit = default;

            for (int i = 0; i < count; i++)
            {
                RaycastHit h = shadowHits[i];
                if (h.collider == null || h.collider.transform.IsChildOf(transform.root))
                {
                    continue;
                }
                if (h.distance < bestDist)
                {
                    bestDist = h.distance;
                    bestHit = h;
                    found = true;
                }
            }

            if (!found)
            {
                vehicleContactShadowRenderer.enabled = false;
                return;
            }

            float heightAboveGround = Mathf.Max(0f, bestDist - 0.55f);
            float t = Mathf.Clamp01(heightAboveGround / contactShadowMaxHeight);
            float alpha = Mathf.Lerp(0.78f, 0f, t);

            vehicleContactShadowRenderer.enabled = alpha > 0.02f;
            if (!vehicleContactShadowRenderer.enabled)
            {
                return;
            }

            vehicleContactShadow.position = bestHit.point + bestHit.normal * 0.06f;
            Vector3 flatFwd = Vector3.ProjectOnPlane(transform.forward, bestHit.normal);
            if (flatFwd.sqrMagnitude < 0.001f) flatFwd = Vector3.forward;
            vehicleContactShadow.rotation = Quaternion.LookRotation(-bestHit.normal, flatFwd.normalized);

            float scaleLerp = Mathf.Lerp(1.0f, 0.62f, t);
            vehicleContactShadow.localScale = new Vector3(1.85f * scaleLerp, 2.75f * scaleLerp, 1f);

            if (shadowBlock == null) shadowBlock = new MaterialPropertyBlock();
            vehicleContactShadowRenderer.GetPropertyBlock(shadowBlock);
            shadowBlock.SetColor(BaseColorId, new Color(1f, 1f, 1f, alpha));
            vehicleContactShadowRenderer.SetPropertyBlock(shadowBlock);
        }

        private void HandleMapInitialized(MapId mapId)
        {
            UpdateBiomeSprayColor();
        }

        private void UpdateBiomeSprayColor()
        {
            if (groundSprayParticles == null)
            {
                return;
            }

            MapId map = worldStreamer != null ? worldStreamer.ActiveMapId : MapId.AlpinePeaks;
            Color targetColor = alpineSprayColor;
            switch (map)
            {
                case MapId.RedCanyon:
                    targetColor = canyonSprayColor;
                    break;
                case MapId.PineValley:
                    targetColor = pineSprayColor;
                    break;
            }

            var main = groundSprayParticles.main;
            main.startColor = targetColor;
        }

        private void HandleGearSwitched(GearType gear)
        {
            if (Time.unscaledTime - startRealtime < 0.35f)
            {
                return;
            }

            if (gearSwitchBurstParticles != null)
            {
                var main = gearSwitchBurstParticles.main;
                main.startColor = gear == GearType.MountainBike
                    ? new Color(1.00f, 0.50f, 0.12f, 0.95f)
                    : new Color(0.14f, 0.92f, 1.00f, 0.95f);
                gearSwitchBurstParticles.Emit(30);
            }
        }

        private void HandleTrickLanded(int flips, int spins, float airTime, float boostBonus)
        {
            if (groundSprayParticles != null)
            {
                groundSprayParticles.Emit(24);
            }

            if (actionCamera != null)
            {
                float shake = Mathf.Clamp(0.10f + airTime * 0.08f, 0.10f, 0.32f);
                actionCamera.TriggerCameraShake(shake, 0.22f);
            }
        }

        private void HandleWipeout(string reason)
        {
            if (actionCamera != null)
            {
                actionCamera.TriggerCameraShake(0.42f, 0.32f);
            }
        }
    }
}
