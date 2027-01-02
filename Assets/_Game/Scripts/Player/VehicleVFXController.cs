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
        [SerializeField] private ParticleSystem landingShockwaveParticles;
        [SerializeField] private ParticleSystem hoverVortexParticles;
        [SerializeField] private ParticleSystem electricArcBurstParticles;

        [Header("Hoverboard Glow & Trails")]
        [SerializeField] private Light hoverUnderglowLight;
        [SerializeField] private TrailRenderer leftThrusterTrail;
        [SerializeField] private TrailRenderer rightThrusterTrail;
        [SerializeField] private TrailRenderer bikeTireTrail;
        [SerializeField] private TrailRenderer leftTireTrack;
        [SerializeField] private TrailRenderer rightTireTrack;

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
        private bool wasAirborne;
        private float peakDownwardSpeed;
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
            Renderer contactShadowRend = null,
            ParticleSystem landingShockwave = null,
            ParticleSystem hoverVortex = null,
            ParticleSystem electricArcBurst = null,
            TrailRenderer lTireTrack = null,
            TrailRenderer rTireTrack = null)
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
            leftTireTrack = lTireTrack;
            rightTireTrack = rTireTrack;
            vehicleContactShadow = contactShadow;
            vehicleContactShadowRenderer = contactShadowRend;
            landingShockwaveParticles = landingShockwave;
            hoverVortexParticles = hoverVortex;
            electricArcBurstParticles = electricArcBurst;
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
                actionCamera.TriggerFovPunch(5.5f, 0.28f);
            }
            wasBoostHeld = isBoosting;

            float qScale = GraphicsQualityManager.Instance != null
                ? GraphicsQualityManager.Instance.ParticleDensityMultiplier
                : 1.0f;

            // Track downward velocity while airborne for landing shockwave scaling
            bool airborne = !isGrounded;
            if (airborne)
            {
                peakDownwardSpeed = Mathf.Max(peakDownwardSpeed, -playerRb.linearVelocity.y);
            }
            else if (wasAirborne && peakDownwardSpeed > 4.2f)
            {
                EmitLandingShockwave(peakDownwardSpeed, qScale);
                peakDownwardSpeed = 0f;
            }
            wasAirborne = airborne;

            // 1. Speed-reactive camera wind streaks
            if (cameraWindStreaks != null)
            {
                var emission = cameraWindStreaks.emission;
                float rate = speed > 12.5f ? Mathf.Lerp(0f, 38f * qScale, Mathf.Clamp01((speed - 12.5f) / 14f)) : 0f;
                emission.rateOverTime = rate;
            }

            // 2. Speed- & drift-angle-reactive rooster-tail tire spray
            if (groundSprayParticles != null)
            {
                var emission = groundSprayParticles.emission;
                bool emitSpray = isGrounded && speed > 4.0f;
                float driftAngle = speed > 2f
                    ? Mathf.Abs(Vector3.Dot(playerRb.linearVelocity.normalized, transform.right))
                    : 0f;
                float steerBoost = (MobileInputManager.Instance != null
                    ? Mathf.Abs(MobileInputManager.Instance.MoveInput.x) * 18f
                    : 0f) + driftAngle * 42f;
                emission.rateOverTime = emitSpray
                    ? Mathf.Clamp((speed * 1.25f + steerBoost) * qScale, 6f, 95f)
                    : 0f;
                var sprayMain = groundSprayParticles.main;
                sprayMain.startSpeed = Mathf.Lerp(2.8f, 6.2f, Mathf.Clamp01(speed / 42f + driftAngle * 0.4f));
            }

            // 3. Hoverboard neon underglow + twin plasma trails + ground-disturbance vortex
            if (hoverUnderglowLight != null)
            {
                hoverUnderglowLight.enabled = isHover;
                if (isHover)
                {
                    float pulse = isBoosting ? 5.2f + Mathf.Sin(Time.time * 24f) * 1.0f : 2.6f + Mathf.Sin(Time.time * 6f) * 0.4f;
                    hoverUnderglowLight.intensity = pulse;
                }
            }

            if (hoverVortexParticles != null)
            {
                var vEmission = hoverVortexParticles.emission;
                vEmission.rateOverTime = (isHover && isGrounded) ? 32f * qScale : 0f;
            }

            if (leftThrusterTrail != null)
            {
                leftThrusterTrail.emitting = isHover && (speed > 2.5f || isBoosting);
                leftThrusterTrail.widthMultiplier = isBoosting ? 0.34f : 0.18f;
            }

            if (rightThrusterTrail != null)
            {
                rightThrusterTrail.emitting = isHover && (speed > 2.5f || isBoosting);
                rightThrusterTrail.widthMultiplier = isBoosting ? 0.34f : 0.18f;
            }

            // 4. Bike/Moto/ATV tire carving trails & persistent dual snow/dirt rut tracks
            bool isAtv = currentGear == GearType.TrailATV;
            bool wheeledGrounded = !isHover && isGrounded && speed > 3.2f;
            if (bikeTireTrail != null)
            {
                bikeTireTrail.emitting = !isHover && !isAtv && isGrounded && speed > 5.5f;
            }
            if (leftTireTrack != null)
            {
                Vector3 lp = leftTireTrack.transform.localPosition;
                lp.x = isAtv ? -0.54f : 0f;
                leftTireTrack.transform.localPosition = lp;
                leftTireTrack.widthMultiplier = isAtv ? 0.30f : (currentGear == GearType.DirtMoto ? 0.22f : 0.14f);
                leftTireTrack.emitting = wheeledGrounded;
            }
            if (rightTireTrack != null)
            {
                Vector3 rp = rightTireTrack.transform.localPosition;
                rp.x = isAtv ? 0.54f : 0f;
                rightTireTrack.transform.localPosition = rp;
                rightTireTrack.widthMultiplier = isAtv ? 0.30f : 0.14f;
                rightTireTrack.emitting = isAtv && wheeledGrounded;
            }
        }

        private void EmitLandingShockwave(float impactSpeed, float qScale)
        {
            if (landingShockwaveParticles == null) return;
            int count = Mathf.RoundToInt(Mathf.Clamp(impactSpeed * 3.0f, 16f, 56f) * qScale);
            var main = landingShockwaveParticles.main;
            main.startSpeed = Mathf.Clamp(impactSpeed * 0.65f, 4.5f, 12.5f);
            landingShockwaveParticles.Emit(count);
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
            if (landingShockwaveParticles != null)
            {
                var lm = landingShockwaveParticles.main;
                lm.startColor = targetColor;
            }
            if (hoverVortexParticles != null)
            {
                var vm = hoverVortexParticles.main;
                vm.startColor = Color.Lerp(targetColor, new Color(0.20f, 0.92f, 1.0f, 0.65f), 0.35f);
            }
        }

        private void HandleGearSwitched(GearType gear)
        {
            if (Time.unscaledTime - startRealtime < 0.35f)
            {
                return;
            }

            if (gearSwitchBurstParticles != null)
            {
                Color c = gear == GearType.Hoverboard ? new Color(0.14f, 0.92f, 1.00f, 0.95f)
                        : (gear == GearType.DirtMoto ? new Color(1.00f, 0.28f, 0.18f, 0.95f)
                        : (gear == GearType.TrailATV ? new Color(1.00f, 0.72f, 0.14f, 0.95f)
                        : new Color(1.00f, 0.50f, 0.12f, 0.95f)));
                var main = gearSwitchBurstParticles.main;
                main.startColor = c;
                gearSwitchBurstParticles.Emit(30);
            }

            if (electricArcBurstParticles != null)
            {
                var arcMain = electricArcBurstParticles.main;
                arcMain.startColor = gear == GearType.MountainBike
                    ? new Color(1.00f, 0.68f, 0.18f, 0.95f)
                    : new Color(0.32f, 0.95f, 1.00f, 0.95f);
                electricArcBurstParticles.Emit(24);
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
